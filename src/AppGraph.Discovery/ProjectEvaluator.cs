using AppGraph.Core.Diagnostics;
using AppGraph.Core.Inventory;
using Microsoft.Build.Definition;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Evaluation.Context;
using Microsoft.Build.Exceptions;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.Discovery;

internal sealed record RawProjectReference(string FullPath, string TargetFramework);

internal sealed class EvaluatedProject
{
    public required CandidateProject Candidate { get; init; }
    public ProjectKind Kind { get; set; } = ProjectKind.Unknown;
    public string KindReason { get; set; } = "Not evaluated.";
    public List<string> TargetFrameworks { get; } = [];
    public List<RawProjectReference> ProjectReferences { get; } = [];
    public List<PackageReference> PackageReferences { get; } = [];

    /// <summary>
    /// Directories whose documents are not user-authored source: the intermediate output folder (obj/, where the
    /// SDK writes GlobalUsings.g.cs, AssemblyInfo.cs, ...), the NuGet package root (packages can inject Compile
    /// items, e.g. Microsoft.NET.Test.Sdk's Program.cs), and the .NET install root.
    /// </summary>
    public List<string> NonSourceRoots { get; } = [];

    public List<AnalysisDiagnostic> Diagnostics { get; } = [];

    /// <summary>The outer (TFM-independent) evaluation threw; nothing else about the project is reliable.</summary>
    public bool EvaluationFailed { get; set; }
}

/// <summary>
/// Evaluates SDK-style projects with in-process MSBuild (evaluation only, no targets run).
/// </summary>
/// <remarks>
/// <para>
/// Package references come from evaluation, not from obj/project.assets.json, because:
/// (1) evaluation reports exactly what the project declares (direct references and the requested version),
///     which is the fact the graph needs; the assets file mixes in the whole transitive closure;
/// (2) evaluation needs no restore. The assets file only exists after a restore, can be stale, and its location
///     can move (BaseIntermediateOutputPath/MSBuildProjectExtensionsPath);
/// (3) evaluation sees conditions, imports (Directory.Build.props), and Central Package Management the same way
///     the real build does.
/// Resolved versions and transitive packages can be layered on from the assets file later if needed.
/// </para>
/// <para>
/// Multi-targeted projects are evaluated once per TFM (TargetFramework set as a global property), because items
/// conditioned on $(TargetFramework) only appear in the inner, per-TFM evaluation.
/// </para>
/// </remarks>
internal sealed class ProjectEvaluator : IDisposable
{
    private readonly EvaluationLogger _logger = new();
    private readonly EvaluationContext _context = EvaluationContext.Create(EvaluationContext.SharingPolicy.Shared);

    public ProjectEvaluator()
    {
        Collection = new ProjectCollection(
            globalProperties: null,
            loggers: [_logger],
            toolsetDefinitionLocations: ToolsetDefinitionLocations.Default);
    }

    public ProjectCollection Collection { get; }

    public IReadOnlyList<AnalysisDiagnostic> UnattributedDiagnostics => _logger.Unattributed;

