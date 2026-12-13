using Microsoft.Build.Construction;

namespace AppGraph.Discovery;

internal sealed record SolutionEntry(string DisplayName, string FullPath, bool IsWebSite);

/// <summary>
/// Reads solution entries with MSBuild's own solution parser (the one `dotnet build` uses), which handles both
/// .sln and .slnx. Solution folders are not projects and are dropped.
/// </summary>
internal static class SolutionReader
{
    /// <exception cref="Microsoft.Build.Exceptions.InvalidProjectFileException">The solution file is malformed.</exception>
    public static IReadOnlyList<SolutionEntry> Read(string solutionPath)
    {
        var solution = SolutionFile.Parse(solutionPath);
        var entries = new List<SolutionEntry>();

        foreach (var project in solution.ProjectsInOrder)
        {
            if (project.ProjectType == SolutionProjectType.SolutionFolder)
                continue;

            entries.Add(new SolutionEntry(
                project.ProjectName,
                project.AbsolutePath,
                IsWebSite: project.ProjectType == SolutionProjectType.WebProject));
        }

        return entries;
    }
}
