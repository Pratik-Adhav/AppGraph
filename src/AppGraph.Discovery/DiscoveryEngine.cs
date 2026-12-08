using AppGraph.Core.Diagnostics;
using AppGraph.Core.Inventory;
using Microsoft.Build.Exceptions;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.Discovery;

/// <summary>
/// Orchestrates Layer 1: solution parse, then classification, then MSBuild evaluation, then MSBuildWorkspace,
/// then assembly of a deterministic <see cref="ProjectInventory"/>. Must only be reached after MSBuild
/// registration (see <see cref="MsBuildRegistration"/>).
/// </summary>
internal static class DiscoveryEngine
{
    public static async Task<LoadedSolution> RunAsync(string solutionPath, CancellationToken cancellationToken)
    {
        var solutionFullPath = PathUtil.Canonicalize(solutionPath);
        if (!File.Exists(solutionFullPath))
            throw new FileNotFoundException($"Solution file not found: {solutionFullPath}", solutionFullPath);

        var format = Path.GetExtension(solutionFullPath).ToLowerInvariant() switch
        {
            ".sln" => SolutionFormat.Sln,
            ".slnx" => SolutionFormat.Slnx,
            _ => throw new ArgumentException($"Expected a .sln or .slnx file: {solutionFullPath}", nameof(solutionPath)),
        };

        var solutionDirectory = Path.GetDirectoryName(solutionFullPath)!;
        var solutionDiagnostics = new List<AnalysisDiagnostic>();

        IReadOnlyList<SolutionEntry> entries;
        try
        {
            entries = SolutionReader.Read(solutionFullPath);
        }
        catch (InvalidProjectFileException ex)
        {
            solutionDiagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.SolutionParseFailed,
                DiagnosticSource.MSBuildEvaluation, $"Solution could not be parsed: {ex.Message}"));
            return new LoadedSolution(
                new ProjectInventory(solutionFullPath, format, [], [], solutionDiagnostics), solutionDirectory, null, [], null);
        }

        using var evaluator = new ProjectEvaluator();

        // 1. Classify (dedupe by ID in case a solution lists the same file twice).
        var candidates = new List<CandidateProject>();
        var skipped = new List<SkippedProject>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var result = ProjectClassifier.Classify(entry, solutionDirectory, evaluator.Collection);
            var id = result.Candidate?.Id ?? result.Skipped!.Id;
            if (!seen.Add(id))
                continue;

            if (result.Candidate is not null)
                candidates.Add(result.Candidate);
            else
                skipped.Add(result.Skipped!);

            if (result.Diagnostic is not null)
                solutionDiagnostics.Add(result.Diagnostic);
        }

        // 2. Evaluate.
        var evaluated = candidates
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .Select(evaluator.Evaluate)
            .ToList();
        solutionDiagnostics.AddRange(evaluator.UnattributedDiagnostics);

        // 3. Roslyn's view. Projects whose evaluation failed are not opened: the design-time build would fail the
        //    same way, and Roslyn would still add an empty project, making "0 documents" look like a real answer.
        var loadable = evaluated.Where(e => !e.EvaluationFailed).ToList();
        WorkspaceResult? workspace = null;
        if (loadable.Count > 0)
        {
            workspace = await WorkspaceLoader.LoadAsync(DependenciesFirst(loadable), cancellationToken);
        }

        // 4. Assemble. From here on the workspace is owned by the returned LoadedSolution.
        try
        {
            var solutionIds = new HashSet<string>(seen, StringComparer.Ordinal);
            var assembled = evaluated
                .Select(e => Assemble(e, solutionDirectory, solutionIds, workspace))
                .ToList();

            var inventory = new ProjectInventory(
                solutionFullPath,
                format,
                assembled.Select(a => a.Project).ToList(),
                skipped.OrderBy(s => s.Id, StringComparer.Ordinal).ToList(),
                Sort(solutionDiagnostics));

            return new LoadedSolution(
                inventory,
                solutionDirectory,
                workspace?.Solution,
                assembled.Where(a => a.Loaded is not null).Select(a => a.Loaded!).ToList(),
                workspace?.Workspace);
        }
        catch
        {
            workspace?.Workspace.Dispose();
            throw;
        }
    }

    private static (InventoryProject Project, LoadedProject? Loaded) Assemble(
        EvaluatedProject e, string solutionDirectory, HashSet<string> solutionIds, WorkspaceResult? workspace)
    {
        var diagnostics = new List<AnalysisDiagnostic>(e.Diagnostics);
        var id = e.Candidate.Id;
        var tfmOrder = e.TargetFrameworks;

        // Project references: resolve to IDs, merge TFMs, validate.
        var projectReferences = new List<ProjectReference>();
        foreach (var group in e.ProjectReferences
                     .Select(r => (Path: PathUtil.Canonicalize(r.FullPath), r.TargetFramework))
                     .GroupBy(r => r.Path, PathUtil.Comparer))
        {
            var refId = PathUtil.ToId(solutionDirectory, group.Key);
            if (!File.Exists(group.Key))
            {
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.ProjectReferenceFileNotFound,
                    DiagnosticSource.Discovery, $"ProjectReference '{refId}' does not exist on disk.", id));
            }
            else if (!solutionIds.Contains(refId))
            {
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.ProjectReferenceNotInSolution,
                    DiagnosticSource.Discovery, $"ProjectReference '{refId}' is not part of the solution.", id));
            }

            projectReferences.Add(new ProjectReference(refId, OrderTfms(group.Select(r => r.TargetFramework), tfmOrder)));
        }

        // Package references: merge identical (name, version) across TFMs.
        var packageReferences = e.PackageReferences
            .GroupBy(p => (Name: p.Name.ToLowerInvariant(), p.Version))
            .Select(g => new PackageReference(
                g.First().Name,
                g.Key.Version,
                OrderTfms(g.SelectMany(p => p.TargetFrameworks), tfmOrder)))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .ThenBy(p => p.Version, StringComparer.Ordinal)
            .ToList();

        // Workspace diagnostics raised while loading this project.
        if (workspace is not null)
            diagnostics.AddRange(workspace.Diagnostics.Where(d => d.ProjectId == id));

        // Source documents (Roslyn), excluding generated/injected files (see EvaluatedProject.NonSourceRoots).
        int? sourceDocumentCount = null;
        if (e.EvaluationFailed)
        {
            diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Info, DiagnosticCodes.ProjectNotLoadedByWorkspace,
                DiagnosticSource.Discovery,
                "Not loaded into MSBuildWorkspace because evaluation failed; source documents are unknown.", id));
        }
        else if (workspace is not null)
        {
            if (workspace.DocumentsByProjectPath.TryGetValue(e.Candidate.FullPath, out var documents))
            {
                var excluded = e.NonSourceRoots.Count > 0
                    ? e.NonSourceRoots
                    : [Path.Combine(Path.GetDirectoryName(e.Candidate.FullPath)!, "obj")];
                sourceDocumentCount = documents.Count(d => !excluded.Any(root => PathUtil.IsUnder(d, root)));
            }
            else
            {
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.ProjectNotLoadedByWorkspace,
                    DiagnosticSource.MSBuildWorkspace,
                    "MSBuildWorkspace did not load this project; source documents are unknown. See MSBuildWorkspace diagnostics.",
                    id));
            }
        }

        var loaded = MapTargets(e, workspace, diagnostics);

        var project = new InventoryProject(
            id,
            e.Candidate.Name,
            e.Candidate.FullPath,
            e.Kind,
            e.KindReason,
            tfmOrder.ToList(),
            projectReferences.OrderBy(r => r.ProjectId, StringComparer.Ordinal).ToList(),
            packageReferences,
            sourceDocumentCount,
            Sort(diagnostics));
        return (project, loaded);
    }

    /// <summary>
    /// Pairs each Roslyn project (one per TFM) with its TFM. Single-TFM: the only TFM. Multi-TFM: MSBuildWorkspace
    /// names per-TFM projects "Name(tfm)", which is matched exactly against the evaluated TFM list (no free-form
    /// parsing). A Roslyn project that cannot be matched is reported, never guessed.
    /// </summary>
    private static LoadedProject? MapTargets(EvaluatedProject e, WorkspaceResult? workspace, List<AnalysisDiagnostic> diagnostics)
    {
        if (e.EvaluationFailed || workspace is null
            || !workspace.ProjectsByPath.TryGetValue(e.Candidate.FullPath, out var roslynProjects))
            return null;

        var targets = new List<LoadedTarget>();
        foreach (var roslynProject in roslynProjects)
        {
            string? tfm = e.TargetFrameworks.Count == 1
                ? e.TargetFrameworks[0]
                : e.TargetFrameworks.FirstOrDefault(t =>
                    roslynProject.Name.EndsWith($"({t})", StringComparison.OrdinalIgnoreCase));

            if (tfm is null)
            {
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.TargetFrameworkNotMapped,
                    DiagnosticSource.MSBuildWorkspace,
                    $"Roslyn project '{roslynProject.Name}' could not be matched to one of [{string.Join(";", e.TargetFrameworks)}]; it is excluded from code analysis.",
                    e.Candidate.Id));
                continue;
            }

            targets.Add(new LoadedTarget(tfm, roslynProject));
        }

        var declaredOrder = e.TargetFrameworks;
        targets.Sort((a, b) => declaredOrder.IndexOf(a.TargetFramework).CompareTo(declaredOrder.IndexOf(b.TargetFramework)));
        return targets.Count == 0 ? null : new LoadedProject(e.Candidate.Id, targets, e.NonSourceRoots.ToList());
    }

    /// <summary>
    /// Topological order over in-solution project references (leaves first), ties broken by ID so the order is
    /// deterministic. Projects in a reference cycle (invalid in MSBuild, but possible in input) go last, by ID.
    /// </summary>
    private static List<WorkspaceProjectRequest> DependenciesFirst(List<EvaluatedProject> projects)
    {
        var byPath = projects.ToDictionary(p => p.Candidate.FullPath, PathUtil.Comparer);
        var dependencies = projects.ToDictionary(
            p => p.Candidate.FullPath,
            p => p.ProjectReferences
                .Select(r => PathUtil.Canonicalize(r.FullPath))
                .Where(byPath.ContainsKey)
                .ToHashSet(PathUtil.Comparer),
            PathUtil.Comparer);

        var ordered = new List<WorkspaceProjectRequest>();
        var done = new HashSet<string>(PathUtil.Comparer);
        var remaining = projects.OrderBy(p => p.Candidate.Id, StringComparer.Ordinal).ToList();

        while (remaining.Count > 0)
        {
            var ready = remaining.FirstOrDefault(p => dependencies[p.Candidate.FullPath].All(done.Contains))
                        ?? remaining[0]; // cycle: break it deterministically
            ordered.Add(new WorkspaceProjectRequest(ready.Candidate.Id, ready.Candidate.FullPath));
            done.Add(ready.Candidate.FullPath);
            remaining.Remove(ready);
        }

        return ordered;
    }

    /// <summary>Distinct TFMs in the project's declared order.</summary>
    private static List<string> OrderTfms(IEnumerable<string> tfms, List<string> declaredOrder)
    {
        var set = new HashSet<string>(tfms, StringComparer.OrdinalIgnoreCase);
        return declaredOrder.Where(set.Contains).ToList();
    }

    private static List<AnalysisDiagnostic> Sort(IEnumerable<AnalysisDiagnostic> diagnostics)
        => diagnostics
            .OrderBy(d => d.ProjectId ?? "", StringComparer.Ordinal)
            .ThenBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .ToList();
}
