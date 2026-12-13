using AppGraph.Core.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using DiagnosticSeverity = AppGraph.Core.Diagnostics.DiagnosticSeverity;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.Discovery;

internal sealed record WorkspaceProjectRequest(string Id, string FullPath);

/// <summary>Result of loading. Owns the workspace: the caller must dispose it (via <see cref="LoadedSolution"/>).</summary>
internal sealed record WorkspaceResult(
    MSBuildWorkspace Workspace,
    Solution Solution,
    IReadOnlyDictionary<string, List<Project>> ProjectsByPath,
    IReadOnlyDictionary<string, HashSet<string>> DocumentsByProjectPath,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);

/// <summary>
/// Loads projects into Roslyn's MSBuildWorkspace (a design-time build run by an out-of-process build host) and
/// returns, per project file, the distinct document paths across all TFMs.
/// </summary>
/// <remarks>
/// <para>
/// Why projects are opened one at a time (OpenProjectAsync), dependencies first, instead of OpenSolutionAsync:
/// (1) OpenSolutionAsync also tries to load entries that discovery already skipped (.sqlproj, .shproj, legacy,
///     missing). It reports each as a Failure, so every solution containing e.g. a .sqlproj would "fail";
/// (2) WorkspaceDiagnostic has no structured link to a project. Opening projects leaves-first means that when
///     project X is opened, its in-solution dependencies are already loaded, so any new diagnostic was raised while
///     loading X itself or something only X pulls in (e.g. a skipped or missing reference). It is attributed to X.
/// </para>
/// <para>
/// Roslyn creates one project per TFM (e.g. "Lib(net8.0)", "Lib(net9.0)"); grouping documents by canonical file
/// path is what dedupes multi-targeted projects. Opening a project that is already in the workspace throws, so
/// projects already loaded as someone's dependency are not opened again.
/// </para>
/// </remarks>
internal static class WorkspaceLoader
{
    public static async Task<WorkspaceResult> LoadAsync(
        IReadOnlyList<WorkspaceProjectRequest> projectsInLoadOrder, CancellationToken cancellationToken)
    {
        var diagnostics = new List<AnalysisDiagnostic>();
        var workspace = MSBuildWorkspace.Create();
        try
        {
            return await LoadCoreAsync(workspace, projectsInLoadOrder, diagnostics, cancellationToken);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    private static async Task<WorkspaceResult> LoadCoreAsync(
        MSBuildWorkspace workspace,
        IReadOnlyList<WorkspaceProjectRequest> projectsInLoadOrder,
        List<AnalysisDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {

        foreach (var request in projectsInLoadOrder)
        {
            if (IsLoaded(workspace.CurrentSolution, request.FullPath))
                continue;

            var before = workspace.Diagnostics.Count;
            try
            {
                await workspace.OpenProjectAsync(request.FullPath, cancellationToken: cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.WorkspaceFailure,
                    DiagnosticSource.MSBuildWorkspace, $"OpenProjectAsync failed: {ex.GetType().Name}: {ex.Message}",
                    request.Id));
            }

            // MSBuild reports some non-fatal problems as failures (e.g. NuGet audit warnings about vulnerable packages).
            // Classified by outcome, not by message text: a failure for a project that still loaded with its documents is
            // a warning (DISC034); a failure for a project that did not load stays an error (DISC030). Nothing is dropped.
            var loaded = workspace.CurrentSolution.Projects.Any(p => p.FilePath is not null
                && PathUtil.Comparer.Equals(PathUtil.Canonicalize(p.FilePath), request.FullPath) && p.Documents.Any());
            foreach (var d in workspace.Diagnostics.Skip(before))
            {
                var isFailure = d.Kind == WorkspaceDiagnosticKind.Failure;
                diagnostics.Add(new AnalysisDiagnostic(
                    isFailure && !loaded ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
                    !isFailure ? DiagnosticCodes.WorkspaceWarning : loaded ? DiagnosticCodes.WorkspaceFailureProjectLoaded : DiagnosticCodes.WorkspaceFailure,
                    DiagnosticSource.MSBuildWorkspace,
                    d.Message,
                    request.Id));
            }
        }

        var solution = workspace.CurrentSolution;
        var documents = new Dictionary<string, HashSet<string>>(PathUtil.Comparer);
        var projects = new Dictionary<string, List<Project>>(PathUtil.Comparer);
        foreach (var project in solution.Projects)
        {
            if (project.FilePath is null)
                continue;

            var key = PathUtil.Canonicalize(project.FilePath);
            if (!documents.TryGetValue(key, out var set))
            {
                documents[key] = set = new HashSet<string>(PathUtil.Comparer);
                projects[key] = [];
            }

            projects[key].Add(project);

            foreach (var document in project.Documents)
            {
                if (document.FilePath is not null)
                    set.Add(Path.GetFullPath(document.FilePath));
            }
        }

        return new WorkspaceResult(workspace, solution, projects, documents, diagnostics);
    }

    private static bool IsLoaded(Solution solution, string canonicalPath)
        => solution.Projects.Any(p => p.FilePath is not null
                                      && PathUtil.Comparer.Equals(PathUtil.Canonicalize(p.FilePath), canonicalPath));
}
