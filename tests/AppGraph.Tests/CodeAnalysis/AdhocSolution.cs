using System.Collections.Immutable;
using AppGraph.CodeAnalysis;
using AppGraph.Core.Code;
using AppGraph.Discovery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>
/// Builds in-memory Roslyn projects (AdhocWorkspace) for focused Layer 2 tests: no MSBuild, no disk.
/// Paths are virtual, rooted at <see cref="SolutionDirectory"/>.
/// </summary>
internal sealed class AdhocSolution : IDisposable
{
    public static readonly string SolutionDirectory = Path.Combine(Path.GetTempPath(), "appgraph-adhoc-sln");

    private static readonly ImmutableArray<MetadataReference> FrameworkReferences =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p) is var f && (f.StartsWith("System.") || f is "mscorlib.dll" or "netstandard.dll"))
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToImmutableArray();

    /// <summary>Every assembly of the ASP.NET Core shared framework the tests run on (MVC, routing, DI, hosting, ...).</summary>
    public static readonly ImmutableArray<MetadataReference> AspNetCoreReferences =
        Directory.GetFiles(Path.GetDirectoryName(typeof(Microsoft.AspNetCore.Mvc.ControllerBase).Assembly.Location)!, "Microsoft.*.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToImmutableArray();

    /// <summary>Dapper, Microsoft.Data.SqlClient and EF Core (incl. Relational) assemblies.</summary>
    public static readonly ImmutableArray<MetadataReference> DataAccessReferences =
        new[]
        {
            typeof(Dapper.SqlMapper).Assembly,
            typeof(Microsoft.Data.SqlClient.SqlCommand).Assembly,
            typeof(Microsoft.EntityFrameworkCore.DbContext).Assembly,
            typeof(Microsoft.EntityFrameworkCore.RelationalQueryableExtensions).Assembly,
        }
        .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
        .ToImmutableArray();

    private readonly AdhocWorkspace _workspace = new();
    private readonly List<(string ProjectId, List<(string Tfm, ProjectId RoslynId)> Targets, List<string> Roots)> _projects = [];

    /// <summary>Adds a project. <paramref name="name"/> becomes ID "{name}/{name}.csproj".</summary>
    /// <param name="files">Relative path (under the project folder) to source.</param>
    /// <param name="targets">TFMs with their preprocessor symbols; one Roslyn project each.</param>
    public string AddProject(
        string name,
        IReadOnlyDictionary<string, string> files,
        IEnumerable<string>? references = null,
        (string Tfm, string[] Symbols)[]? targets = null,
        string? assemblyName = null,
        IIncrementalGenerator? generator = null,
        IEnumerable<MetadataReference>? extraReferences = null,
        bool allowUnsafe = false)
    {
        var projectId = $"{name}/{name}.csproj";
        var projectDir = Path.Combine(SolutionDirectory, name);
        var objDir = Path.Combine(projectDir, "obj");
        targets ??= [("net9.0", [])];
        var entry = (projectId, new List<(string, ProjectId)>(), new List<string> { objDir });

        foreach (var (tfm, symbols) in targets)
        {
            var id = ProjectId.CreateNewId(debugName: $"{name}({tfm})");
            var referencedIds = (references ?? [])
                .SelectMany(r => _projects.Single(p => p.ProjectId == $"{r}/{r}.csproj").Targets)
                .Where(t => t.Tfm == tfm)
                .Select(t => new Microsoft.CodeAnalysis.ProjectReference(t.RoslynId));

            var info = ProjectInfo.Create(
                    id,
                    VersionStamp.Default,
                    name: targets.Length == 1 ? name : $"{name}({tfm})",
                    assemblyName: assemblyName ?? name,
                    language: LanguageNames.CSharp,
                    filePath: Path.Combine(projectDir, name + ".csproj"),
                    compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: allowUnsafe),
                    parseOptions: new CSharpParseOptions(LanguageVersion.Latest, preprocessorSymbols: symbols),
                    metadataReferences: FrameworkReferences.AddRange(extraReferences ?? []),
                    projectReferences: referencedIds,
                    analyzerReferences: generator is null ? [] : [new GeneratorReference(generator)])
                .WithDocuments(files.Select(f => DocumentInfo.Create(
                    DocumentId.CreateNewId(id),
                    Path.GetFileName(f.Key),
                    loader: TextLoader.From(TextAndVersion.Create(SourceText.From(f.Value), VersionStamp.Default)),
                    filePath: Path.Combine(projectDir, f.Key))));

            _workspace.AddProject(info);
            entry.Item2.Add((tfm, id));
        }

        _projects.Add(entry);
        return projectId;
    }

    public async Task<CodeInventory> AnalyzeAsync() => (await AnalyzeAllAsync()).Code;

    /// <summary>Layer 2d on top of types, members and relationships.</summary>
    public async Task<AppGraph.Core.Api.ApiSurface> AnalyzeApiAsync()
    {
        var analysis = await AnalyzeAllAsync();
        return await ApiSurfaceBuilder.BuildAsync(SolutionDirectory, Loaded(), analysis, CancellationToken.None);
    }

    /// <summary>Layer 3c over these projects against an in-memory catalog.</summary>
    public async Task<AppGraph.Core.Links.CodeDbLinkInventory> LinkAsync(AppGraph.Core.Database.DatabaseInventory database)
    {
        var analysis = await AnalyzeAllAsync();
        return await CodeDbLinker.LinkAsync(SolutionDirectory, Loaded(), analysis, database, CancellationToken.None);
    }

    private List<LoadedProject> Loaded()
    {
        var solution = _workspace.CurrentSolution;
        return _projects
            .Select(p => new LoadedProject(
                p.ProjectId,
                p.Targets.Select(t => new LoadedTarget(t.Tfm, solution.GetProject(t.RoslynId)!)).ToList(),
                p.Roots))
            .ToList();
    }

    /// <summary>Types, members and relationships.</summary>
    public Task<CodeAnalysisResult> AnalyzeAllAsync()
    {
        var solution = _workspace.CurrentSolution;
        var loaded = _projects
            .Select(p => new LoadedProject(
                p.ProjectId,
                p.Targets.Select(t => new LoadedTarget(t.Tfm, solution.GetProject(t.RoslynId)!)).ToList(),
                p.Roots))
            .ToList();
        return CodeInventoryBuilder.AnalyzeAsync(SolutionDirectory, loaded, [], [], CancellationToken.None);
    }

    public void Dispose() => _workspace.Dispose();

    private sealed class GeneratorReference(IIncrementalGenerator generator) : AnalyzerReference
    {
        public override string? FullPath => null;
        public override object Id => "test-generator";
        public override string Display => "TestGenerator";
        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzersForAllLanguages() => [];
        public override ImmutableArray<DiagnosticAnalyzer> GetAnalyzers(string language) => [];
        public override ImmutableArray<ISourceGenerator> GetGeneratorsForAllLanguages() => [generator.AsSourceGenerator()];
        public override ImmutableArray<ISourceGenerator> GetGenerators(string language) => [generator.AsSourceGenerator()];
    }
}

/// <summary>A source generator that emits one fixed type.</summary>
internal sealed class FixedTypeGenerator(string hintName, string source) : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
        => context.RegisterPostInitializationOutput(ctx => ctx.AddSource(hintName, source));
}
