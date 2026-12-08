using System.Globalization;

namespace AppGraph.ConsoleHost;

/// <summary>
/// One output folder per scan: <c>out/&lt;AppName&gt;_yyyyMMddHHmmss</c> (AppName = solution name up to its first dot; local start time), with <c>_1</c>, <c>_2</c>, ...
/// appended when a folder with that name already exists. <c>out/latest-run.txt</c> names the newest completed run, which
/// <c>query</c> and <c>report</c> use unless <c>--run &lt;folder name&gt;</c> is given.
/// </summary>
internal static class RunFolders
{
    private const string LatestFile = "latest-run.txt";

    /// <summary>Creates a new, unique run folder and returns its full path.</summary>
    public static string Create(string outputRoot, string solutionPath, DateTimeOffset startedAt)
    {
        Directory.CreateDirectory(outputRoot);
        // App name = solution name up to its first '.': OnlineCourse.API.sln -> OnlineCourse.
        var appName = Sanitize(Path.GetFileNameWithoutExtension(solutionPath).Split('.')[0]);
        var baseName = $"{appName}_{startedAt.ToLocalTime().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)}";

        var name = baseName;
        for (var suffix = 1; Directory.Exists(Path.Combine(outputRoot, name)); suffix++)
            name = $"{baseName}_{suffix}";

        var path = Path.GetFullPath(Path.Combine(outputRoot, name));
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Records <paramref name="runFolder"/> as the newest completed run (only after its graph is written).</summary>
    public static void MarkLatest(string outputRoot, string runFolder)
        => File.WriteAllText(Path.Combine(outputRoot, LatestFile), Path.GetFileName(runFolder) + "\n");

    /// <summary>The folder of the named run, or of the latest run when <paramref name="runName"/> is null; null if there is none.</summary>
    public static string? Resolve(string outputRoot, string? runName)
    {
        if (runName is null)
        {
            var latest = Path.Combine(outputRoot, LatestFile);
            if (!File.Exists(latest))
                return null;
            runName = File.ReadAllText(latest).Trim();
        }
        var path = Path.GetFullPath(Path.Combine(outputRoot, runName));
        return Directory.Exists(path) ? path : null;
    }

    private static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(c => invalid.Contains(c) || char.IsWhiteSpace(c) ? '_' : c).ToArray();
        return chars.Length == 0 ? "App" : new string(chars);
    }
}
