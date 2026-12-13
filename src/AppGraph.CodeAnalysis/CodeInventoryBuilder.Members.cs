using System.Text.Json;
using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using DiagnosticSeverity = AppGraph.Core.Diagnostics.DiagnosticSeverity;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.CodeAnalysis;

/// <summary>
/// Layer 2b: members (methods, constructors, destructors, operators, conversions, properties, indexers, local functions).
/// </summary>
/// <remarks>
/// <para>
/// <b>Member IDs</b> are <c>{ProjectId}|{documentation-comment ID}</c>. The documentation-comment ID
/// (<c>ISymbol.GetDocumentationCommentId()</c>) is the compiler's standard, documented member identity: it encodes
/// kind (<c>M:</c>/<c>P:</c>), containing type, name, every parameter type (so overloads differ), <c>@</c> for
/// ref/out/in, <c>``N</c> arity for generic methods, <c>`N</c>/<c>``N</c> for type/method type parameters, and the
/// return type for conversion operators. What it omits (nullability, <c>params</c>, ref-vs-out-vs-in, tuple names)
/// cannot be overloaded on in C# (CS0663/CS0111), so it cannot collide for legal code; a guard reports CODE009 anyway.
/// It round-trips via <c>DocumentationCommentId.GetFirstSymbolForDeclarationId</c>, with one exception: the
/// top-level-statements entry point, whose ID Roslyn writes as <c>M:Program.{Main}$(System.String[])</c> but cannot parse
/// back (resolve it with <c>Compilation.GetEntryPoint</c>). The ID is still unique and stable.
/// </para>
/// <para>
/// Two cases need more than the documentation ID: members of file-local types (documentation IDs use the plain type
/// name, so two <c>file class Hidden</c> collide) get <c>@{relative file}</c>; local functions (Roslyn gives them an
/// ambiguous <c>M:Type.Name</c> ID) get <c>{ContainingMemberId}::{Name}({parameter types})</c>.
/// </para>
/// <para>
/// <b>Which members:</b> those with a source declaration that is not implicitly declared. Excluded therefore:
/// implicit default constructors, record-synthesized Equals/GetHashCode/ToString/PrintMembers/Deconstruct/&lt;Clone&gt;$/
/// operators/copy constructor/EqualityContract, and property accessors (folded into their property as
/// <see cref="MemberNode.Getter"/>/<see cref="MemberNode.Setter"/>). Included: record primary constructors and positional
/// properties (Roslyn reports them as declared by the parameter list), and the top-level-statements entry point.
/// Fields and events are out of scope for this stage.
/// </para>
/// </remarks>
public static partial class CodeInventoryBuilder
{
    private static void AnalyzeMembers(TargetContext c, INamedTypeSymbol type, string typeId, string? fileLocalSuffix)
    {
        var implementations = InterfaceImplementations(type);

        foreach (var member in type.GetMembers())
        {
            MemberKind? kind = member switch
            {
                IMethodSymbol m => MethodKindOf(m),
                IPropertySymbol p => p.IsIndexer ? MemberKind.Indexer : MemberKind.Property,
                _ => null, // fields, events, nested types (visited separately)
            };

            if (kind is not null && !member.IsImplicitlyDeclared)
                AnalyzeMember(c, member, kind.Value, typeId, fileLocalSuffix, implementations);
        }
    }

    private static MemberKind? MethodKindOf(IMethodSymbol method) => method.MethodKind switch
    {
        MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation => MemberKind.Method,
        MethodKind.Constructor or MethodKind.StaticConstructor => MemberKind.Constructor,
        MethodKind.Destructor => MemberKind.Destructor,
        MethodKind.UserDefinedOperator => MemberKind.Operator,
        MethodKind.Conversion => MemberKind.Conversion,
        _ => null, // accessors (folded into properties), delegate Invoke, etc.
    };

