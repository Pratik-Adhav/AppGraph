namespace AppGraph.Tests;

/// <summary>Locates the repo's fixtures/ directory by walking up from the test output folder.</summary>
public static class FixturePaths
{
    public static string RepoRoot { get; } = FindRepoRoot();

    public static string SampleShopDir => Path.Combine(RepoRoot, "fixtures", "SampleShop");
    public static string SampleShopSolution => Path.Combine(SampleShopDir, "SampleShop.sln");
    public static string SampleShopSlnx => Path.Combine(SampleShopDir, "SampleShop.slnx");

    public static string SampleShopDbScript => Path.Combine(SampleShopDir, "db", "SampleShopDb.sql");

    /// <summary>The SampleShop Angular frontend (Layer 7).</summary>
    public static string SampleShopUiDir => Path.Combine(SampleShopDir, "ui");

    public static string FrontendEdgeCasesDir => Path.Combine(RepoRoot, "fixtures", "FrontendEdgeCases");

    public static string EdgeCasesDir => Path.Combine(RepoRoot, "fixtures", "DiscoveryEdgeCases");
    public static string EdgeCasesSolution => Path.Combine(EdgeCasesDir, "EdgeCases.sln");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AppGraph.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException(
            $"Could not find AppGraph.sln above '{AppContext.BaseDirectory}'.");
    }
}
