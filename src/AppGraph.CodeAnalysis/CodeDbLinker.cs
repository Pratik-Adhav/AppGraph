using System.Text;
using AppGraph.Core.Code;
using AppGraph.Core.Database;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Links;
using AppGraph.DbAnalysis;
using AppGraph.Discovery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using DiagnosticSeverity = AppGraph.Core.Diagnostics.DiagnosticSeverity;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.CodeAnalysis;

/// <summary>
/// Layer 3c: links C# members to SQL Server objects (EXECUTES procedure; READS/WRITES table) for ADO.NET, Dapper and
/// EF Core, using the semantic model. Only compile-time constants are resolved; anything built at run time is a diagnostic.
/// </summary>
/// <remarks>
/// <para><b>Constants</b> are the semantic model's <c>ConstantValue</c>: literals, const fields, constant concatenation and
/// C# 10 constant interpolated strings. EF Core's FromSql / ExecuteSql / SqlQuery take a FormattableString whose holes EF
/// always sends as SQL parameters; their text with holes written as <c>@p0, @p1, ...</c> is therefore fully known at compile
/// time and is analyzed. The "Raw" variants take a plain string and need a constant.</para>
/// <para><b>ADO.NET</b>: at <c>command.Execute*()</c> the command must be a local of the same member; its CommandText comes from
/// the constructor (<c>cmdText</c>), the object initializer or assignments, and its CommandType likewise (default Text). The
/// analysis is per member and flow-insensitive: if different constant values are assigned anywhere in the member, the
/// configuration is ambiguous (LINK004) and no edge is recorded. Commands held in fields/parameters are not traced (LINK002).</para>
/// <para><b>Dapper</b>: any Dapper.SqlMapper method with a <c>sql</c> parameter (or an inline <c>new CommandDefinition(...)</c>).
/// A missing commandType means CommandType.Text, as in Dapper.</para>
/// <para><b>CommandType.StoredProcedure</b>: the text is parsed as an object name with ScriptDom and resolved to a catalog
/// procedure (EXECUTES). <b>Text</b>: parsed as T-SQL with the Layer 3b analyzer (READS/WRITES with columns; EXEC inside it =
/// EXECUTES). Dynamic SQL inside such text is reported as for modules.</para>
/// <para><b>EF Core mapping</b> per (context, entity): fluent <c>ToTable(name[, schema])</c> anywhere in the solution &gt;
/// <c>[Table]</c> &gt; the DbSet&lt;T&gt; property name &gt; the type name. Schema: ToTable &gt; [Table(Schema)] &gt;
/// <c>HasDefaultSchema</c> in the context &gt; dbo. Column: <c>HasColumnName</c> &gt; <c>[Column]</c> &gt; property name.</para>
/// <para><b>EF Core usage</b>: a DbSet&lt;T&gt; property access or <c>Set&lt;T&gt;()</c> is classified by the operator that consumes
/// it in the same expression: Add/AddRange(Async) → INSERT, Update/UpdateRange → UPDATE, Remove/RemoveRange → DELETE,
/// ExecuteUpdate(Async) → UPDATE (columns from SetProperty), ExecuteDelete(Async) → DELETE, FromSql* → only the SQL counts
/// (it replaces the table), Attach → nothing, anything else (LINQ, Find, AsQueryable, ...) → READ, plus READ of the tables of
/// Include/ThenInclude navigations. DbContext.Add/Update/Remove&lt;T&gt;(entity) map the same way.</para>
/// <para>Calls inside lambdas and local functions are attributed to the enclosing member.</para>
/// </remarks>
public static class CodeDbLinker
{
    public static Task<CodeDbLinkInventory> LinkAsync(
        LoadedSolution solution, CodeAnalysisResult analysis, DatabaseInventory database, CancellationToken cancellationToken = default)
        => LinkAsync(solution.SolutionDirectory, solution.Projects, analysis, database, cancellationToken);

    internal static async Task<CodeDbLinkInventory> LinkAsync(
        string solutionDirectory, IReadOnlyList<LoadedProject> projects, CodeAnalysisResult analysis, DatabaseInventory database,
        CancellationToken cancellationToken)
    {
        var state = new State(solutionDirectory, analysis, database);
        foreach (var project in projects)
        foreach (var target in project.Targets)
            state.AssemblyToProject.TryAdd(target.Project.AssemblyName, project.ProjectId);

        var targets = new List<TargetContext>();
        foreach (var project in projects.OrderBy(p => p.ProjectId, StringComparer.Ordinal))
        {
            var tfmOrder = project.Targets.Select(t => t.TargetFramework).ToList();
            foreach (var target in project.Targets)
            {
                var compilation = await target.Project.GetCompilationAsync(cancellationToken);
                if (compilation is null)
                    continue;
                var detector = new GeneratedCodeDetector(target.Project, project.NonSourceRoots);
                var trees = compilation.SyntaxTrees.Where(t => detector.ClassifyTree(t, cancellationToken) is null).ToList();
                targets.Add(new TargetContext(state, project.ProjectId, target.TargetFramework, tfmOrder, compilation, trees, cancellationToken));
            }
        }

        // Pass 1: the EF Core model (mappings can be configured in any file), then pass 2: usages.
        foreach (var t in targets)
            EfModel.Collect(t);
        foreach (var t in targets)
            ScanUsages(t);

        return state.ToInventory();
    }

    // ==================================================================== usage scan

    private static void ScanUsages(TargetContext t)
    {
        foreach (var tree in t.Trees)
        {
            var model = t.Compilation.GetSemanticModel(tree);
            foreach (var (root, symbol) in MemberRoots(tree, model, t.CancellationToken))
            {
                var memberId = t.State.MemberId(symbol);
                if (memberId is null)
                    continue;
                var operation = model.GetOperation(root, t.CancellationToken);
                if (operation is null)
                    continue;
                var w = new Walk(t, model, memberId, operation);
                Visit(w, operation);
            }
        }
    }