    private static void AnalyzeMember(
        TargetContext c,
        ISymbol member,
        MemberKind kind,
        string typeId,
        string? fileLocalSuffix,
        Dictionary<ISymbol, List<ISymbol>> implementations)
    {
        var state = c.State;
        var projectId = c.Project.ProjectId;

        // Partial methods/properties: GetMembers returns the definition part; the implementation part is separate.
        var partialImplementation = member switch
        {
            IMethodSymbol m => (ISymbol?)m.PartialImplementationPart,
            IPropertySymbol p => p.PartialImplementationPart,
            _ => null,
        };
        var declarations = member.DeclaringSyntaxReferences
            .Concat(partialImplementation?.DeclaringSyntaxReferences ?? [])
            .ToList();
        if (declarations.Count == 0)
            return;

        var id = MemberId(projectId, member, fileLocalSuffix);
        if (!RegisterId(c, id, member))
            return;

        var userDeclarations = new List<SyntaxReference>();
        (GeneratedCodeReason Reason, string Path)? firstGenerated = null;
        foreach (var declaration in declarations)
        {
            var reason = c.Detector.Classify(member, declaration, c.CancellationToken);
            if (reason is null)
                userDeclarations.Add(declaration);
            else
                firstGenerated ??= (reason.Value, declaration.SyntaxTree.FilePath);
        }

        if (userDeclarations.Count == 0)
        {
            var (reason, path) = firstGenerated!.Value;
            state.ExcludedMembers.TryAdd(id, new ExcludedMember(id, projectId, reason, DescribeGeneratedPath(state.SolutionDirectory, path)));
            return;
        }

        var method = member as IMethodSymbol;
        var property = member as IPropertySymbol;

        var template = new MemberNode(
            Id: id,
            ProjectId: projectId,
            ContainingTypeId: typeId,
            ContainingMemberId: null,
            DocumentationId: member.GetDocumentationCommentId(),
            Kind: kind,
            Name: member.Name,
            DisplaySignature: DisplaySignature(member),
            ReturnType: method is { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor or MethodKind.Destructor }
                ? null
                : (method?.ReturnType ?? property!.Type).ToDisplayString(TypeIds.TypeWithNullabilityDisplay),
            Parameters: (method?.Parameters ?? property!.Parameters).Select(p => ToParameter(p, method?.IsExtensionMethod ?? false)).ToList(),
            TypeParameters: method?.TypeParameters.Select(t => t.Name).ToList() ?? [],
            Accessibility: MapAccessibility(member.DeclaredAccessibility),
            IsStatic: member.IsStatic,
            IsAsync: method?.IsAsync ?? false,
            IsAbstract: member.IsAbstract,
            IsVirtual: member.IsVirtual,
            IsOverride: member.IsOverride,
            IsSealed: member.IsSealed,
            IsExtensionMethod: method?.IsExtensionMethod ?? false,
            IsPartial: partialImplementation is not null
                       || (method?.PartialDefinitionPart ?? (ISymbol?)property?.PartialDefinitionPart) is not null,
            IsImplicitlyDeclared: declarations.Any(d => d.GetSyntax(c.CancellationToken) is CompilationUnitSyntax),
            Getter: property?.GetMethod is { } getter ? new AccessorInfo(MapAccessibility(getter.DeclaredAccessibility), false) : null,
            Setter: property?.SetMethod is { } setter ? new AccessorInfo(MapAccessibility(setter.DeclaredAccessibility), setter.IsInitOnly) : null,
            ImplementedInterfaceMembers: (implementations.GetValueOrDefault(member) ?? [])
                .Select(i => Reference(c, i))
                .DistinctBy(r => r.DocumentationId)
                .OrderBy(r => r.DocumentationId, StringComparer.Ordinal)
                .ToList(),
            OverriddenMember: (method?.OverriddenMethod ?? (ISymbol?)property?.OverriddenProperty) is { } overridden
                ? Reference(c, overridden)
                : null,
            Locations: [],
            TargetFrameworks: []);

        var locations = userDeclarations.Select(d => Location(state.SolutionDirectory, d, c.CancellationToken)).ToList();
        AddMemberObservation(state, template, locations, c.TargetFramework, c.TfmOrder);

        var localIds = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);
        var usedLocalIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var declaration in userDeclarations)
            AnalyzeLocalFunctions(c, declaration, id, typeId, localIds, usedLocalIds);

        AnalyzeMemberRelationships(c, member, id, typeId, userDeclarations, localIds);
    }

    /// <summary>
    /// Maps each member of <paramref name="type"/> to the interface members it implements (implicitly or explicitly).
    /// Only implementations declared in this type are recorded; an inherited member that satisfies an interface of a
    /// derived type is not attributed to the base member.
    /// </summary>
    private static Dictionary<ISymbol, List<ISymbol>> InterfaceImplementations(INamedTypeSymbol type)
    {
        var map = new Dictionary<ISymbol, List<ISymbol>>(SymbolEqualityComparer.Default);
        if (type.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface)
            return map;

        foreach (var iface in type.AllInterfaces)
        {
            foreach (var interfaceMember in iface.GetMembers())
            {
                if (interfaceMember is not (IMethodSymbol { MethodKind: MethodKind.Ordinary } or IPropertySymbol))
                    continue; // accessors are covered by their property; events are out of scope

                var implementation = type.FindImplementationForInterfaceMember(interfaceMember);
                if (implementation is null || !SymbolEqualityComparer.Default.Equals(implementation.ContainingType, type))
                    continue;

                if (!map.TryGetValue(implementation, out var list))
                    map[implementation] = list = [];
                list.Add(interfaceMember);
            }
        }

        return map;
    }

    /// <summary>Reference to another member's original definition: inventory ID if in the solution, else external.</summary>
    private static MemberReference Reference(TargetContext c, ISymbol target)
    {
        var definition = target.OriginalDefinition;
        var documentationId = definition.GetDocumentationCommentId() ?? definition.ToDisplayString();
        var assemblyName = definition.ContainingAssembly?.Identity.Name ?? "";

        string? memberId = null;
        if (c.State.AssemblyToProject.TryGetValue(assemblyName, out var targetProjectId))
        {
            var suffix = definition.ContainingType is { } t ? TypeIds.FileLocalSuffix(t, c.State.SolutionDirectory) : null;
            memberId = $"{targetProjectId}|{documentationId}" + (suffix is null ? "" : "@" + suffix);
        }

        return new MemberReference(memberId, documentationId, assemblyName);
    }

    /// <summary>Roslyn displays the entry point as "&lt;top-level-statements-entry-point&gt;"; use a real signature instead.</summary>
    private static string DisplaySignature(ISymbol member)
        => member is IMethodSymbol { Name: "<Main>$" } entryPoint
            ? $"<Main>$({string.Join(", ", entryPoint.Parameters.Select(p => p.Type.ToDisplayString(TypeIds.MemberDisplay)))})"
            : member.ToDisplayString(TypeIds.MemberDisplay);

    private static string MemberId(string projectId, ISymbol member, string? fileLocalSuffix)
        => $"{projectId}|{member.GetDocumentationCommentId()}" + (fileLocalSuffix is null ? "" : "@" + fileLocalSuffix);

    /// <summary>Returns false (and reports CODE009) when a different symbol already produced this ID in this compilation.</summary>
    private static bool RegisterId(TargetContext c, string id, ISymbol symbol)
    {
        if (c.SeenMemberIds.TryGetValue(id, out var existing))
        {
            if (SymbolEqualityComparer.Default.Equals(existing, symbol))
                return true;

            c.State.AddDiagnosticOnce(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.DuplicateId,
                DiagnosticSource.CodeAnalysis,
                $"Member ID '{id}' is produced by both '{existing.ToDisplayString()}' and '{symbol.ToDisplayString()}' " +
                $"({c.TargetFramework}); the second is not recorded.",
                c.Project.ProjectId));
            return false;
        }

        c.SeenMemberIds[id] = symbol;
        return true;
    }

    /// <remarks>
    /// <c>IParameterSymbol.IsThis</c> means the hidden instance parameter, not the <c>this</c> modifier of an extension
    /// method, so the extension receiver is recognized as "first parameter of an extension method".
    /// </remarks>
    private static ParameterInfo ToParameter(IParameterSymbol p, bool isExtensionMethod) => new(
        p.Name,
        p.Type.ToDisplayString(TypeIds.TypeWithNullabilityDisplay),
        p.RefKind switch
        {
            RefKind.Ref => "ref",
            RefKind.Out => "out",
            RefKind.In => "in",
            RefKind.RefReadOnlyParameter => "ref readonly",
            _ => "",
        },
        p.IsParams,
        p.IsOptional,
        IsThis: isExtensionMethod && p.Ordinal == 0);

    /// <summary>
    /// Declaration span. A record primary constructor is declared by the record's parameter list, so that list's span
    /// is used rather than the whole record.
    /// </summary>
    private static SourceLocation Location(string solutionDirectory, SyntaxReference declaration, CancellationToken cancellationToken)
    {
        var syntax = declaration.GetSyntax(cancellationToken);
        var node = syntax is TypeDeclarationSyntax { ParameterList: { } parameterList } ? parameterList : syntax;
        var span = node.GetLocation().GetLineSpan();
        return new SourceLocation(
            RelativePath(solutionDirectory, declaration.SyntaxTree.FilePath),
            span.StartLinePosition.Line + 1,
            span.EndLinePosition.Line + 1);
    }

    /// <summary>
    /// Finds local functions in a member body via the semantic model. Only bodies are searched: method-like
    /// declarations, property/indexer accessors, and (for the entry point) the top-level statements themselves, never
    /// type declarations that share the file.
    /// </summary>
    private static void AnalyzeLocalFunctions(
        TargetContext c,
        SyntaxReference declaration,
        string memberId,
        string typeId,
        Dictionary<ISymbol, string> localIds,
        HashSet<string> usedLocalIds)
    {
        var syntax = declaration.GetSyntax(c.CancellationToken);
        IEnumerable<SyntaxNode> scope = syntax switch
        {
            BaseMethodDeclarationSyntax or BasePropertyDeclarationSyntax => syntax.DescendantNodes(),
            CompilationUnitSyntax unit => unit.Members.OfType<GlobalStatementSyntax>().SelectMany(g => g.DescendantNodes()),
            _ => [], // record primary constructor / positional property: no body
        };

        var model = c.Model(declaration.SyntaxTree);
        foreach (var localFunction in scope.OfType<LocalFunctionStatementSyntax>()) // pre-order: outer before inner
        {
            if (model.GetDeclaredSymbol(localFunction, c.CancellationToken) is not IMethodSymbol symbol)
                continue;

            // Skip lambdas between the local function and its real container.
            var container = symbol.ContainingSymbol;
            while (container is IMethodSymbol { MethodKind: MethodKind.AnonymousFunction })
                container = container.ContainingSymbol;
            var containingId = container is IMethodSymbol { MethodKind: MethodKind.LocalFunction } && localIds.TryGetValue(container, out var outer)
                ? outer
                : memberId;

            var parameterKey = string.Join(",", symbol.Parameters.Select(p =>
                (p.RefKind == RefKind.None ? "" : p.RefKind.ToString().ToLowerInvariant() + " ") + p.Type.ToDisplayString(TypeIds.ReferenceDisplay)));
            var baseId = $"{containingId}::{symbol.Name}({parameterKey})";
            var id = baseId;
            for (var n = 2; !usedLocalIds.Add(id); n++)
                id = $"{baseId}#{n}";
            localIds[symbol] = id;

            var span = localFunction.GetLocation().GetLineSpan();
            var template = new MemberNode(
                Id: id,
                ProjectId: c.Project.ProjectId,
                ContainingTypeId: typeId,
                ContainingMemberId: containingId,
                DocumentationId: null,
                Kind: MemberKind.LocalFunction,
                Name: symbol.Name,
                DisplaySignature: symbol.ToDisplayString(TypeIds.MemberDisplay),
                ReturnType: symbol.ReturnType.ToDisplayString(TypeIds.TypeWithNullabilityDisplay),
                Parameters: symbol.Parameters.Select(p => ToParameter(p, false)).ToList(),
                TypeParameters: symbol.TypeParameters.Select(t => t.Name).ToList(),
                Accessibility: DeclaredAccessibility.NotApplicable,
                IsStatic: symbol.IsStatic,
                IsAsync: symbol.IsAsync,
                IsAbstract: false,
                IsVirtual: false,
                IsOverride: false,
                IsSealed: false,
                IsExtensionMethod: false,
                IsPartial: false,
                IsImplicitlyDeclared: false,
                Getter: null,
                Setter: null,
                ImplementedInterfaceMembers: [],
                OverriddenMember: null,
                Locations: [],
                TargetFrameworks: []);

            var location = new SourceLocation(
                RelativePath(c.State.SolutionDirectory, declaration.SyntaxTree.FilePath),
                span.StartLinePosition.Line + 1,
                span.EndLinePosition.Line + 1);
            AddMemberObservation(c.State, template, [location], c.TargetFramework, c.TfmOrder);
        }
    }

    private static void AddMemberObservation(
        BuildState state, MemberNode template, IReadOnlyList<SourceLocation> locations, string tfm, List<string> tfmOrder)
    {
        if (!state.Members.TryGetValue(template.Id, out var acc))
        {
            state.Members[template.Id] = acc = new MemberAccumulator(template, tfmOrder);
        }
        else if (acc.ShapeKey != MemberAccumulator.Key(template))
        {
            state.AddDiagnosticOnce(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.TypeShapeDiffersAcrossTargets,
                DiagnosticSource.CodeAnalysis,
                $"Member '{template.Id}' is declared differently in {tfm} than in {string.Join(";", acc.Tfms)}; the first target's shape is kept.",
                template.ProjectId));
        }

        acc.Tfms.Add(tfm);
        acc.Locations.UnionWith(locations);
    }

    private sealed class MemberAccumulator(MemberNode template, List<string> tfmOrder)
    {
        /// <summary>Everything except locations and TFMs, serialized, so per-TFM shapes can be compared structurally.</summary>
        public static string Key(MemberNode node) => JsonSerializer.Serialize(node with { Locations = [], TargetFrameworks = [] });

        public string ShapeKey { get; } = Key(template);
        public HashSet<SourceLocation> Locations { get; } = [];
        public HashSet<string> Tfms { get; } = new(StringComparer.OrdinalIgnoreCase);

        public MemberNode ToNode() => template with
        {
            Locations = Locations.OrderBy(l => l.Path, StringComparer.Ordinal).ThenBy(l => l.StartLine).ToList(),
            TargetFrameworks = tfmOrder.Where(Tfms.Contains).ToList(),
        };
    }
}
