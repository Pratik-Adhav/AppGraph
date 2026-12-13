using AppGraph.Core.Code;
using AppGraph.Core.Database;
using AppGraph.Core.Diagnostics;
using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace AppGraph.DbAnalysis;

/// <summary>
/// Layer 3b: parses every view/procedure/function definition with ScriptDom (TSql160Parser) and derives READS, WRITES,
/// CALLS and column-level accesses, then cross-checks against sys.sql_expression_dependencies. Pure: no database access.
/// </summary>
/// <remarks>
/// <para><b>How.</b> One visitor walks a module and records query scopes (SELECT/UPDATE/DELETE/INSERT/MERGE specifications,
/// each with its parent), every scope's row sources (catalog objects, CTEs, derived tables, table variables, temp tables,
/// table-valued functions), column references, write targets and EXEC calls. Column references are resolved only after the
/// walk, because ScriptDom visits a SELECT list before its FROM clause.</para>
/// <para><b>READS</b>: a table/view used as a row source (FROM, JOIN, subquery, MERGE USING, INSERT…SELECT), or a write target
/// whose columns are read (UPDATE … WHERE Id = @id reads Id). <b>WRITES</b>: INSERT/UPDATE/DELETE/MERGE targets, SELECT INTO,
/// OUTPUT INTO, TRUNCATE (as DELETE). <b>CALLS</b>: EXEC procedure; schema-qualified UDF calls and table-valued functions.</para>
/// <para><b>Columns</b>: reads are resolved column references (innermost scope first, then outer scopes for correlated
/// subqueries) and SELECT * expanded from the catalog. Writes are SET targets and INSERT column lists; an INSERT without a
/// column list writes every insertable column (not identity, computed or rowversion). COUNT(*) reads no column. Columns of
/// CTEs, derived tables, table variables and inserted/deleted are not base columns and are not recorded.</para>
/// <para><b>Names</b> resolve case-insensitively (default collation). A single-part name matching a CTE in scope is that CTE,
/// never a table. Other unqualified names resolve to dbo, then the module's schema (SQL005: the real schema depends on the
/// caller's default schema). Three/four-part names are cross-database and not resolved.</para>
/// <para><b>Dynamic SQL</b> (EXEC(@sql), EXEC('…'), sp_executesql, EXEC @procVariable) is reported (SQL002) and makes the
/// module <see cref="Analyzability.Partial"/>. The SQL string is never inspected: whatever it touches is unknown.</para>
/// </remarks>
public static class SqlModuleAnalyzer
{
    public static SqlRelationshipInventory Analyze(DatabaseInventory database)
    {
        var catalog = new SqlCatalog(database).Inner;
        var output = new Output();

        var modules = database.Views.Select(v => (v.Id, v.Schema, SqlModuleKind.View, v.Definition))
            .Concat(database.Procedures.Select(p => (p.Id, p.Schema, SqlModuleKind.Procedure, p.Definition)))
            .Concat(database.Functions.Select(f => (f.Id, f.Schema, SqlModuleKind.Function, f.Definition)))
            .OrderBy(m => m.Id, StringComparer.Ordinal);

        var moduleResults = new List<SqlModule>();
        foreach (var (id, schema, kind, definition) in modules)
            moduleResults.Add(AnalyzeModule(catalog, output, id, schema, kind, definition));

        var check = CrossCheck(database, catalog, output);
        return output.ToInventory(moduleResults, check);
    }

    /// <summary>
    /// Analyzes a SQL text that is not a module (inline SQL from application code) as if it were the body of a module with
    /// ID <paramref name="ownerId"/>. Unqualified names resolve to dbo (SQL005). Dynamic SQL inside it is reported the same way.
    /// </summary>
    public static SqlTextAnalysis AnalyzeText(SqlCatalog catalog, string sql, string ownerId)
    {
        var output = new Output();
        var parser = new TSql160Parser(initialQuotedIdentifiers: true);
        var fragment = parser.Parse(new StringReader(sql), out var errors);
        if (errors.Count > 0)
        {
            foreach (var error in errors)
                output.Diagnostic(DiagnosticSeverity.Error, DiagnosticCodes.SqlParseFailed, $"SQL text could not be parsed: {error.Message}", ownerId, error.Line);
            var failed = output.ToInventory([], []);
            return new SqlTextAnalysis(Analyzability.None, [], [], [], [], failed.Diagnostics);
        }

        var visitor = new ModuleVisitor(catalog.Inner, output, ownerId, "dbo");
        fragment.Accept(visitor);
        visitor.Resolve();
        var result = output.ToInventory([], []);
        return new SqlTextAnalysis(
            visitor.DynamicSqlLines.Count > 0 ? Analyzability.Partial : Analyzability.Full,
            result.Reads, result.Writes, result.Calls, result.ColumnAccesses, result.Diagnostics);
    }