    /// <summary>Member bodies: methods, constructors, operators, accessors, expression-bodied properties, top-level statements.</summary>
    private static IEnumerable<(SyntaxNode Root, ISymbol Symbol)> MemberRoots(SyntaxTree tree, SemanticModel model, CancellationToken ct)
    {
        var root = tree.GetRoot(ct);
        if (root is CompilationUnitSyntax unit && unit.Members.OfType<GlobalStatementSyntax>().Any()
            && model.GetEnclosingSymbol(unit.Members.OfType<GlobalStatementSyntax>().First().SpanStart, ct) is IMethodSymbol entryPoint)
            yield return (unit, entryPoint);

        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case BaseMethodDeclarationSyntax method when model.GetDeclaredSymbol(method, ct) is { } m:
                    yield return (method, m);
                    break;
                case AccessorDeclarationSyntax { Body: not null } or AccessorDeclarationSyntax { ExpressionBody: not null }
                    when model.GetDeclaredSymbol(node, ct) is IMethodSymbol { AssociatedSymbol: { } property }:
                    yield return (node, property);
                    break;
                case ArrowExpressionClauseSyntax { Parent: BasePropertyDeclarationSyntax owner } arrow
                    when model.GetDeclaredSymbol(owner, ct) is { } p:
                    yield return (arrow, p);
                    break;
            }
        }
    }

    private sealed record Walk(TargetContext T, SemanticModel Model, string MemberId, IOperation Root);

    private static void Visit(Walk w, IOperation operation)
    {
        switch (operation)
        {
            case IInvocationOperation invocation:
                HandleInvocation(w, invocation);
                break;
            case IPropertyReferenceOperation reference when DbSetEntity(reference.Type) is { } entity:
                HandleDbSetUsage(w, reference, entity, (INamedTypeSymbol)reference.Property.ContainingType);
                break;
        }

        foreach (var child in operation.ChildOperations)
            Visit(w, child);
    }

    private static void HandleInvocation(Walk w, IInvocationOperation invocation)
    {
        var method = (invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod).OriginalDefinition;
        var type = method.ContainingType;

        if (TypeIds.IsType(type, "Dapper", "SqlMapper"))
            HandleDapper(w, invocation);
        else if (IsAdoExecute(invocation))
            HandleAdoExecute(w, invocation);
        else if (TypeIds.IsType(type, "Microsoft.EntityFrameworkCore", "RelationalQueryableExtensions")
                 && method.Name is "FromSql" or "FromSqlInterpolated" or "FromSqlRaw")
            HandleEfSql(w, invocation, method.Name);
        else if (TypeIds.IsType(type, "Microsoft.EntityFrameworkCore", "RelationalDatabaseFacadeExtensions")
                 && method.Name is "ExecuteSql" or "ExecuteSqlAsync" or "ExecuteSqlInterpolated" or "ExecuteSqlInterpolatedAsync"
                     or "ExecuteSqlRaw" or "ExecuteSqlRawAsync" or "SqlQuery" or "SqlQueryRaw")
            HandleEfSql(w, invocation, method.Name);
        else if (IsDbContext(type) && method.Name == "Set" && invocation.TargetMethod.TypeArguments.Length == 1
                 && invocation.Instance?.Type is INamedTypeSymbol context)
            HandleDbSetUsage(w, invocation, invocation.TargetMethod.TypeArguments[0], context);
        else if (IsDbContext(type) && invocation.Instance?.Type is INamedTypeSymbol ctx
                 && WriteOperationOf(method.Name) is { } op && EntityArgumentType(invocation) is { } entityType)
            AddEntityAccess(w, ctx, entityType, TableAccessKind.Write, op, [], invocation.Syntax);
    }

    // ---------------------------------------------------------------- Dapper

    private static void HandleDapper(Walk w, IInvocationOperation invocation)
    {
        var sql = Argument(invocation, "sql");
        var commandType = Argument(invocation, "commandType");
        var command = Argument(invocation, "command");

        if (sql is null && command is not null)
        {
            if (Unwrap(command) is IObjectCreationOperation creation
                && creation.Type is INamedTypeSymbol ct && TypeIds.IsType(ct, "Dapper", "CommandDefinition"))
            {
                sql = Argument(creation, "commandText");
                commandType = Argument(creation, "commandType");
            }
            else
            {
                Diagnostic(w, DiagnosticCodes.SqlNotConstant,
                    "Dapper call with a CommandDefinition that is not created inline; its SQL cannot be determined statically.", invocation.Syntax);
                return;
            }
        }

        if (sql is null)
            return; // overloads without SQL (e.g. reading a GridReader)

        if (!TryConstantCommandType(commandType, out var type))
        {
            Diagnostic(w, DiagnosticCodes.SqlNotConstant, "Dapper commandType is not a compile-time constant; call not analyzed.", invocation.Syntax);
            return;
        }

        if (ConstantString(sql) is not { } text)
        {
            Diagnostic(w, DiagnosticCodes.SqlNotConstant,
                $"Dapper SQL is built at run time ('{Truncate(sql.Syntax.ToString())}'); no link recorded.", invocation.Syntax);
            return;
        }

        LinkCommand(w, text, type, DataTechnology.Dapper, invocation.Syntax);
    }

    // ---------------------------------------------------------------- ADO.NET

    private static readonly HashSet<string> AdoExecuteMethods =
    [
        "ExecuteNonQuery", "ExecuteNonQueryAsync", "ExecuteReader", "ExecuteReaderAsync",
        "ExecuteScalar", "ExecuteScalarAsync", "ExecuteXmlReader", "ExecuteXmlReaderAsync",
    ];

    private static bool IsAdoExecute(IInvocationOperation invocation)
        => AdoExecuteMethods.Contains(invocation.TargetMethod.Name)
           && invocation.Instance?.Type is INamedTypeSymbol receiver
           && IsCommandType(receiver);

    private static bool IsCommandType(ITypeSymbol type)
    {
        for (var t = type as INamedTypeSymbol; t is not null; t = t.BaseType)
        {
            if (TypeIds.IsType(t, "System.Data.Common", "DbCommand"))
                return true;
        }
        return type.AllInterfaces.Any(i => TypeIds.IsType(i, "System.Data", "IDbCommand"))
               || (type is INamedTypeSymbol n && TypeIds.IsType(n, "System.Data", "IDbCommand"));
    }

    private static void HandleAdoExecute(Walk w, IInvocationOperation invocation)
    {
        if (Unwrap(invocation.Instance!) is not ILocalReferenceOperation { Local: var local })
        {
            Diagnostic(w, DiagnosticCodes.CommandNotTraceable,
                $"'{invocation.TargetMethod.Name}' is called on a command that is not a local variable of this member; its CommandText cannot be traced.",
                invocation.Syntax);
            return;
        }

        var texts = new List<IOperation>();
        var types = new List<IOperation>();
        foreach (var op in w.Root.DescendantsAndSelf())
        {
            switch (op)
            {
                case IVariableDeclaratorOperation declarator when SymbolEqualityComparer.Default.Equals(declarator.Symbol, local):
                    if (declarator.Initializer?.Value is { } value && Unwrap(value) is IObjectCreationOperation creation)
                    {
                        if (Argument(creation, "cmdText") is { } cmdText)
                            texts.Add(cmdText);
                        foreach (var assignment in creation.Initializer?.Initializers.OfType<ISimpleAssignmentOperation>() ?? [])
                            CollectCommandProperty(assignment, texts, types);
                    }
                    break;
                case ISimpleAssignmentOperation assignment
                    when assignment.Target is IPropertyReferenceOperation { Instance: ILocalReferenceOperation target }
                         && SymbolEqualityComparer.Default.Equals(target.Local, local):
                    CollectCommandProperty(assignment, texts, types);
                    break;
            }
        }

        if (texts.Any(t => ConstantString(t) is null))
        {
            var runtime = texts.First(t => ConstantString(t) is null);
            Diagnostic(w, DiagnosticCodes.SqlNotConstant,
                $"CommandText of '{local.Name}' is built at run time ('{Truncate(runtime.Syntax.ToString())}'); no link recorded.", invocation.Syntax);
            return;
        }

        var distinctTexts = texts.Select(t => ConstantString(t)!).Distinct(StringComparer.Ordinal).ToList();
        var typeValues = new List<int>();
        foreach (var t in types)
        {
            if (!TryConstantCommandType(t, out var v))
            {
                Diagnostic(w, DiagnosticCodes.SqlNotConstant, $"CommandType of '{local.Name}' is not a compile-time constant; no link recorded.", invocation.Syntax);
                return;
            }
            typeValues.Add(v);
        }
        var distinctTypes = typeValues.Distinct().ToList();

        if (distinctTexts.Count != 1 || distinctTypes.Count > 1)
        {
            var what = distinctTexts.Count == 0 ? "no CommandText is assigned" : "different values are assigned";
            Diagnostic(w, DiagnosticCodes.CommandConfigurationAmbiguous,
                $"Command '{local.Name}': {what} in this member; no link recorded.", invocation.Syntax);
            return;
        }

        LinkCommand(w, distinctTexts[0], distinctTypes.Count == 1 ? distinctTypes[0] : CommandTypeText, DataTechnology.AdoNet, invocation.Syntax);
    }

    private static void CollectCommandProperty(ISimpleAssignmentOperation assignment, List<IOperation> texts, List<IOperation> types)
    {
        if (assignment.Target is IPropertyReferenceOperation { Property.Name: var name })
        {
            if (name == "CommandText")
                texts.Add(assignment.Value);
            else if (name == "CommandType")
                types.Add(assignment.Value);
        }
    }

    // ---------------------------------------------------------------- EF Core SQL

    private static void HandleEfSql(Walk w, IInvocationOperation invocation, string method)
    {
        var sql = Argument(invocation, "sql");
        if (sql is null)
            return;

        string? text;
        if (method.EndsWith("Raw", StringComparison.Ordinal) || method is "ExecuteSqlRawAsync")
        {
            text = ConstantString(sql);
        }
        else
        {
            // FormattableString: EF sends every hole as a parameter, so the text with @pN placeholders is the SQL.
            text = Unwrap(sql) is IInterpolatedStringOperation interpolated ? ParameterizedText(interpolated) : ConstantString(sql);
        }

        if (text is null)
        {
            Diagnostic(w, DiagnosticCodes.SqlNotConstant,
                $"EF Core {method} SQL is built at run time ('{Truncate(sql.Syntax.ToString())}'); no link recorded.", invocation.Syntax);
            return;
        }

        LinkCommand(w, text, CommandTypeText, DataTechnology.EfCore, invocation.Syntax);
    }

    private static string? ParameterizedText(IInterpolatedStringOperation interpolated)
    {
        var text = new StringBuilder();
        var hole = 0;
        foreach (var part in interpolated.Parts)
        {
            switch (part)
            {
                case IInterpolatedStringTextOperation { Text.ConstantValue: { HasValue: true, Value: string literal } }:
                    text.Append(literal);
                    break;
                case IInterpolationOperation:
                    text.Append("@p").Append(hole++);
                    break;
                default:
                    return null;
            }
        }
        return text.ToString();
    }

    // ---------------------------------------------------------------- EF Core entities

    private static ITypeSymbol? DbSetEntity(ITypeSymbol? type)
        => type is INamedTypeSymbol { TypeArguments.Length: 1 } named && TypeIds.IsType(named.OriginalDefinition, "Microsoft.EntityFrameworkCore", "DbSet`1")
            ? named.TypeArguments[0]
            : null;

    private static bool IsDbContext(INamedTypeSymbol? type)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (TypeIds.IsType(t, "Microsoft.EntityFrameworkCore", "DbContext"))
                return true;
        }
        return false;
    }

    private static WriteOperation? WriteOperationOf(string name) => name switch
    {
        "Add" or "AddAsync" or "AddRange" or "AddRangeAsync" => WriteOperation.Insert,
        "Update" or "UpdateRange" => WriteOperation.Update,
        "Remove" or "RemoveRange" => WriteOperation.Delete,
        _ => null,
    };

    private static ITypeSymbol? EntityArgumentType(IInvocationOperation invocation)
        => invocation.TargetMethod.TypeArguments.Length == 1
            ? invocation.TargetMethod.TypeArguments[0]
            : invocation.Arguments.FirstOrDefault() is { } a ? Unwrap(a.Value).Type : null;

    private static void HandleDbSetUsage(Walk w, IOperation dbSet, ITypeSymbol entity, INamedTypeSymbol context)
    {
        // The chain of operators that consume the DbSet in this expression (receiver / extension 'this' argument).
        var chain = ConsumingChain(dbSet, out var end);

        var first = chain.FirstOrDefault()?.TargetMethod.Name;
        if (first is "FromSql" or "FromSqlInterpolated" or "FromSqlRaw" or "Attach" or "AttachRange" or "Entry")
            return; // FromSql replaces the table with its SQL (analyzed separately); Attach/Entry run no SQL

        if (first is not null && WriteOperationOf(first) is { } op)
        {
            AddEntityAccess(w, context, entity, TableAccessKind.Write, op, [], chain[0].Syntax);
            return;
        }

        var execute = chain.FirstOrDefault(c => c.TargetMethod.Name is "ExecuteUpdate" or "ExecuteUpdateAsync" or "ExecuteDelete" or "ExecuteDeleteAsync");
        if (execute is not null)
        {
            if (execute.TargetMethod.Name.StartsWith("ExecuteUpdate", StringComparison.Ordinal))
                AddEntityAccess(w, context, entity, TableAccessKind.Write, WriteOperation.Update, SetPropertyColumns(execute), execute.Syntax);
            else
                AddEntityAccess(w, context, entity, TableAccessKind.Write, WriteOperation.Delete, [], execute.Syntax);
            return;
        }

        var site = chain.LastOrDefault()?.Syntax ?? dbSet.Syntax;
        AddEntityAccess(w, context, entity, TableAccessKind.Read, null, [], site);

        // The query may continue through a local variable: var q = db.Courses.Include(..); q = q.Where(..); q.Select(..).ToListAsync().
        var operators = chain.Concat(ThroughLocals(end, new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default))).ToList();

        // Navigations used anywhere in the query's operators (Include, Select, Where, OrderBy, Any, ...) are joined by EF Core:
        // their tables are read. A navigation is a property whose type is a mapped entity, or a collection of one.
        foreach (var invocation in operators)
        {
            var lambdas = invocation.TargetMethod.IsExtensionMethod ? invocation.Arguments.Skip(1) : invocation.Arguments;
            foreach (var reference in lambdas.SelectMany(a => a.Value.DescendantsAndSelf()).OfType<IPropertyReferenceOperation>())
            {
                var navigation = ElementType(reference.Property.Type);
                if (navigation is not null && w.T.State.Ef.IsEntity(context, navigation))
                    AddEntityAccess(w, context, navigation, TableAccessKind.Read, null, [], invocation.Syntax);
            }
        }
    }

    /// <summary>Operators consuming <paramref name="start"/> as receiver or extension 'this' argument; <paramref name="end"/> is the last.</summary>
    private static List<IInvocationOperation> ConsumingChain(IOperation start, out IOperation end)
    {
        var chain = new List<IInvocationOperation>();
        var current = start;
        while (true)
        {
            var parent = current.Parent;
            while (parent is IConversionOperation)
            {
                current = parent;
                parent = parent.Parent;
            }
            if (parent is IArgumentOperation argument && argument.Parent is IInvocationOperation { Arguments.Length: > 0 } extension
                && extension.Arguments[0] == argument && extension.TargetMethod.IsExtensionMethod)
            {
                chain.Add(extension);
                current = extension;
                continue;
            }
            if (parent is IInvocationOperation instanceCall && instanceCall.Instance == current)
            {
                chain.Add(instanceCall);
                current = instanceCall;
                continue;
            }
            break;
        }
        end = current;
        return chain;
    }

    /// <summary>
    /// When a query is stored in a local (declaration or assignment), the operators applied to that local later in the same
    /// method body; locals assigned from it in turn are followed too.
    /// </summary>
    private static IEnumerable<IInvocationOperation> ThroughLocals(IOperation end, HashSet<ILocalSymbol> seen)
    {
        var expression = end;
        while (expression.Parent is IConversionOperation conversion)
            expression = conversion;
        var local = expression.Parent switch
        {
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator } => declarator.Symbol,
            ISimpleAssignmentOperation { Target: ILocalReferenceOperation target } assignment when assignment.Value == expression => target.Local,
            _ => null,
        };
        if (local is null || !seen.Add(local))
            yield break;

        var root = expression;
        while (root.Parent is not null)
            root = root.Parent;
        foreach (var use in root.DescendantsAndSelf().OfType<ILocalReferenceOperation>()
                     .Where(r => SymbolEqualityComparer.Default.Equals(r.Local, local) && !IsAssignmentTarget(r)))
        {
            var chain = ConsumingChain(use, out var useEnd);
            foreach (var invocation in chain)
                yield return invocation;
            foreach (var invocation in ThroughLocals(useEnd, seen))
                yield return invocation;
        }
    }

    private static bool IsAssignmentTarget(ILocalReferenceOperation reference)
        => reference.Parent is IAssignmentOperation assignment && assignment.Target == reference;

    /// <summary>Properties set by <c>SetProperty(e =&gt; e.Prop, value)</c> calls inside an ExecuteUpdate lambda.</summary>
    private static List<IPropertySymbol> SetPropertyColumns(IInvocationOperation executeUpdate)
        => executeUpdate.Arguments.Skip(1)
            .SelectMany(a => a.Value.DescendantsAndSelf())
            .OfType<IInvocationOperation>()
            .Where(i => i.TargetMethod.Name == "SetProperty" && i.Arguments.Length > 0)
            .Select(i => i.Arguments[0].Value.DescendantsAndSelf().OfType<IPropertyReferenceOperation>().FirstOrDefault()?.Property)
            .OfType<IPropertySymbol>()
            .ToList();

    private static ITypeSymbol? ElementType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { IsGenericType: true } named && type.SpecialType != SpecialType.System_String
            && named.AllInterfaces.Concat([named]).Any(i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T))
            return named.TypeArguments[^1];
        return type;
    }

    private static void AddEntityAccess(
        Walk w, INamedTypeSymbol context, ITypeSymbol entity, TableAccessKind access, WriteOperation? op,
        IReadOnlyList<IPropertySymbol> properties, SyntaxNode site)
    {
        var state = w.T.State;
        var mapping = state.Ef.Mapping(w.T, context, entity);
        if (mapping is null)
            return;
        if (mapping.TableId is null)
            return; // reported once as LINK005 when the mapping was built

        var columns = new List<string>();
        foreach (var property in properties)
        {
            var columnName = state.Ef.ColumnName(property);
            if (state.Column(mapping.TableId, columnName) is { } columnId)
                columns.Add(columnId);
            else
                Diagnostic(w, DiagnosticCodes.EntityTableUnresolved,
                    $"Property '{property.Name}' maps to column '{columnName}', which '{mapping.TableId}' does not have.", site);
        }

        state.AddAccess(new AccessKey(w.MemberId, mapping.TableId, access, op, DataTechnology.EfCore, LinkVia.EfEntity),
            columns, state.Location(site), w.T.TargetFramework, w.T.TfmOrder);
    }

    // ---------------------------------------------------------------- linking a resolved command

    private const int CommandTypeText = 1;
    private const int CommandTypeStoredProcedure = 4;

    private static void LinkCommand(Walk w, string text, int commandType, DataTechnology technology, SyntaxNode site)
    {
        var state = w.T.State;
        var location = state.Location(site);

        if (commandType == CommandTypeStoredProcedure)
        {
            var resolution = state.Catalog.ResolveProcedure(text);
            if (resolution.Kind == ProcedureResolutionKind.Procedure)
            {
                if (resolution.SchemaAssumed)
                    Diagnostic(w, DiagnosticCodes.SqlSchemaAssumed,
                        $"Procedure name '{text}' has no schema; resolved to '{resolution.ProcedureId}'.", site, DiagnosticSeverity.Info);
                state.AddExecute(new ExecuteKey(w.MemberId, resolution.ProcedureId!, technology, LinkVia.StoredProcedureCommand), location, w.T.TargetFramework, w.T.TfmOrder);
            }
            else
            {
                Diagnostic(w, DiagnosticCodes.LinkTargetUnresolved,
                    $"Stored procedure '{text}' ({resolution.Kind}) is not a procedure in the catalog; no link recorded.", site);
            }
            return;
        }

        if (commandType != CommandTypeText)
        {
            Diagnostic(w, DiagnosticCodes.LinkSqlIssue, $"CommandType {commandType} (e.g. TableDirect) is not supported; no link recorded.", site);
            return;
        }

        var analysis = SqlModuleAnalyzer.AnalyzeText(state.Catalog, text, w.MemberId);
        foreach (var read in analysis.Reads)
        {
            var columns = analysis.ColumnAccesses
                .Where(c => c.Access == ColumnAccessKind.Read && c.ColumnId.StartsWith(read.ObjectId + ".", StringComparison.Ordinal))
                .Select(c => c.ColumnId);
            state.AddAccess(new AccessKey(w.MemberId, read.ObjectId, TableAccessKind.Read, null, technology, LinkVia.InlineSql),
                columns, location, w.T.TargetFramework, w.T.TfmOrder);
        }
        foreach (var write in analysis.Writes)
        {
            state.AddAccess(new AccessKey(w.MemberId, write.ObjectId, TableAccessKind.Write, write.Operation, technology, LinkVia.InlineSql),
                write.Columns, location, w.T.TargetFramework, w.T.TfmOrder);
        }
        foreach (var call in analysis.Calls)
        {
            if (call.TargetKind == SqlCallTargetKind.Procedure)
                state.AddExecute(new ExecuteKey(w.MemberId, call.TargetId!, technology, LinkVia.InlineSql), location, w.T.TargetFramework, w.T.TfmOrder);
        }
        foreach (var d in analysis.Diagnostics)
        {
            var severity = d.Code == DiagnosticCodes.SqlSchemaAssumed ? DiagnosticSeverity.Info : d.Severity;
            Diagnostic(w, d.Code == DiagnosticCodes.SqlSchemaAssumed ? DiagnosticCodes.SqlSchemaAssumed : DiagnosticCodes.LinkSqlIssue,
                $"In SQL text: {d.Code}: {d.Message}", site, severity);
        }
    }

    // ---------------------------------------------------------------- helpers

    private static IOperation? Argument(IInvocationOperation invocation, string parameter)
        => invocation.Arguments.FirstOrDefault(a => a.Parameter?.Name == parameter && !a.IsImplicit)?.Value;

    private static IOperation? Argument(IObjectCreationOperation creation, string parameter)
        => creation.Arguments.FirstOrDefault(a => a.Parameter?.Name == parameter && !a.IsImplicit)?.Value;

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
            operation = conversion.Operand;
        return operation;
    }

    private static string? ConstantString(IOperation operation)
        => Unwrap(operation).ConstantValue is { HasValue: true, Value: string value } ? value
            : operation.ConstantValue is { HasValue: true, Value: string direct } ? direct
            : null;

    /// <summary>CommandType argument: absent or null → Text; otherwise its constant value.</summary>
    private static bool TryConstantCommandType(IOperation? operation, out int value)
    {
        value = CommandTypeText;
        if (operation is null)
            return true;
        var constant = Unwrap(operation).ConstantValue;
        if (!constant.HasValue)
            return false;
        if (constant.Value is null)
            return true;
        value = Convert.ToInt32(constant.Value);
        return true;
    }

    private static string Truncate(string text)
    {
        var single = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        return single.Length <= 90 ? single : single[..87] + "...";
    }

    private static void Diagnostic(Walk w, string code, string message, SyntaxNode site, DiagnosticSeverity severity = DiagnosticSeverity.Warning)
        => w.T.State.Diagnostic(new AnalysisDiagnostic(severity, code, DiagnosticSource.CodeAnalysis, $"{message} (in '{w.MemberId}')",
            w.T.ProjectId, w.T.State.Location(site)));

    // ==================================================================== EF Core model

    private sealed class EfModel
    {
        private readonly Dictionary<string, (string Name, string? Schema)> _fluent = new(StringComparer.Ordinal); // entity type ID →
        private readonly Dictionary<string, string> _defaultSchema = new(StringComparer.Ordinal);                // context type ID →
        private readonly Dictionary<string, string> _columnNames = new(StringComparer.Ordinal);                  // property key →
        private readonly Dictionary<(string Context, string Entity), EfEntityMapping?> _mappings = [];
        private readonly Dictionary<(string Context, string Entity), HashSet<string>> _mappingTfms = [];
        private readonly State _state;

        public EfModel(State state) => _state = state;

        public static void Collect(TargetContext t)
        {
            var ef = t.State.Ef;
            foreach (var tree in t.Trees)
            {
                var model = t.Compilation.GetSemanticModel(tree);
                foreach (var syntax in tree.GetRoot(t.CancellationToken).DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    if (model.GetOperation(syntax, t.CancellationToken) is not IInvocationOperation invocation)
                        continue;
                    var method = (invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod).OriginalDefinition;

                    if (method.Name == "ToTable" && TypeIds.IsType(method.ContainingType, "Microsoft.EntityFrameworkCore", "RelationalEntityTypeBuilderExtensions"))
                        ef.CollectToTable(t, invocation, syntax);
                    else if (method.Name == "HasDefaultSchema" && TypeIds.IsType(method.ContainingType, "Microsoft.EntityFrameworkCore", "RelationalModelBuilderExtensions"))
                        ef.CollectDefaultSchema(t, model, invocation, syntax);
                    else if (method.Name == "HasColumnName" && TypeIds.IsType(method.ContainingType, "Microsoft.EntityFrameworkCore", "RelationalPropertyBuilderExtensions"))
                        ef.CollectColumnName(invocation);
                }
            }

            // Contexts and their DbSet entities: register mappings (so unmapped tables are reported even if never queried).
            foreach (var typeNode in t.State.Analysis.Code.Types.Where(x => x.ProjectId == t.ProjectId && x.Kind == Core.Code.TypeKind.Class))
            {
                if (t.Compilation.Assembly.GetTypeByMetadataName(typeNode.MetadataName) is not { } type || !IsDbContext(type))
                    continue;
                foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
                {
                    if (DbSetEntity(property.Type) is { } entity)
                        ef.Mapping(t, type, entity);
                }
            }
        }

        private void CollectToTable(TargetContext t, IInvocationOperation invocation, SyntaxNode syntax)
        {
            var receiver = invocation.Arguments.FirstOrDefault()?.Value is { } r ? Unwrap(r).Type as INamedTypeSymbol : null;
            if (receiver is not { TypeArguments.Length: 1 } || _state.TypeId(receiver.TypeArguments[0]) is not { } entityId)
                return; // non-generic EntityTypeBuilder: the entity is not known statically

            var nameArgument = Argument(invocation, "name");
            if (nameArgument is null)
                return; // ToTable(Action<TableBuilder>) overloads: no name change
            var name = ConstantString(nameArgument);
            var schemaArgument = Argument(invocation, "schema");
            var schema = schemaArgument is null ? null : ConstantString(schemaArgument);
            if (name is null || (schemaArgument is not null && schema is null))
            {
                t.State.Diagnostic(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlNotConstant, DiagnosticSource.CodeAnalysis,
                    $"ToTable for '{entityId}' uses a name/schema that is not a compile-time constant; the mapping falls back to conventions.",
                    t.ProjectId, t.State.Location(syntax)));
                return;
            }
            _fluent[entityId] = (name, schema);
        }

        private void CollectDefaultSchema(TargetContext t, SemanticModel model, IInvocationOperation invocation, SyntaxNode syntax)
        {
            var context = model.GetEnclosingSymbol(syntax.SpanStart)?.ContainingType;
            if (context is null || !IsDbContext(context) || _state.TypeId(context) is not { } contextId)
                return;
            if (Argument(invocation, "schema") is { } schemaArgument && ConstantString(schemaArgument) is { } schema)
                _defaultSchema[contextId] = schema;
        }

        private void CollectColumnName(IInvocationOperation invocation)
        {
            // modelBuilder.Entity<T>().Property(e => e.Prop).HasColumnName("col")
            var receiver = invocation.Arguments.FirstOrDefault()?.Value is { } r ? Unwrap(r) : null;
            if (receiver is IInvocationOperation { TargetMethod.Name: "Property" } property
                && property.Arguments.SelectMany(a => a.Value.DescendantsAndSelf()).OfType<IPropertyReferenceOperation>().FirstOrDefault()?.Property is { } prop
                && Argument(invocation, "name") is { } nameArgument && ConstantString(nameArgument) is { } column)
                _columnNames[PropertyKey(prop)] = column;
        }

        public bool IsEntity(INamedTypeSymbol context, ITypeSymbol type)
            => _state.TypeId(type) is { } id && _state.TypeId(context) is { } contextId
               && (_mappings.ContainsKey((contextId, id)) || _fluent.ContainsKey(id) || HasTableAttribute(type));

        public EfEntityMapping? Mapping(TargetContext t, INamedTypeSymbol context, ITypeSymbol entity)
        {
            if (_state.TypeId(context) is not { } contextId || _state.TypeId(entity) is not { } entityId)
                return null;

            if (!_mappingTfms.TryGetValue((contextId, entityId), out var tfms))
                _mappingTfms[(contextId, entityId)] = tfms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            tfms.Add(t.TargetFramework);

            if (_mappings.TryGetValue((contextId, entityId), out var existing))
                return existing;

            string name;
            string? schema = null;
            EfMappingRule rule;
            var attribute = entity.GetAttributes().FirstOrDefault(a => a.AttributeClass is { } c && TypeIds.IsType(c, "System.ComponentModel.DataAnnotations.Schema", "TableAttribute"));
            if (_fluent.TryGetValue(entityId, out var fluent))
            {
                (name, schema, rule) = (fluent.Name, fluent.Schema, EfMappingRule.FluentToTable);
            }
            else if (attribute?.ConstructorArguments.FirstOrDefault().Value is string attributeName)
            {
                name = attributeName;
                schema = attribute.NamedArguments.FirstOrDefault(n => n.Key == "Schema").Value.Value as string;
                rule = EfMappingRule.TableAttribute;
            }
            else if (context.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(p =>
                         DbSetEntity(p.Type) is { } e && SymbolEqualityComparer.Default.Equals(e, entity)) is { } dbSet)
            {
                (name, rule) = (dbSet.Name, EfMappingRule.DbSetPropertyName);
            }
            else
            {
                (name, rule) = (entity.Name, EfMappingRule.TypeName);
            }

            schema ??= _defaultSchema.GetValueOrDefault(contextId) ?? "dbo";
            var mappedName = DbIds.Object(schema, name);
            var tableId = _state.TableOrView(schema, name);
            if (tableId is null)
            {
                _state.Diagnostic(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.EntityTableUnresolved, DiagnosticSource.CodeAnalysis,
                    $"EF Core entity '{entityId}' maps to '{mappedName}' ({rule}), which is not a table or view in the catalog.", t.ProjectId));
            }

            var mapping = new EfEntityMapping(entityId, contextId, mappedName, tableId, rule, []);
            _mappings[(contextId, entityId)] = mapping;
            return mapping;
        }

        public string ColumnName(IPropertySymbol property)
        {
            if (_columnNames.TryGetValue(PropertyKey(property), out var fluent))
                return fluent;
            var attribute = property.GetAttributes().FirstOrDefault(a => a.AttributeClass is { } c && TypeIds.IsType(c, "System.ComponentModel.DataAnnotations.Schema", "ColumnAttribute"));
            return attribute?.ConstructorArguments.FirstOrDefault().Value as string ?? property.Name;
        }

        public IEnumerable<EfEntityMapping> Mappings(Func<(string, string), List<string>> orderedTfms)
            => _mappings.Where(kv => kv.Value is not null).Select(kv => kv.Value! with { TargetFrameworks = orderedTfms(kv.Key) });

        public IReadOnlyCollection<string> MappingTfms((string Context, string Entity) key) => _mappingTfms.GetValueOrDefault(key) ?? [];

        private static bool HasTableAttribute(ITypeSymbol type)
            => type.GetAttributes().Any(a => a.AttributeClass is { } c && TypeIds.IsType(c, "System.ComponentModel.DataAnnotations.Schema", "TableAttribute"));

        private static string PropertyKey(IPropertySymbol property)
            => property.OriginalDefinition.GetDocumentationCommentId() ?? property.ToDisplayString();
    }

    // ==================================================================== state

    private sealed record TargetContext(
        State State, string ProjectId, string TargetFramework, List<string> TfmOrder, Compilation Compilation,
        IReadOnlyList<SyntaxTree> Trees, CancellationToken CancellationToken);

    private sealed record ExecuteKey(string MemberId, string ProcedureId, DataTechnology Technology, LinkVia Via);

    private sealed record AccessKey(string MemberId, string ObjectId, TableAccessKind Access, WriteOperation? Operation, DataTechnology Technology, LinkVia Via);

    private sealed class State
    {
        private readonly Dictionary<string, string> _objects = new(StringComparer.OrdinalIgnoreCase); // "schema.name" → ID
        private readonly Dictionary<string, Dictionary<string, string>> _columns = new(StringComparer.Ordinal); // object ID → column name → ID
        private readonly HashSet<string> _memberIds;
        private readonly Dictionary<ExecuteKey, (HashSet<SourceLocation> Locations, HashSet<string> Tfms, List<string> Order)> _executes = [];
        private readonly Dictionary<AccessKey, (SortedSet<string> Columns, HashSet<SourceLocation> Locations, HashSet<string> Tfms, List<string> Order)> _accesses = [];
        private readonly List<AnalysisDiagnostic> _diagnostics = [];
        private readonly HashSet<AnalysisDiagnostic> _seen = [];

        public State(string solutionDirectory, CodeAnalysisResult analysis, DatabaseInventory database)
        {
            SolutionDirectory = solutionDirectory;
            Analysis = analysis;
            Catalog = new SqlCatalog(database);
            Ef = new EfModel(this);
            _memberIds = analysis.Code.Members.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var (id, schema, name, columns) in database.Tables.Select(x => (x.Id, x.Schema, x.Name, x.Columns))
                         .Concat(database.Views.Select(v => (v.Id, v.Schema, v.Name, v.Columns))))
            {
                _objects[$"{schema}\0{name}"] = id;
                _columns[id] = columns.ToDictionary(c => c.Name, c => c.Id, StringComparer.OrdinalIgnoreCase);
            }
        }

        public string SolutionDirectory { get; }
        public CodeAnalysisResult Analysis { get; }
        public SqlCatalog Catalog { get; }
        public EfModel Ef { get; }
        public Dictionary<string, string> AssemblyToProject { get; } = new(StringComparer.Ordinal);

        public string? TableOrView(string schema, string name) => _objects.GetValueOrDefault($"{schema}\0{name}");

        public string? Column(string objectId, string name) => _columns.GetValueOrDefault(objectId)?.GetValueOrDefault(name);

        public string? TypeId(ITypeSymbol type)
        {
            if (type is not INamedTypeSymbol named || named.OriginalDefinition.ContainingAssembly is not { } assembly
                || !AssemblyToProject.TryGetValue(assembly.Identity.Name, out var projectId))
                return null;
            return TypeIds.TypeId(projectId, TypeIds.MetadataName(named.OriginalDefinition, SolutionDirectory));
        }

        public string? MemberId(ISymbol symbol)
        {
            var definition = symbol.OriginalDefinition;
            if (definition.ContainingAssembly is null || !AssemblyToProject.TryGetValue(definition.ContainingAssembly.Identity.Name, out var projectId))
                return null;
            var suffix = definition.ContainingType is { } t ? TypeIds.FileLocalSuffix(t, SolutionDirectory) : null;
            var id = $"{projectId}|{definition.GetDocumentationCommentId()}" + (suffix is null ? "" : "@" + suffix);
            return _memberIds.Contains(id) ? id : null;
        }

        public SourceLocation Location(SyntaxNode node)
        {
            var span = node.GetLocation().GetLineSpan();
            return new SourceLocation(PathUtil.ToId(SolutionDirectory, Path.GetFullPath(node.SyntaxTree.FilePath)),
                span.StartLinePosition.Line + 1, span.EndLinePosition.Line + 1);
        }

        public void AddExecute(ExecuteKey key, SourceLocation location, string tfm, List<string> order)
        {
            if (!_executes.TryGetValue(key, out var entry))
                _executes[key] = entry = ([], new HashSet<string>(StringComparer.OrdinalIgnoreCase), order);
            entry.Locations.Add(location);
            entry.Tfms.Add(tfm);
        }

        public void AddAccess(AccessKey key, IEnumerable<string> columns, SourceLocation location, string tfm, List<string> order)
        {
            if (!_accesses.TryGetValue(key, out var entry))
                _accesses[key] = entry = (new SortedSet<string>(StringComparer.Ordinal), [], new HashSet<string>(StringComparer.OrdinalIgnoreCase), order);
            entry.Columns.UnionWith(columns);
            entry.Locations.Add(location);
            entry.Tfms.Add(tfm);
        }

        public void Diagnostic(AnalysisDiagnostic diagnostic)
        {
            if (_seen.Add(diagnostic))
                _diagnostics.Add(diagnostic);
        }

        public CodeDbLinkInventory ToInventory()
        {
            static List<SourceLocation> Ordered(IEnumerable<SourceLocation> locations)
                => locations.OrderBy(l => l.Path, StringComparer.Ordinal).ThenBy(l => l.StartLine).ToList();

            var tfmOrders = Analysis.Code.Types.GroupBy(t => t.ProjectId).ToDictionary(g => g.Key, g => g.First().TargetFrameworks.ToList());
            List<string> MappingOrder((string Context, string Entity) key)
            {
                var tfms = Ef.MappingTfms(key);
                var order = tfmOrders.GetValueOrDefault(key.Context.Split('|')[0]) ?? tfms.ToList();
                return order.Where(tfms.Contains).ToList();
            }

            return new CodeDbLinkInventory(
                Ef.Mappings(MappingOrder).OrderBy(m => m.EntityTypeId, StringComparer.Ordinal).ThenBy(m => m.ContextTypeId, StringComparer.Ordinal).ToList(),
                _executes.Select(kv => new ExecutesEdge(kv.Key.MemberId, kv.Key.ProcedureId, kv.Key.Technology, kv.Key.Via,
                        Ordered(kv.Value.Locations), kv.Value.Order.Where(kv.Value.Tfms.Contains).ToList()))
                    .OrderBy(e => e.MemberId, StringComparer.Ordinal).ThenBy(e => e.ProcedureId, StringComparer.Ordinal).ThenBy(e => e.Via).ToList(),
                _accesses.Select(kv => new TableAccessEdge(kv.Key.MemberId, kv.Key.ObjectId, kv.Key.Access, kv.Key.Operation, kv.Value.Columns.ToList(),
                        kv.Key.Technology, kv.Key.Via, Ordered(kv.Value.Locations), kv.Value.Order.Where(kv.Value.Tfms.Contains).ToList()))
                    .OrderBy(e => e.MemberId, StringComparer.Ordinal).ThenBy(e => e.ObjectId, StringComparer.Ordinal)
                    .ThenBy(e => e.Access).ThenBy(e => e.Operation).ThenBy(e => e.Via).ToList(),
                _diagnostics
                    .OrderBy(d => d.Location?.Path ?? "", StringComparer.Ordinal)
                    .ThenBy(d => d.Location?.StartLine ?? 0)
                    .ThenBy(d => d.Code, StringComparer.Ordinal)
                    .ThenBy(d => d.Message, StringComparer.Ordinal)
                    .ToList());
        }
    }
}
