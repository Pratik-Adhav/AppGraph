using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Relationships;
using AppGraph.Discovery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using DiagnosticSeverity = AppGraph.Core.Diagnostics.DiagnosticSeverity;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;
using RoslynTypeKind = Microsoft.CodeAnalysis.TypeKind;
using TypeKind = AppGraph.Core.Code.TypeKind;

namespace AppGraph.CodeAnalysis;

/// <summary>
/// Layer 2a: builds the type inventory from Roslyn compilations (semantic model), one compilation per TFM, merged
/// per project by type ID.
/// </summary>
/// <remarks>
/// <para>
/// Types are enumerated from <c>compilation.Assembly.GlobalNamespace</c>: that is exactly the set of types declared
/// in this project's source (never referenced assemblies), with partial declarations already merged into a single
/// symbol by the compiler.
/// </para>
/// <para>
/// In-solution vs external: a base type or interface whose containing assembly name is the assembly of a solution
/// project becomes a <see cref="TypeEdge"/> to that project's type ID; anything else becomes an
/// <see cref="ExternalTypeReference"/> carrying the assembly name the compiler resolved it from.
/// </para>
/// </remarks>
public static partial class CodeInventoryBuilder
{
    /// <summary>Types and members only (Layer 2a/2b). See <see cref="AnalyzeAsync(LoadedSolution, CancellationToken)"/> for relationships too.</summary>
    public static async Task<CodeInventory> BuildAsync(LoadedSolution solution, CancellationToken cancellationToken = default)
        => (await AnalyzeAsync(solution, cancellationToken)).Code;

    /// <summary>Layer 2 in one pass over the compilations: code inventory (2a/2b) and relationships (2c).</summary>
    public static Task<CodeAnalysisResult> AnalyzeAsync(LoadedSolution solution, CancellationToken cancellationToken = default)
    {
        var loadedIds = solution.Projects.Select(p => p.ProjectId).ToHashSet(StringComparer.Ordinal);
        var notAnalyzed = solution.Inventory.Projects
            .Where(p => !loadedIds.Contains(p.Id))
            .Select(p => p.Id)
            .ToList();

        // DEPENDS_ON comes straight from Layer 1's direct project references.
        var dependencies = solution.Inventory.Projects
            .SelectMany(p => p.ProjectReferences.Select(r => new ProjectDependency(p.Id, r.ProjectId, r.TargetFrameworks)))
            .ToList();

        return AnalyzeAsync(solution.SolutionDirectory, solution.Projects, notAnalyzed, dependencies, cancellationToken);
    }

    internal static async Task<CodeInventory> BuildAsync(
        string solutionDirectory,
        IReadOnlyList<LoadedProject> projects,
        IReadOnlyList<string> notAnalyzedProjectIds,
        CancellationToken cancellationToken)
        => (await AnalyzeAsync(solutionDirectory, projects, notAnalyzedProjectIds, [], cancellationToken)).Code;

