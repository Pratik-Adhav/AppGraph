using AppGraph.Core.Inventory;
using Microsoft.CodeAnalysis;

namespace AppGraph.Discovery;

/// <summary>
/// Layer 1 output plus the live Roslyn view, so Layer 2 analyzes exactly what discovery loaded (no second
/// design-time build). Disposing shuts down the MSBuildWorkspace and its build host process.
/// </summary>
/// <remarks>
/// Only Roslyn Workspaces types appear in this API, never MSBuild types. The workspace is held as
/// <see cref="IDisposable"/> so that loading this type never pulls in Microsoft.CodeAnalysis.Workspaces.MSBuild,
/// which depends on Microsoft.Build.Framework (see <see cref="MsBuildRegistration"/>).
/// </remarks>
public sealed class LoadedSolution : IDisposable
{
    private IDisposable? _workspace;

    internal LoadedSolution(
        ProjectInventory inventory,
        string solutionDirectory,
        Solution? roslynSolution,
        IReadOnlyList<LoadedProject> projects,
        IDisposable? workspace)
    {
        Inventory = inventory;
        SolutionDirectory = solutionDirectory;
        RoslynSolution = roslynSolution;
        Projects = projects;
        _workspace = workspace;
    }

    public ProjectInventory Inventory { get; }

    /// <summary>Directory of the solution file; project and location IDs are relative to it.</summary>
    public string SolutionDirectory { get; }

    /// <summary>Roslyn snapshot; null when no project could be loaded.</summary>
    public Solution? RoslynSolution { get; }

    /// <summary>Inventory projects that have at least one Roslyn project, in ID order.</summary>
    public IReadOnlyList<LoadedProject> Projects { get; }

    public void Dispose()
    {
        _workspace?.Dispose();
        _workspace = null;
    }
}

/// <param name="ProjectId">Inventory project ID.</param>
/// <param name="Targets">One Roslyn project per TFM, in declared TFM order.</param>
/// <param name="NonSourceRoots">Directories whose files are not user-authored (obj/, NuGet package root, .NET root).</param>
public sealed record LoadedProject(string ProjectId, IReadOnlyList<LoadedTarget> Targets, IReadOnlyList<string> NonSourceRoots);

public sealed record LoadedTarget(string TargetFramework, Project Project);
