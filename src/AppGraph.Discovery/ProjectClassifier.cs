using AppGraph.Core.Diagnostics;
using AppGraph.Core.Inventory;
using Microsoft.Build.Construction;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Exceptions;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.Discovery;

/// <summary>A solution entry that passed classification: an existing, SDK-style .csproj.</summary>
internal sealed record CandidateProject(string Id, string Name, string FullPath);

internal sealed record ClassificationResult(CandidateProject? Candidate, SkippedProject? Skipped, AnalysisDiagnostic? Diagnostic);

/// <summary>
/// Decides whether a solution entry can be analyzed, by extension and (for .csproj) by reading the project XML
/// through MSBuild's construction model. Unsupported entries are reported, never thrown.
/// </summary>
internal static class ProjectClassifier
{
    public static ClassificationResult Classify(SolutionEntry entry, string solutionDirectory, ProjectCollection collection)
    {
        if (entry.IsWebSite)
        {
            var webId = PathUtil.ToId(solutionDirectory, Path.GetFullPath(entry.FullPath));
            return Skip(webId, entry.DisplayName, entry.FullPath, SkipReason.WebSiteProject,
                DiagnosticCodes.WebSiteProjectUnsupported, DiagnosticSeverity.Warning,
                "Web Site projects (folder-based, no project file) are not supported.");
        }

        var fullPath = PathUtil.Canonicalize(entry.FullPath);
        var id = PathUtil.ToId(solutionDirectory, fullPath);
        var name = Path.GetFileNameWithoutExtension(fullPath);

        if (!File.Exists(fullPath))
        {
            return Skip(id, name, fullPath, SkipReason.FileNotFound, DiagnosticCodes.ProjectFileNotFound,
                DiagnosticSeverity.Error, $"The solution references '{fullPath}', which does not exist.");
        }

        switch (Path.GetExtension(fullPath).ToLowerInvariant())
        {
            case ".shproj":
                return Skip(id, name, fullPath, SkipReason.SharedProject, DiagnosticCodes.SharedProjectUnsupported,
                    DiagnosticSeverity.Warning,
                    "Shared projects (.shproj) are not supported. Their files are only analyzed through projects that import them.");

            case ".sqlproj":
                return Skip(id, name, fullPath, SkipReason.SqlProject, DiagnosticCodes.SqlProjectUnsupported,
                    DiagnosticSeverity.Warning,
                    "SQL Server database projects (.sqlproj) are not supported; the database is analyzed from SQL Server directly.");

            case ".csproj":
                break;

            default:
                return Skip(id, name, fullPath, SkipReason.UnsupportedProjectType, DiagnosticCodes.ProjectTypeUnsupported,
                    DiagnosticSeverity.Warning,
                    $"'{Path.GetExtension(fullPath)}' projects are not supported (V1 analyzes C# projects only).");
        }

        ProjectRootElement root;
        try
        {
            root = ProjectRootElement.Open(fullPath, collection);
        }
        catch (InvalidProjectFileException ex)
        {
            return Skip(id, name, fullPath, SkipReason.InvalidProjectFile, DiagnosticCodes.ProjectFileInvalid,
                DiagnosticSeverity.Error, $"Project file could not be read: {ex.Message}");
        }

        if (!IsSdkStyle(root))
        {
            return Skip(id, name, fullPath, SkipReason.LegacyNonSdkProject, DiagnosticCodes.LegacyProjectUnsupported,
                DiagnosticSeverity.Warning,
                "Legacy (non-SDK-style) C# project. Only SDK-style projects are supported.");
        }

        return new ClassificationResult(new CandidateProject(id, name, fullPath), null, null);
    }

    /// <summary>
    /// SDK-style means the project imports an MSBuild SDK in any of the three supported spellings:
    /// <c>&lt;Project Sdk="..."&gt;</c>, a <c>&lt;Sdk Name="..."/&gt;</c> element, or
    /// <c>&lt;Import Project="Sdk.props" Sdk="..."/&gt;</c>.
    /// </summary>
    internal static bool IsSdkStyle(ProjectRootElement root)
        => !string.IsNullOrWhiteSpace(root.Sdk)
           || root.Children.OfType<ProjectSdkElement>().Any()
           || root.Imports.Any(i => !string.IsNullOrWhiteSpace(i.Sdk));

    private static ClassificationResult Skip(
        string id, string name, string fullPath, SkipReason reason, string code, DiagnosticSeverity severity, string detail)
        => new(null,
            new SkippedProject(id, name, fullPath, reason, detail),
            new AnalysisDiagnostic(severity, code, DiagnosticSource.Discovery, detail, id));
}
