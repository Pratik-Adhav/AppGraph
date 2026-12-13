using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Inventory;

/// <summary>Output of Layer 1: everything known about the projects in a solution.</summary>
/// <param name="Projects">Analyzable projects, sorted by ID (ordinal).</param>
/// <param name="SkippedProjects">Recognized but unsupported/unreadable entries, sorted by ID (ordinal).</param>
/// <param name="Diagnostics">Solution-level diagnostics (not attributable to a single project).</param>
public sealed record ProjectInventory(
    string SolutionPath,
    SolutionFormat SolutionFormat,
    IReadOnlyList<InventoryProject> Projects,
    IReadOnlyList<SkippedProject> SkippedProjects,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics)
{
    /// <summary>All diagnostics: solution-level first, then per project in ID order.</summary>
    public IEnumerable<AnalysisDiagnostic> AllDiagnostics =>
        Diagnostics.Concat(Projects.SelectMany(p => p.Diagnostics));
}
