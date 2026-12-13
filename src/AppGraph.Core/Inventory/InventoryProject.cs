using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Inventory;

/// <summary>An analyzable (SDK-style C#) project. Multi-targeted projects appear once.</summary>
/// <param name="Id">Stable ID: project file path relative to the solution directory, '/'-separated, on-disk casing.</param>
/// <param name="Name">Project file name without extension.</param>
/// <param name="FullPath">Absolute path to the project file (machine-specific; not part of identity).</param>
/// <param name="KindReason">Human-readable explanation of how <see cref="Kind"/> was decided.</param>
/// <param name="TargetFrameworks">TFMs in declared order.</param>
/// <param name="SourceDocumentCount">
/// Distinct C# documents Roslyn sees for this project across all TFMs, excluding generated files under the
/// intermediate output folder (obj/). Null when MSBuildWorkspace did not load the project.
/// </param>
/// <param name="Diagnostics">Diagnostics attributable to this project.</param>
public sealed record InventoryProject(
    string Id,
    string Name,
    string FullPath,
    ProjectKind Kind,
    string KindReason,
    IReadOnlyList<string> TargetFrameworks,
    IReadOnlyList<ProjectReference> ProjectReferences,
    IReadOnlyList<PackageReference> PackageReferences,
    int? SourceDocumentCount,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);