    public EvaluatedProject Evaluate(CandidateProject candidate)
    {
        var result = new EvaluatedProject { Candidate = candidate };
        using var _ = _logger.BeginProject(candidate.Id, result.Diagnostics);

        Project outer;
        try
        {
            outer = Load(candidate.FullPath, targetFramework: null);
        }
        catch (InvalidProjectFileException ex)
        {
            AddEvaluationFailure(result, ex);
            result.EvaluationFailed = true;
            result.KindReason = "Project evaluation failed; see diagnostics.";
            AddKindUnknownDiagnostic(result);
            return result;
        }

        foreach (var property in new[] { "BaseIntermediateOutputPath", "NuGetPackageRoot", "NetCoreRoot" })
        {
            var directory = ResolveDirectory(outer, outer.GetPropertyValue(property));
            if (directory is not null)
                result.NonSourceRoots.Add(directory);
        }
        result.TargetFrameworks.AddRange(ReadTargetFrameworks(outer));
        CheckRestored(outer, result);

        if (result.TargetFrameworks.Count == 0)
        {
            result.Diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.NoTargetFramework,
                DiagnosticSource.MSBuildEvaluation, "Neither TargetFramework nor TargetFrameworks is set.", candidate.Id));
        }

        foreach (var tfm in result.TargetFrameworks)
        {
            Project inner;
            try
            {
                inner = Load(candidate.FullPath, tfm);
            }
            catch (InvalidProjectFileException ex)
            {
                AddEvaluationFailure(result, ex, tfm);
                continue;
            }

            CollectProjectReferences(inner, tfm, result);
            CollectPackageReferences(inner, tfm, result);
        }

        Classify(outer, result);
        if (result.Kind == ProjectKind.Unknown)
            AddKindUnknownDiagnostic(result);

        return result;
    }

    private Project Load(string path, string? targetFramework)
    {
        var globalProperties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (targetFramework is not null)
            globalProperties["TargetFramework"] = targetFramework;

        return Project.FromFile(path, new ProjectOptions
        {
            ProjectCollection = Collection,
            GlobalProperties = globalProperties,
            EvaluationContext = _context,
        });
    }

    /// <summary>TargetFrameworks (plural) wins over TargetFramework, matching the SDK's own inner/outer build logic.</summary>
    private static IEnumerable<string> ReadTargetFrameworks(Project outer)
    {
        var plural = outer.GetPropertyValue("TargetFrameworks");
        var raw = !string.IsNullOrWhiteSpace(plural) ? plural : outer.GetPropertyValue("TargetFramework");

        return raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static void CheckRestored(Project outer, EvaluatedProject result)
    {
        // ProjectAssetsFile is defined by NuGet's targets, which a multi-targeting outer evaluation may not set
        // before restore; NuGet always writes the file to MSBuildProjectExtensionsPath, so fall back to that.
        var assetsFile = PathUtil.FromMSBuild(outer.GetPropertyValue("ProjectAssetsFile"));
        if (string.IsNullOrEmpty(assetsFile))
        {
            var extensionsPath = PathUtil.FromMSBuild(outer.GetPropertyValue("MSBuildProjectExtensionsPath"));
            if (!string.IsNullOrEmpty(extensionsPath))
                assetsFile = Path.GetFullPath(Path.Combine(outer.DirectoryPath, extensionsPath, "project.assets.json"));
        }

        if (!string.IsNullOrEmpty(assetsFile) && File.Exists(assetsFile))
            return;

        var where = string.IsNullOrEmpty(assetsFile) ? "ProjectAssetsFile is not set" : $"'{assetsFile}' does not exist";
        result.Diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.ProjectNotRestored,
            DiagnosticSource.MSBuildEvaluation,
            $"Project has not been restored ({where}). Package references are still read from the project file, " +
            "but Roslyn's view (references, source documents) may be incomplete. Run 'dotnet restore' first.",
            result.Candidate.Id));
    }

    private static void CollectProjectReferences(Project project, string tfm, EvaluatedProject result)
    {
        foreach (var item in project.GetItems("ProjectReference"))
        {
            var fullPath = Path.GetFullPath(Path.Combine(project.DirectoryPath, PathUtil.FromMSBuild(item.EvaluatedInclude)));
            result.ProjectReferences.Add(new RawProjectReference(fullPath, tfm));
        }
    }

    private static void CollectPackageReferences(Project project, string tfm, EvaluatedProject result)
    {
        var centralManagement = IsTrue(project.GetPropertyValue("ManagePackageVersionsCentrally"));
        Dictionary<string, string>? centralVersions = null;
        if (centralManagement)
        {
            centralVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pv in project.GetItems("PackageVersion"))
                centralVersions[pv.EvaluatedInclude] = pv.GetMetadataValue("Version");
        }

        foreach (var item in project.GetItems("PackageReference"))
        {
            // Implicit references are added by the SDK itself (e.g. NETStandard.Library), not declared by anyone.
            if (IsTrue(item.GetMetadataValue("IsImplicitlyDefined")))
                continue;

            var name = item.EvaluatedInclude;
            string? version;
            if (centralManagement)
            {
                var overrideVersion = item.GetMetadataValue("VersionOverride");
                version = !string.IsNullOrWhiteSpace(overrideVersion)
                    ? overrideVersion
                    : centralVersions!.GetValueOrDefault(name);
            }
            else
            {
                version = item.GetMetadataValue("Version");
            }

            if (string.IsNullOrWhiteSpace(version))
            {
                version = null;
                var how = centralManagement
                    ? "no matching PackageVersion item and no VersionOverride (Central Package Management)"
                    : "no Version metadata";
                result.Diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.PackageVersionMissing,
                    DiagnosticSource.MSBuildEvaluation, $"PackageReference '{name}' ({tfm}) has {how}.", result.Candidate.Id));
            }

            result.PackageReferences.Add(new PackageReference(name, version, [tfm]));
        }
    }

    /// <summary>
    /// Kind rules, in priority order. The reason string records which rule fired.
    /// </summary>
    private static void Classify(Project outer, EvaluatedProject result)
    {
        var outputType = outer.GetPropertyValue("OutputType");

        if (IsTrue(outer.GetPropertyValue("IsTestProject")))
        {
            Set(ProjectKind.Test, "IsTestProject=true");
        }
        else if (result.PackageReferences.Any(p => p.Name.Equals("Microsoft.NET.Test.Sdk", StringComparison.OrdinalIgnoreCase)))
        {
            // Microsoft.NET.Test.Sdk sets IsTestProject from its build props, which are only imported after restore.
            Set(ProjectKind.Test, "References Microsoft.NET.Test.Sdk (IsTestProject not set; project may not be restored)");
        }
        else if (IsTrue(outer.GetPropertyValue("UsingMicrosoftNETSdkBlazorWebAssembly")))
        {
            Set(ProjectKind.Unknown, "Blazor WebAssembly project (Microsoft.NET.Sdk.BlazorWebAssembly) is not a V1 kind");
        }
        else if (IsTrue(outer.GetPropertyValue("UsingMicrosoftNETSdkWeb")))
        {
            if (outputType.Equals("Exe", StringComparison.OrdinalIgnoreCase))
                Set(ProjectKind.WebApi, "Microsoft.NET.Sdk.Web with OutputType=Exe (MVC/Razor Pages apps are not distinguished from Web APIs at this layer)");
            else
                Set(ProjectKind.Unknown, $"Microsoft.NET.Sdk.Web with OutputType='{outputType}'");
        }
        else if (IsTrue(outer.GetPropertyValue("UsingMicrosoftNETSdkWorker")))
        {
            Set(ProjectKind.Unknown, "Worker service (Microsoft.NET.Sdk.Worker) is not a V1 kind");
        }
        else
        {
            switch (outputType.ToLowerInvariant())
            {
                case "exe":
                    Set(ProjectKind.Console, "OutputType=Exe");
                    break;
                case "library":
                    Set(ProjectKind.ClassLibrary, "OutputType=Library");
                    break;
                case "winexe":
                    Set(ProjectKind.Unknown, "OutputType=WinExe (desktop application) is not a V1 kind");
                    break;
                default:
                    Set(ProjectKind.Unknown, $"Unrecognized OutputType '{outputType}'");
                    break;
            }
        }

        void Set(ProjectKind kind, string reason)
        {
            result.Kind = kind;
            result.KindReason = reason;
        }
    }

    private static void AddKindUnknownDiagnostic(EvaluatedProject result)
        => result.Diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.KindUnknown,
            DiagnosticSource.Discovery, $"Project kind is Unknown: {result.KindReason}", result.Candidate.Id));

    private static void AddEvaluationFailure(EvaluatedProject result, InvalidProjectFileException ex, string? tfm = null)
    {
        // With a logger attached, MSBuild usually logs the error before throwing; avoid recording it twice.
        if (ex.HasBeenLogged)
            return;

        var context = tfm is null ? "" : $" (TargetFramework={tfm})";
        result.Diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.EvaluationFailed,
            DiagnosticSource.MSBuildEvaluation,
            $"Evaluation failed{context}: " +
            EvaluationLogger.Format(ex.ProjectFile, ex.LineNumber, ex.ColumnNumber, ex.ErrorCode, ex.BaseMessage),
            result.Candidate.Id));
    }

    private static string? ResolveDirectory(Project project, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return PathUtil.Canonicalize(Path.Combine(project.DirectoryPath, PathUtil.FromMSBuild(value)));
    }

    private static bool IsTrue(string value) => string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        Collection.UnloadAllProjects();
        Collection.Dispose();
    }
}