    private static SqlModule AnalyzeModule(Catalog catalog, Output output, string id, string schema, SqlModuleKind kind, string? definition)
    {
        if (definition is null)
            return new SqlModule(id, kind, Analyzability.None, []); // already reported by Layer 3a (DB003)

        var parser = new TSql160Parser(initialQuotedIdentifiers: true);
        var fragment = parser.Parse(new StringReader(definition), out var errors);
        if (errors.Count > 0)
        {
            foreach (var error in errors)
                output.Diagnostic(DiagnosticSeverity.Error, DiagnosticCodes.SqlParseFailed, $"'{id}' could not be parsed: {error.Message}", id, error.Line);
            return new SqlModule(id, kind, Analyzability.None, []);
        }

        var visitor = new ModuleVisitor(catalog, output, id, schema);
        fragment.Accept(visitor);
        visitor.Resolve();

        var dynamicLines = visitor.DynamicSqlLines.Distinct().Order().ToList();
        return new SqlModule(id, kind, dynamicLines.Count > 0 ? Analyzability.Partial : Analyzability.Full, dynamicLines);
    }

    private static List<DependencyComparison> CrossCheck(DatabaseInventory database, Catalog catalog, Output output)
    {
        var parser = output.ReferencedObjects();
        var catalogRefs = database.Dependencies
            .Where(d => d.ReferencedId is not null && catalog.Contains(d.ReferencedId))
            .Select(d => (d.ReferencingId, ReferencedId: d.ReferencedId!))
            .ToHashSet();
        var modules = database.Views.Select(v => v.Id).Concat(database.Procedures.Select(p => p.Id)).Concat(database.Functions.Select(f => f.Id)).ToHashSet();

        var result = new List<DependencyComparison>();
        foreach (var pair in parser.Union(catalogRefs).Where(p => modules.Contains(p.ReferencingId)).Distinct()
                     .OrderBy(p => p.ReferencingId, StringComparer.Ordinal).ThenBy(p => p.ReferencedId, StringComparer.Ordinal))
        {
            var agreement = (parser.Contains(pair), catalogRefs.Contains(pair)) switch
            {
                (true, true) => DependencyAgreement.Agree,
                (false, true) => DependencyAgreement.CatalogOnly,
                _ => DependencyAgreement.ParserOnly,
            };
            result.Add(new DependencyComparison(pair.ReferencingId, pair.ReferencedId, agreement));
            if (agreement != DependencyAgreement.Agree)
            {
                var why = agreement == DependencyAgreement.CatalogOnly
                    ? "sys.sql_expression_dependencies lists it but the parser found no reference"
                    : "the parser found a reference that sys.sql_expression_dependencies does not list";
                output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.DependencyDisagreement,
                    $"'{pair.ReferencingId}' → '{pair.ReferencedId}': {why}.", pair.ReferencingId, null);
            }
        }
        return result;
    }

    // ==================================================================== catalog

    internal enum ObjectKind { Table, View, Procedure, Function }

    internal sealed record CatalogObject(string Id, string Schema, string Name, ObjectKind Kind, IReadOnlyList<DbColumn> Columns)
    {
        public DbColumn? Column(string name) => Columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    internal sealed class Catalog
    {
        private readonly Dictionary<(string Schema, string Name), CatalogObject> _objects = new(new NameComparer());
        private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

        public Catalog(DatabaseInventory db)
        {
            DatabaseName = db.DatabaseName;
            foreach (var t in db.Tables) Add(new CatalogObject(t.Id, t.Schema, t.Name, ObjectKind.Table, t.Columns));
            foreach (var v in db.Views) Add(new CatalogObject(v.Id, v.Schema, v.Name, ObjectKind.View, v.Columns));
            foreach (var p in db.Procedures) Add(new CatalogObject(p.Id, p.Schema, p.Name, ObjectKind.Procedure, []));
            foreach (var f in db.Functions) Add(new CatalogObject(f.Id, f.Schema, f.Name, ObjectKind.Function, f.Columns));
        }

        public string DatabaseName { get; }

        public bool Contains(string id) => _ids.Contains(id);

        public CatalogObject? Find(string schema, string name) => _objects.GetValueOrDefault((schema, name));

        private void Add(CatalogObject o)
        {
            _objects[(o.Schema, o.Name)] = o;
            _ids.Add(o.Id);
        }

        private sealed class NameComparer : IEqualityComparer<(string Schema, string Name)>
        {
            public bool Equals((string Schema, string Name) x, (string Schema, string Name) y)
                => string.Equals(x.Schema, y.Schema, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);

            public int GetHashCode((string Schema, string Name) obj)
                => HashCode.Combine(obj.Schema.ToUpperInvariant(), obj.Name.ToUpperInvariant());
        }
    }

    // ==================================================================== output aggregation

    private sealed class Output
    {
        private readonly Dictionary<(string Module, string Object), SortedSet<int>> _reads = [];
        private readonly Dictionary<(string Module, string Object, WriteOperation Op), (SortedSet<string> Columns, SortedSet<int> Lines)> _writes = [];
        private readonly Dictionary<(string Module, string? TargetId, string Name, SqlCallTargetKind Kind), SortedSet<int>> _calls = [];
        private readonly Dictionary<(string Module, string Column, ColumnAccessKind Access, WriteOperation? Op), SortedSet<int>> _columns = [];
        private readonly List<AnalysisDiagnostic> _diagnostics = [];
        private readonly HashSet<AnalysisDiagnostic> _seen = [];

        public void Read(string module, string objectId, int line) => Lines(_reads, (module, objectId)).Add(line);

        public void Write(string module, string objectId, WriteOperation op, IEnumerable<string> columns, int line)
        {
            if (!_writes.TryGetValue((module, objectId, op), out var entry))
                _writes[(module, objectId, op)] = entry = (new SortedSet<string>(StringComparer.Ordinal), []);
            entry.Columns.UnionWith(columns);
            entry.Lines.Add(line);
        }

        public void Call(string module, string? targetId, string name, SqlCallTargetKind kind, int line)
            => Lines(_calls, (module, targetId, name, kind)).Add(line);

        public void Column(string module, string columnId, ColumnAccessKind access, WriteOperation? op, int line)
            => Lines(_columns, (module, columnId, access, op)).Add(line);

        public void Diagnostic(DiagnosticSeverity severity, string code, string message, string moduleId, int? line)
        {
            var d = new AnalysisDiagnostic(severity, code, DiagnosticSource.Database, message, null,
                line is null ? null : new SourceLocation(moduleId, line.Value, line.Value));
            if (_seen.Add(d))
                _diagnostics.Add(d);
        }

        /// <summary>(module, object) pairs the parser resolved, for the cross-check.</summary>
        public HashSet<(string ReferencingId, string ReferencedId)> ReferencedObjects()
            => _reads.Keys.Select(k => (k.Module, k.Object))
                .Concat(_writes.Keys.Select(k => (k.Module, k.Object)))
                .Concat(_calls.Keys.Where(k => k.TargetId is not null).Select(k => (k.Module, k.TargetId!)))
                .ToHashSet();

        public SqlRelationshipInventory ToInventory(List<SqlModule> modules, List<DependencyComparison> check)
            => new(
                modules,
                _reads.Select(kv => new SqlReadEdge(kv.Key.Module, kv.Key.Object, kv.Value.ToList()))
                    .OrderBy(e => e.ModuleId, StringComparer.Ordinal).ThenBy(e => e.ObjectId, StringComparer.Ordinal).ToList(),
                _writes.Select(kv => new SqlWriteEdge(kv.Key.Module, kv.Key.Object, kv.Key.Op, kv.Value.Columns.ToList(), kv.Value.Lines.ToList()))
                    .OrderBy(e => e.ModuleId, StringComparer.Ordinal).ThenBy(e => e.ObjectId, StringComparer.Ordinal).ThenBy(e => e.Operation).ToList(),
                _calls.Select(kv => new SqlCallEdge(kv.Key.Module, kv.Key.TargetId, kv.Key.Name, kv.Key.Kind, kv.Value.ToList()))
                    .OrderBy(e => e.ModuleId, StringComparer.Ordinal).ThenBy(e => e.TargetName, StringComparer.Ordinal).ToList(),
                _columns.Select(kv => new SqlColumnAccess(kv.Key.Module, kv.Key.Column, kv.Key.Access, kv.Key.Op, kv.Value.ToList()))
                    .OrderBy(e => e.ModuleId, StringComparer.Ordinal).ThenBy(e => e.ColumnId, StringComparer.Ordinal)
                    .ThenBy(e => e.Access).ThenBy(e => e.Operation).ToList(),
                check,
                _diagnostics
                    .OrderBy(d => d.Location?.Path ?? "", StringComparer.Ordinal)
                    .ThenBy(d => d.Location?.StartLine ?? 0)
                    .ThenBy(d => d.Code, StringComparer.Ordinal)
                    .ThenBy(d => d.Message, StringComparer.Ordinal)
                    .ToList());

        private static SortedSet<int> Lines<TKey>(Dictionary<TKey, SortedSet<int>> map, TKey key) where TKey : notnull
        {
            if (!map.TryGetValue(key, out var set))
                map[key] = set = [];
            return set;
        }
    }

    // ==================================================================== visitor

    private enum SourceKind { Catalog, Cte, Derived, TableVariable, TempTable, Function, External, Unresolved }

    private sealed record Source(string ExposedName, string? SchemaName, SourceKind Kind, CatalogObject? Object);

    private sealed class Scope(Scope? parent)
    {
        public Scope? Parent { get; } = parent;
        public List<Source> Sources { get; } = [];
        public HashSet<string> SelectAliases { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class PendingWrite(Scope scope, WriteOperation operation, int line)
    {
        public Scope Scope { get; } = scope;
        public WriteOperation Operation { get; } = operation;
        public int Line { get; } = line;
        public TableReference? TargetReference { get; init; }
        public SchemaObjectName? TargetName { get; init; }
        public Source? Target { get; set; }
        public List<ColumnReferenceExpression> Columns { get; } = [];
        public bool AllInsertableColumns { get; set; }
    }

    private sealed class ModuleVisitor(Catalog catalog, Output output, string moduleId, string moduleSchema) : TSqlFragmentVisitor
    {
        private readonly Stack<Scope> _scopes = new();
        private readonly Stack<HashSet<string>> _ctes = new();
        private readonly List<(ColumnReferenceExpression Node, Scope Scope)> _columns = [];
        private readonly List<(SelectStarExpression Node, Scope Scope)> _stars = [];
        private readonly List<PendingWrite> _writes = [];
        private PendingWrite? _currentWrite;

        public List<int> DynamicSqlLines { get; } = [];

        private Scope? Current => _scopes.Count > 0 ? _scopes.Peek() : null;

        private Scope Push()
        {
            var scope = new Scope(Current);
            _scopes.Push(scope);
            return scope;
        }

        // ---------------------------------------------------------------- CTE frames (statement-wide)

        public override void ExplicitVisit(InsertStatement node) => WithCtes(node.WithCtesAndXmlNamespaces, () => base.ExplicitVisit(node));
        public override void ExplicitVisit(UpdateStatement node) => WithCtes(node.WithCtesAndXmlNamespaces, () => base.ExplicitVisit(node));
        public override void ExplicitVisit(DeleteStatement node) => WithCtes(node.WithCtesAndXmlNamespaces, () => base.ExplicitVisit(node));
        public override void ExplicitVisit(MergeStatement node) => WithCtes(node.WithCtesAndXmlNamespaces, () => base.ExplicitVisit(node));

        private void WithCtes(WithCtesAndXmlNamespaces? with, Action visit)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var cte in with?.CommonTableExpressions ?? [])
                names.Add(cte.ExpressionName.Value);
            _ctes.Push(names);
            try { visit(); }
            finally { _ctes.Pop(); }
        }

        private bool IsCte(SchemaObjectName name)
            => name.SchemaIdentifier is null && name.DatabaseIdentifier is null && _ctes.Any(f => f.Contains(name.BaseIdentifier.Value));

        // ---------------------------------------------------------------- scopes

        public override void ExplicitVisit(QuerySpecification node)
        {
            var scope = Push();
            foreach (var element in node.SelectElements.OfType<SelectScalarExpression>())
            {
                if (element.ColumnName?.Value is { } alias)
                    scope.SelectAliases.Add(alias);
            }
            try
            {
                base.ExplicitVisit(node);
            }
            finally
            {
                _scopes.Pop();
            }
        }

        public override void ExplicitVisit(SelectStatement node)
        {
            WithCtes(node.WithCtesAndXmlNamespaces, () =>
            {
                base.ExplicitVisit(node);
                if (node.Into is { } into)
                    _writes.Add(new PendingWrite(Current ?? new Scope(null), WriteOperation.Insert, node.StartLine) { TargetName = into, AllInsertableColumns = true });
            });
        }

        public override void ExplicitVisit(UpdateSpecification node)
        {
            var scope = Push();
            var write = new PendingWrite(scope, WriteOperation.Update, node.StartLine) { TargetReference = node.Target };
            _writes.Add(write);
            var previous = _currentWrite;
            _currentWrite = write;
            try
            {
                foreach (var set in node.SetClauses)
                    set.Accept(this);
                node.FromClause?.Accept(this);
                node.WhereClause?.Accept(this);
                VisitModificationCommon(node);
            }
            finally
            {
                _currentWrite = previous;
                _scopes.Pop();
            }
        }

        public override void ExplicitVisit(DeleteSpecification node)
        {
            var scope = Push();
            _writes.Add(new PendingWrite(scope, WriteOperation.Delete, node.StartLine) { TargetReference = node.Target });
            try
            {
                node.FromClause?.Accept(this);
                node.WhereClause?.Accept(this);
                VisitModificationCommon(node);
            }
            finally
            {
                _scopes.Pop();
            }
        }

        public override void ExplicitVisit(InsertSpecification node)
        {
            var scope = Push();
            var write = new PendingWrite(scope, WriteOperation.Insert, node.StartLine) { TargetReference = node.Target };
            write.Columns.AddRange(node.Columns);
            write.AllInsertableColumns = node.Columns.Count == 0;
            _writes.Add(write);
            try
            {
                node.InsertSource?.Accept(this);
                VisitModificationCommon(node);
            }
            finally
            {
                _scopes.Pop();
            }
        }

        public override void ExplicitVisit(MergeSpecification node)
        {
            var scope = Push();
            var write = new PendingWrite(scope, WriteOperation.Merge, node.StartLine) { TargetReference = node.Target };
            _writes.Add(write);

            // The target is a row source for ON / WHEN conditions and SET expressions, exposed under its alias.
            if (node.Target is NamedTableReference target)
            {
                var source = ResolveSource(target.SchemaObject, node.TableAlias?.Value ?? target.Alias?.Value, node.StartLine);
                scope.Sources.Add(source);
                write.Target = source;
            }

            var previous = _currentWrite;
            _currentWrite = write;
            try
            {
                node.TableReference?.Accept(this);
                node.SearchCondition?.Accept(this);
                foreach (var action in node.ActionClauses)
                    action.Accept(this);
                VisitModificationCommon(node);
            }
            finally
            {
                _currentWrite = previous;
                _scopes.Pop();
            }
        }

        public override void ExplicitVisit(InsertMergeAction node)
        {
            if (_currentWrite is { } write)
            {
                write.Columns.AddRange(node.Columns);
                if (node.Columns.Count == 0)
                    write.AllInsertableColumns = true;
            }
            node.Source?.Accept(this);
        }

        public override void ExplicitVisit(AssignmentSetClause node)
        {
            if (_currentWrite is { } write && node.Column is { } column)
                write.Columns.Add(column);
            node.NewValue?.Accept(this);
        }

        private void VisitModificationCommon(DataModificationSpecification node)
        {
            node.TopRowFilter?.Accept(this);
            node.OutputClause?.Accept(this);
            node.OutputIntoClause?.Accept(this);
        }

        public override void ExplicitVisit(OutputIntoClause node)
        {
            foreach (var column in node.SelectColumns)
                column.Accept(this);
            if (node.IntoTable is NamedTableReference into && Current is { } scope)
            {
                var write = new PendingWrite(scope, WriteOperation.Insert, node.StartLine) { TargetName = into.SchemaObject };
                write.Columns.AddRange(node.IntoTableColumns);
                write.AllInsertableColumns = node.IntoTableColumns.Count == 0;
                _writes.Add(write);
            }
        }

        public override void ExplicitVisit(TruncateTableStatement node)
            => _writes.Add(new PendingWrite(Current ?? new Scope(null), WriteOperation.Delete, node.StartLine) { TargetName = node.TableName });

        // ---------------------------------------------------------------- row sources

        public override void ExplicitVisit(NamedTableReference node)
        {
            var source = ResolveSource(node.SchemaObject, node.Alias?.Value, node.StartLine);
            Current?.Sources.Add(source);
            if (source.Object is { Kind: ObjectKind.Table or ObjectKind.View } o)
                output.Read(moduleId, o.Id, node.StartLine);
            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(QueryDerivedTable node)
        {
            Current?.Sources.Add(new Source(node.Alias?.Value ?? "", null, SourceKind.Derived, null));
            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(VariableTableReference node)
        {
            Current?.Sources.Add(new Source(node.Alias?.Value ?? node.Variable.Name, null, SourceKind.TableVariable, null));
            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(SchemaObjectFunctionTableReference node)
        {
            var target = ResolveCallTarget(node.SchemaObject, ObjectKind.Function, node.StartLine);
            Current?.Sources.Add(new Source(node.Alias?.Value ?? node.SchemaObject.BaseIdentifier.Value, null, SourceKind.Function, null));
            _ = target;
            base.ExplicitVisit(node);
        }

        /// <summary>Resolves a table-like name to a row source (CTE, temp table, catalog object, cross-database or unresolved).</summary>
        private Source ResolveSource(SchemaObjectName name, string? alias, int line)
        {
            var exposed = alias ?? name.BaseIdentifier.Value;
            if (IsCte(name))
                return new Source(exposed, null, SourceKind.Cte, null);
            if (name.BaseIdentifier.Value.StartsWith('#'))
                return new Source(exposed, null, SourceKind.TempTable, null);
            if (IsCrossDatabase(name))
                return new Source(exposed, null, SourceKind.External, null);

            var found = FindObject(name, line);
            if (found is null)
            {
                output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlObjectUnresolved,
                    $"'{moduleId}' references '{Written(name)}', which is not a table, view, procedure or function in the catalog.", moduleId, line);
                return new Source(exposed, name.SchemaIdentifier?.Value, SourceKind.Unresolved, null);
            }
            return new Source(exposed, found.Schema, SourceKind.Catalog, found);
        }

        private bool IsCrossDatabase(SchemaObjectName name)
            => name.ServerIdentifier is not null
               || (name.DatabaseIdentifier is { } db && !string.Equals(db.Value, catalog.DatabaseName, StringComparison.OrdinalIgnoreCase));

        private CatalogObject? FindObject(SchemaObjectName name, int line)
        {
            var baseName = name.BaseIdentifier.Value;
            if (name.SchemaIdentifier is { } schema)
                return catalog.Find(schema.Value, baseName);

            foreach (var candidate in new[] { "dbo", moduleSchema }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (catalog.Find(candidate, baseName) is { } found)
                {
                    output.Diagnostic(DiagnosticSeverity.Info, DiagnosticCodes.SqlSchemaAssumed,
                        $"'{moduleId}' references '{baseName}' without a schema; resolved to '{found.Id}' (at run time SQL Server uses the caller's default schema first).",
                        moduleId, line);
                    return found;
                }
            }
            return null;
        }

        private static string Written(SchemaObjectName name)
            => string.Join('.', name.Identifiers.Select(i => i.Value));

        // ---------------------------------------------------------------- columns

        public override void ExplicitVisit(ColumnReferenceExpression node)
        {
            // COUNT(*) is ColumnType.Wildcard; $action, $IDENTITY, ... are pseudo columns.
            if (node.ColumnType == ColumnType.Regular && node.MultiPartIdentifier is not null && Current is { } scope)
                _columns.Add((node, scope));
            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(SelectStarExpression node)
        {
            if (Current is { } scope)
                _stars.Add((node, scope));
            base.ExplicitVisit(node);
        }

        // ---------------------------------------------------------------- calls and dynamic SQL

        public override void ExplicitVisit(ExecuteSpecification node)
        {
            switch (node.ExecutableEntity)
            {
                case ExecutableStringList:
                    Dynamic(node.StartLine, "EXEC(<string>) runs dynamic SQL");
                    break;
                case ExecutableProcedureReference { ProcedureReference: { } reference }:
                    if (reference.ProcedureVariable is not null)
                        Dynamic(node.StartLine, $"EXEC {reference.ProcedureVariable.Name} calls a procedure whose name is only known at run time");
                    else if (reference.ProcedureReference?.Name is { } name)
                    {
                        if (string.Equals(name.BaseIdentifier.Value, "sp_executesql", StringComparison.OrdinalIgnoreCase)
                            && (name.SchemaIdentifier is null || string.Equals(name.SchemaIdentifier.Value, "sys", StringComparison.OrdinalIgnoreCase)))
                            Dynamic(node.StartLine, "sp_executesql runs dynamic SQL");
                        else
                            ResolveCallTarget(name, ObjectKind.Procedure, node.StartLine);
                    }
                    break;
            }
            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(FunctionCall node)
        {
            // Built-in functions have no call target; user-defined scalar functions must be schema-qualified.
            if (node.CallTarget is MultiPartIdentifierCallTarget { MultiPartIdentifier: { } target })
            {
                var parts = target.Identifiers.Select(i => i.Value).Append(node.FunctionName.Value).ToList();
                var name = new SchemaObjectName();
                foreach (var part in parts)
                    name.Identifiers.Add(new Identifier { Value = part });
                ResolveCallTarget(name, ObjectKind.Function, node.StartLine);
            }
            base.ExplicitVisit(node);
        }

        private void Dynamic(int line, string what)
        {
            DynamicSqlLines.Add(line);
            output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.DynamicSql,
                $"'{moduleId}' line {line}: {what}; its reads, writes and calls are not analyzed.", moduleId, line);
        }

        private CatalogObject? ResolveCallTarget(SchemaObjectName name, ObjectKind expected, int line)
        {
            var written = Written(name);
            if (IsCrossDatabase(name))
            {
                output.Call(moduleId, null, written, SqlCallTargetKind.CrossDatabase, line);
                return null;
            }
            if (name.SchemaIdentifier is { } schema && string.Equals(schema.Value, "sys", StringComparison.OrdinalIgnoreCase))
            {
                output.Call(moduleId, null, written, SqlCallTargetKind.SystemProcedure, line);
                return null;
            }

            var found = FindObject(name, line);
            if (found is null || found.Kind != expected)
            {
                if (found is null && expected == ObjectKind.Procedure && name.SchemaIdentifier is null
                    && name.BaseIdentifier.Value.StartsWith("sp_", StringComparison.OrdinalIgnoreCase))
                {
                    output.Call(moduleId, null, written, SqlCallTargetKind.SystemProcedure, line); // unqualified sp_* resolves to sys
                    return null;
                }
                output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlObjectUnresolved,
                    $"'{moduleId}' calls '{written}', which is not a {expected.ToString().ToLowerInvariant()} in the catalog.", moduleId, line);
                output.Call(moduleId, null, written, SqlCallTargetKind.Unresolved, line);
                return null;
            }

            output.Call(moduleId, found.Id, written,
                expected == ObjectKind.Procedure ? SqlCallTargetKind.Procedure : SqlCallTargetKind.Function, line);
            return found;
        }

        // ---------------------------------------------------------------- resolution after the walk

        public void Resolve()
        {
            foreach (var write in _writes)
                ResolveWrite(write);
            foreach (var (node, scope) in _columns)
                ResolveColumn(node, scope);
            foreach (var (node, scope) in _stars)
                ResolveStar(node, scope);
        }

        private void ResolveWrite(PendingWrite write)
        {
            if (write.Target is null)
            {
                if (write.TargetReference is NamedTableReference named)
                {
                    // UPDATE p ... FROM dbo.Products AS p: the target names a FROM-clause source.
                    var single = named.SchemaObject.SchemaIdentifier is null ? named.SchemaObject.BaseIdentifier.Value : null;
                    var fromSource = single is null ? null
                        : write.Scope.Sources.FirstOrDefault(s => string.Equals(s.ExposedName, single, StringComparison.OrdinalIgnoreCase));
                    if (fromSource is not null)
                    {
                        write.Target = fromSource;
                    }
                    else
                    {
                        write.Target = ResolveSource(named.SchemaObject, named.Alias?.Value, write.Line);
                        if (write.Operation is WriteOperation.Update or WriteOperation.Delete)
                            write.Scope.Sources.Add(write.Target); // its columns are visible to SET/WHERE
                    }
                }
                else if (write.TargetName is { } targetName)
                {
                    write.Target = ResolveSource(targetName, null, write.Line);
                }
            }

            if (write.Target?.Object is not { Kind: ObjectKind.Table or ObjectKind.View } target)
                return; // table variable, temp table, CTE, cross-database or unresolved: not a catalog write

            var columns = new List<string>();
            if (write.AllInsertableColumns && write.Operation is WriteOperation.Insert or WriteOperation.Merge)
                columns.AddRange(target.Columns.Where(c => c.Identity is null && c.ComputedDefinition is null && c.DataType != "rowversion").Select(c => c.Id));
            foreach (var column in write.Columns)
            {
                var name = column.MultiPartIdentifier.Identifiers[^1].Value;
                if (target.Column(name) is { } c)
                    columns.Add(c.Id);
                else
                    output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlColumnUnresolved,
                        $"'{moduleId}' writes column '{name}', which '{target.Id}' does not have.", moduleId, column.StartLine);
            }

            output.Write(moduleId, target.Id, write.Operation, columns, write.Line);
            foreach (var c in columns.Distinct())
                output.Column(moduleId, c, ColumnAccessKind.Write, write.Operation, write.Line);
        }

        private void ResolveColumn(ColumnReferenceExpression node, Scope scope)
        {
            var parts = node.MultiPartIdentifier.Identifiers.Select(i => i.Value).ToList();
            var columnName = parts[^1];
            var line = node.StartLine;

            if (parts.Count >= 2)
            {
                var qualifier = parts[^2];
                if (parts.Count == 2 && (qualifier.Equals("inserted", StringComparison.OrdinalIgnoreCase) || qualifier.Equals("deleted", StringComparison.OrdinalIgnoreCase)))
                    return; // OUTPUT / trigger pseudo-tables
                var schema = parts.Count >= 3 ? parts[^3] : null;

                for (var s = scope; s is not null; s = s.Parent)
                {
                    var source = s.Sources.FirstOrDefault(src =>
                        string.Equals(src.ExposedName, qualifier, StringComparison.OrdinalIgnoreCase)
                        && (schema is null || string.Equals(src.SchemaName, schema, StringComparison.OrdinalIgnoreCase)));
                    if (source is null)
                        continue;
                    if (source.Object is { } o)
                        RecordColumnRead(o, columnName, line);
                    return; // non-catalog source (CTE, derived, variable, ...): not a base column
                }

                output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlColumnUnresolved,
                    $"'{moduleId}' references '{string.Join('.', parts)}', but no source named '{qualifier}' is in scope.", moduleId, line);
                return;
            }

            for (var s = scope; s is not null; s = s.Parent)
            {
                var candidates = s.Sources.Where(src => src.Object?.Column(columnName) is not null).ToList();
                if (candidates.Count == 1)
                {
                    RecordColumnRead(candidates[0].Object!, columnName, line);
                    return;
                }
                if (candidates.Count > 1)
                {
                    output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlColumnAmbiguous,
                        $"'{moduleId}' references column '{columnName}', which several sources in scope have ({string.Join(", ", candidates.Select(c => c.Object!.Id))}).",
                        moduleId, line);
                    return;
                }
                if (s.Sources.Any(src => src.Kind != SourceKind.Catalog) || s.SelectAliases.Contains(columnName))
                    return; // from a CTE / derived table / variable, or an ORDER BY select-list alias
            }

            output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlColumnUnresolved,
                $"'{moduleId}' references column '{columnName}', which no source in scope has.", moduleId, line);
        }

        private void RecordColumnRead(CatalogObject o, string columnName, int line)
        {
            if (o.Column(columnName) is not { } column)
            {
                output.Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.SqlColumnUnresolved,
                    $"'{moduleId}' references column '{columnName}', which '{o.Id}' does not have.", moduleId, line);
                return;
            }
            if (o.Kind is ObjectKind.Table or ObjectKind.View)
            {
                output.Column(moduleId, column.Id, ColumnAccessKind.Read, null, line);
                output.Read(moduleId, o.Id, line); // reading a column reads the table (e.g. UPDATE ... WHERE)
            }
        }

        private void ResolveStar(SelectStarExpression node, Scope scope)
        {
            var qualifier = node.Qualifier?.Identifiers.Select(i => i.Value).LastOrDefault();
            var sources = qualifier is null
                ? scope.Sources
                : scope.Sources.Where(s => string.Equals(s.ExposedName, qualifier, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var source in sources)
            {
                if (source.Object is { Kind: ObjectKind.Table or ObjectKind.View } o)
                {
                    foreach (var column in o.Columns)
                        output.Column(moduleId, column.Id, ColumnAccessKind.Read, null, node.StartLine);
                }
            }
        }
    }
}