    internal static async Task<CodeAnalysisResult> AnalyzeAsync(
        string solutionDirectory,
        IReadOnlyList<LoadedProject> projects,
        IReadOnlyList<string> notAnalyzedProjectIds,
        IReadOnlyList<ProjectDependency> projectDependencies,
        CancellationToken cancellationToken)
    {
        var state = new BuildState(solutionDirectory);

        foreach (var id in notAnalyzedProjectIds)
        {
            state.Diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Info, DiagnosticCodes.ProjectNotAnalyzed,
                DiagnosticSource.CodeAnalysis,
                "Not analyzed: the project was not loaded into MSBuildWorkspace (see discovery diagnostics).", id));
        }

        state.AssemblyToProject = MapAssemblies(projects, state.Diagnostics);

        foreach (var project in projects.OrderBy(p => p.ProjectId, StringComparer.Ordinal))
        {
            var tfmOrder = project.Targets.Select(t => t.TargetFramework).ToList();
            foreach (var target in project.Targets)
            {
                await AnalyzeTargetAsync(state, project, target, tfmOrder, cancellationToken);
            }
        }

        var code = state.ToInventory(projects.Select(p => p.ProjectId).OrderBy(id => id, StringComparer.Ordinal).ToList());
        return new CodeAnalysisResult(code, state.Relationships.ToInventory(code, projectDependencies));
    }

    /// <summary>Assembly name → project ID. Ambiguous names are reported and left unmapped (treated as external).</summary>
    private static Dictionary<string, string> MapAssemblies(IReadOnlyList<LoadedProject> projects, List<AnalysisDiagnostic> diagnostics)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);

        foreach (var project in projects)
        {
            foreach (var target in project.Targets)
            {
                var assembly = target.Project.AssemblyName;
                if (map.TryGetValue(assembly, out var existing) && existing != project.ProjectId)
                    ambiguous.Add(assembly);
                else
                    map[assembly] = project.ProjectId;
            }
        }

        foreach (var assembly in ambiguous.Order(StringComparer.Ordinal))
        {
            map.Remove(assembly);
            diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.AmbiguousAssemblyName,
                DiagnosticSource.CodeAnalysis,
                $"Assembly name '{assembly}' is produced by more than one project; references to its types are recorded as external."));
        }

        return map;
    }

    private static async Task AnalyzeTargetAsync(
        BuildState state, LoadedProject project, LoadedTarget target, List<string> tfmOrder, CancellationToken cancellationToken)
    {
        var compilation = await target.Project.GetCompilationAsync(cancellationToken);
        if (compilation is null)
        {
            state.Diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.CompilationUnavailable,
                DiagnosticSource.CodeAnalysis, $"Roslyn produced no compilation ({target.TargetFramework}).", project.ProjectId));
            return;
        }

        // Declaration-level compiler errors (unresolved types/usings, bad base lists, ...) make the semantic model
        // unreliable for exactly what this layer reads, so they are surfaced. Method-body errors are a later layer's concern.
        foreach (var d in compilation.GetDeclarationDiagnostics(cancellationToken))
        {
            if (d.Severity != Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
                continue;
            state.AddCompilerError(project.ProjectId, target.TargetFramework, FormatCompilerDiagnostic(d, state.SolutionDirectory));
        }

        var detector = new GeneratedCodeDetector(target.Project, project.NonSourceRoots);
        var context = new TargetContext(state, project, target.TargetFramework, tfmOrder, detector, compilation, cancellationToken);
        VisitNamespace(context, compilation.Assembly.GlobalNamespace);
    }

    private static void VisitNamespace(TargetContext context, INamespaceSymbol ns)
    {
        foreach (var type in ns.GetTypeMembers())
            VisitType(context, type);
        foreach (var child in ns.GetNamespaceMembers())
            VisitNamespace(context, child);
    }

    private static void VisitType(TargetContext context, INamedTypeSymbol type)
    {
        AnalyzeType(context, type);
        foreach (var nested in type.GetTypeMembers())
            VisitType(context, nested);
    }

    private static void AnalyzeType(TargetContext c, INamedTypeSymbol type)
    {
        var state = c.State;
        var projectId = c.Project.ProjectId;

        var declarations = type.DeclaringSyntaxReferences;
        if (declarations.Length == 0)
            return; // not declared in source (cannot happen for source-assembly members; defensive)

        var fileLocalSuffix = TypeIds.FileLocalSuffix(type, state.SolutionDirectory);
        var metadataName = TypeIds.MetadataName(type, state.SolutionDirectory);
        var id = TypeIds.TypeId(projectId, metadataName);

        var kind = MapKind(type);
        if (kind is null)
        {
            state.AddDiagnosticOnce(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.UnsupportedTypeKind,
                DiagnosticSource.CodeAnalysis, $"Type '{id}' has unsupported kind '{type.TypeKind}' and is not inventoried.", projectId));
            return;
        }

        // Classify each declaration; keep only user-authored ones.
        var userDeclarations = new List<SyntaxReference>();
        (GeneratedCodeReason Reason, string Path)? firstGenerated = null;
        foreach (var declaration in declarations)
        {
            var reason = c.Detector.Classify(type, declaration, c.CancellationToken);
            if (reason is null)
                userDeclarations.Add(declaration);
            else
                firstGenerated ??= (reason.Value, declaration.SyntaxTree.FilePath);
        }

        if (userDeclarations.Count == 0)
        {
            var (reason, path) = firstGenerated!.Value;
            state.Excluded.TryAdd(id, new ExcludedType(id, projectId, reason, DescribeGeneratedPath(state.SolutionDirectory, path)));
            return;
        }

        var nsName = TypeIds.NamespaceName(type.ContainingNamespace);
        var containingId = type.ContainingType is { } containing
            ? TypeIds.TypeId(projectId, TypeIds.MetadataName(containing, state.SolutionDirectory))
            : null;

        var shape = new TypeShape(
            Name: type.Name,
            DisplayName: type.ToDisplayString(TypeIds.DeclarationDisplay),
            Kind: kind.Value,
            Accessibility: MapAccessibility(type.DeclaredAccessibility),
            Namespace: nsName,
            ContainingTypeId: containingId,
            TypeParameters: string.Join(",", type.TypeParameters.Select(p => p.Name)),
            IsPartial: declarations.Any(d => d.GetSyntax(c.CancellationToken) is MemberDeclarationSyntax m
                                             && m.Modifiers.Any(SyntaxKind.PartialKeyword)),
            IsAbstract: type.IsAbstract && kind is TypeKind.Class or TypeKind.Record,
            IsSealed: type.IsSealed && kind is TypeKind.Class or TypeKind.Record,
            IsStatic: type.IsStatic && kind is TypeKind.Class,
            // Roslyn reports IsImplicitlyDeclared=false for the top-level-statements Program type; its declaration
            // is the compilation unit itself, which is how it is recognized.
            IsImplicitlyDeclared: type.IsImplicitlyDeclared
                                  || declarations.Any(d => d.GetSyntax(c.CancellationToken) is CompilationUnitSyntax));

        var locations = userDeclarations
            .Select(d =>
            {
                var span = d.GetSyntax(c.CancellationToken).GetLocation().GetLineSpan();
                return new SourceLocation(
                    RelativePath(state.SolutionDirectory, d.SyntaxTree.FilePath),
                    span.StartLinePosition.Line + 1,
                    span.EndLinePosition.Line + 1);
            });

        state.AddTypeObservation(id, projectId, metadataName, shape, locations, c.TargetFramework, c.TfmOrder);
        AnalyzeMembers(c, type, id, fileLocalSuffix);
        AnalyzeTypeRelationships(c, type, id);

        // Relations.
        if (kind is TypeKind.Class or TypeKind.Record && type.BaseType is { } baseType && !IsImplicitBase(baseType))
            AddRelation(c, id, baseType, TypeRelationKind.BaseType);

        foreach (var iface in type.Interfaces)
            AddRelation(c, id, iface, TypeRelationKind.Interface);
    }

    /// <summary>Object/ValueType/Enum/MulticastDelegate are implied by the type's kind; reporting them is noise.</summary>
    private static bool IsImplicitBase(INamedTypeSymbol baseType)
        => baseType.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType
            or SpecialType.System_Enum or SpecialType.System_MulticastDelegate;

    private static void AddRelation(TargetContext c, string fromId, INamedTypeSymbol target, TypeRelationKind kind)
    {
        var state = c.State;
        var display = target.ToDisplayString(TypeIds.ReferenceDisplay);

        if (target.TypeKind == RoslynTypeKind.Error)
        {
            state.AddDiagnosticOnce(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.UnresolvedTypeReference,
                DiagnosticSource.CodeAnalysis,
                $"{kind} '{display}' of '{fromId}' could not be resolved ({c.TargetFramework}); relation not recorded.",
                c.Project.ProjectId));
            return;
        }

        var definition = target.OriginalDefinition;
        var assemblyName = definition.ContainingAssembly?.Identity.Name ?? "";
        var metadataName = TypeIds.MetadataName(definition, state.SolutionDirectory);

        if (state.AssemblyToProject.TryGetValue(assemblyName, out var targetProjectId))
        {
            var key = new EdgeKey(fromId, TypeIds.TypeId(targetProjectId, metadataName), kind, display);
            state.AddTfm(state.Edges, key, c.TargetFramework);
        }
        else
        {
            var key = new ExternalKey(fromId, kind, metadataName, assemblyName, display);
            state.AddTfm(state.External, key, c.TargetFramework);
        }

        state.TfmOrderByType[fromId] = c.TfmOrder;
    }

    private static TypeKind? MapKind(INamedTypeSymbol type) => type.TypeKind switch
    {
        RoslynTypeKind.Class => type.IsRecord ? TypeKind.Record : TypeKind.Class,
        RoslynTypeKind.Struct => type.IsRecord ? TypeKind.RecordStruct : TypeKind.Struct,
        RoslynTypeKind.Interface => TypeKind.Interface,
        RoslynTypeKind.Enum => TypeKind.Enum,
        RoslynTypeKind.Delegate => TypeKind.Delegate,
        _ => null, // e.g. C# 14 extension blocks; reported, not guessed
    };

    private static DeclaredAccessibility MapAccessibility(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Public => DeclaredAccessibility.Public,
        Accessibility.Internal => DeclaredAccessibility.Internal,
        Accessibility.Protected => DeclaredAccessibility.Protected,
        Accessibility.ProtectedOrInternal => DeclaredAccessibility.ProtectedInternal,
        Accessibility.ProtectedAndInternal => DeclaredAccessibility.PrivateProtected,
        Accessibility.Private => DeclaredAccessibility.Private,
        _ => throw new InvalidOperationException($"Unexpected declared accessibility '{accessibility}' on a source type."),
    };

    private static string FormatCompilerDiagnostic(Diagnostic d, string solutionDirectory)
    {
        var where = "";
        if (d.Location.IsInSource)
        {
            var span = d.Location.GetLineSpan();
            where = $" at {RelativePath(solutionDirectory, span.Path)}({span.StartLinePosition.Line + 1},{span.StartLinePosition.Character + 1})";
        }
        return $"{d.Id}: {d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}{where}";
    }

    internal static string RelativePath(string solutionDirectory, string path)
        => string.IsNullOrEmpty(path) ? "" : PathUtil.ToId(solutionDirectory, Path.GetFullPath(path));

    /// <summary>
    /// Machine-independent description of a generated file: relative path inside the solution directory, otherwise
    /// only the file name (NuGet cache and source-generator paths differ per machine).
    /// </summary>
    private static string DescribeGeneratedPath(string solutionDirectory, string path)
    {
        if (string.IsNullOrEmpty(path))
            return "(no file)";
        if (Path.IsPathRooted(path) && PathUtil.IsUnder(Path.GetFullPath(path), solutionDirectory))
            return RelativePath(solutionDirectory, path);
        return Path.GetFileName(path.Replace('\\', '/')) + " (outside the solution directory)";
    }

    // ---------------------------------------------------------------- state

    private sealed record TypeShape(
        string Name,
        string DisplayName,
        TypeKind Kind,
        DeclaredAccessibility Accessibility,
        string Namespace,
        string? ContainingTypeId,
        string TypeParameters,
        bool IsPartial,
        bool IsAbstract,
        bool IsSealed,
        bool IsStatic,
        bool IsImplicitlyDeclared);

    private sealed record EdgeKey(string From, string To, TypeRelationKind Kind, string Display);

    private sealed record ExternalKey(string From, TypeRelationKind Kind, string MetadataName, string Assembly, string Display);

    private sealed class TypeAccumulator(string projectId, string metadataName, TypeShape shape)
    {
        public string ProjectId { get; } = projectId;
        public string MetadataName { get; } = metadataName;
        public TypeShape Shape { get; } = shape;
        public HashSet<SourceLocation> Locations { get; } = [];
        public HashSet<string> Tfms { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> TfmOrder { get; set; } = [];
    }

    private sealed record TargetContext(
        BuildState State,
        LoadedProject Project,
        string TargetFramework,
        List<string> TfmOrder,
        GeneratedCodeDetector Detector,
        Compilation Compilation,
        CancellationToken CancellationToken)
    {
        private readonly Dictionary<SyntaxTree, SemanticModel> _models = [];

        /// <summary>Member IDs produced in this compilation, to detect two symbols mapping to one ID.</summary>
        public Dictionary<string, ISymbol> SeenMemberIds { get; } = new(StringComparer.Ordinal);

        public SemanticModel Model(SyntaxTree tree)
        {
            if (!_models.TryGetValue(tree, out var model))
                _models[tree] = model = Compilation.GetSemanticModel(tree);
            return model;
        }
    }

    private sealed class BuildState(string solutionDirectory)
    {
        public string SolutionDirectory { get; } = solutionDirectory;
        public Dictionary<string, string> AssemblyToProject { get; set; } = [];
        public Dictionary<string, TypeAccumulator> Types { get; } = new(StringComparer.Ordinal);
        public Dictionary<EdgeKey, HashSet<string>> Edges { get; } = [];
        public Dictionary<ExternalKey, HashSet<string>> External { get; } = [];
        public Dictionary<string, ExcludedType> Excluded { get; } = new(StringComparer.Ordinal);
        public RelationshipState Relationships { get; } = new();
        public Dictionary<string, MemberAccumulator> Members { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ExcludedMember> ExcludedMembers { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, List<string>> TfmOrderByType { get; } = new(StringComparer.Ordinal);
        public List<AnalysisDiagnostic> Diagnostics { get; } = [];
        private readonly HashSet<AnalysisDiagnostic> _onceKeys = [];
        private readonly Dictionary<(string ProjectId, string Message), List<string>> _compilerErrors = [];

        public void AddTypeObservation(
            string id, string projectId, string metadataName, TypeShape shape,
            IEnumerable<SourceLocation> locations, string tfm, List<string> tfmOrder)
        {
            if (!Types.TryGetValue(id, out var acc))
            {
                Types[id] = acc = new TypeAccumulator(projectId, metadataName, shape) { TfmOrder = tfmOrder };
            }
            else if (acc.Shape != shape)
            {
                AddDiagnosticOnce(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.TypeShapeDiffersAcrossTargets,
                    DiagnosticSource.CodeAnalysis,
                    $"Type '{id}' is declared differently in {tfm} than in {string.Join(";", acc.Tfms)}; " +
                    $"the first target's shape is kept. First: {acc.Shape}; {tfm}: {shape}",
                    projectId));
            }

            acc.Tfms.Add(tfm);
            acc.Locations.UnionWith(locations);
        }

        public void AddTfm<TKey>(Dictionary<TKey, HashSet<string>> map, TKey key, string tfm) where TKey : notnull
        {
            if (!map.TryGetValue(key, out var set))
                map[key] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            set.Add(tfm);
        }

        public void AddDiagnosticOnce(AnalysisDiagnostic diagnostic)
        {
            if (_onceKeys.Add(diagnostic))
                Diagnostics.Add(diagnostic);
        }

        public void AddCompilerError(string projectId, string tfm, string message)
        {
            if (!_compilerErrors.TryGetValue((projectId, message), out var tfms))
                _compilerErrors[(projectId, message)] = tfms = [];
            tfms.Add(tfm);
        }

        public CodeInventory ToInventory(IReadOnlyList<string> analyzedProjectIds)
        {
            List<string> Ordered(IEnumerable<string> tfms, string typeId)
            {
                var order = Types.TryGetValue(typeId, out var acc) ? acc.TfmOrder : TfmOrderByType.GetValueOrDefault(typeId) ?? [];
                var set = tfms.ToHashSet(StringComparer.OrdinalIgnoreCase);
                return order.Where(set.Contains).ToList();
            }

            var types = Types
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv =>
                {
                    var (id, acc) = (kv.Key, kv.Value);
                    var s = acc.Shape;
                    return new TypeNode(
                        id,
                        acc.ProjectId,
                        acc.MetadataName,
                        s.Name,
                        s.DisplayName,
                        s.Kind,
                        s.Accessibility,
                        s.Namespace,
                        TypeIds.NamespaceId(acc.ProjectId, s.Namespace),
                        s.ContainingTypeId,
                        s.TypeParameters.Length == 0 ? [] : s.TypeParameters.Split(','),
                        s.IsPartial,
                        s.IsAbstract,
                        s.IsSealed,
                        s.IsStatic,
                        s.IsImplicitlyDeclared,
                        acc.Locations
                            .OrderBy(l => l.Path, StringComparer.Ordinal)
                            .ThenBy(l => l.StartLine)
                            .ToList(),
                        Ordered(acc.Tfms, id));
                })
                .ToList();

            var namespaces = types
                .Where(t => t.ContainingTypeId is null)
                .GroupBy(t => (t.ProjectId, t.Namespace))
                .Select(g => new NamespaceNode(
                    TypeIds.NamespaceId(g.Key.ProjectId, g.Key.Namespace),
                    g.Key.ProjectId,
                    g.Key.Namespace.Length == 0 ? TypeIds.GlobalNamespaceName : g.Key.Namespace,
                    g.Count()))
                .OrderBy(n => n.Id, StringComparer.Ordinal)
                .ToList();

            var edges = Edges
                .Select(kv => new TypeEdge(kv.Key.From, kv.Key.To, kv.Key.Kind, kv.Key.Display, Ordered(kv.Value, kv.Key.From)))
                .OrderBy(e => e.FromTypeId, StringComparer.Ordinal)
                .ThenBy(e => e.Kind)
                .ThenBy(e => e.ToTypeId, StringComparer.Ordinal)
                .ThenBy(e => e.TargetDisplay, StringComparer.Ordinal)
                .ToList();

            var external = External
                .Select(kv => new ExternalTypeReference(
                    kv.Key.From, kv.Key.Kind, kv.Key.MetadataName, kv.Key.Assembly, kv.Key.Display, Ordered(kv.Value, kv.Key.From)))
                .OrderBy(e => e.FromTypeId, StringComparer.Ordinal)
                .ThenBy(e => e.Kind)
                .ThenBy(e => e.MetadataName, StringComparer.Ordinal)
                .ThenBy(e => e.TargetDisplay, StringComparer.Ordinal)
                .ToList();

            var typeIds = types.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
            var diagnostics = new List<AnalysisDiagnostic>(Diagnostics);
            foreach (var edge in edges.Where(e => !typeIds.Contains(e.ToTypeId)))
            {
                var why = Excluded.ContainsKey(edge.ToTypeId) ? "it is generated code (excluded)" : "it was not found";
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.EdgeTargetNotInInventory,
                    DiagnosticSource.CodeAnalysis,
                    $"{edge.Kind} edge {edge.FromTypeId} -> {edge.ToTypeId} points to a type that is not in the inventory: {why}.",
                    Types[edge.FromTypeId].ProjectId));
            }

            foreach (var ((projectId, message), tfms) in _compilerErrors)
            {
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.CompilerError,
                    DiagnosticSource.Compiler, $"{message} [{string.Join(";", tfms)}]", projectId));
            }

            return new CodeInventory(
                analyzedProjectIds,
                namespaces,
                types,
                edges,
                external,
                Members.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Value.ToNode()).ToList(),
                Excluded.Values.OrderBy(e => e.Id, StringComparer.Ordinal).ToList(),
                ExcludedMembers.Values.OrderBy(e => e.Id, StringComparer.Ordinal).ToList(),
                diagnostics
                    .OrderBy(d => d.ProjectId ?? "", StringComparer.Ordinal)
                    .ThenBy(d => d.Code, StringComparer.Ordinal)
                    .ThenBy(d => d.Message, StringComparer.Ordinal)
                    .ToList());
        }
    }
}
