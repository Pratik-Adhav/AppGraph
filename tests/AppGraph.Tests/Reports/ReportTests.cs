using AppGraph.Core.Code;
using AppGraph.Core.Graph;
using AppGraph.Graph;
using AppGraph.Reports;
using AppGraph.Tests.Discovery;
using AppGraph.Tests.Graph;
using AppGraph.Tests.Links;

namespace AppGraph.Tests.Reports;

/// <summary>
/// Snapshot comparison against files in tests/AppGraph.Tests/Reports/Snapshots. A missing or different snapshot fails the
/// test and writes <c>*.received.*</c> beside it; review it, then accept with APPGRAPH_UPDATE_SNAPSHOTS=1 (or rename it).
/// </summary>
internal static class Snapshot
{
    private static readonly string Directory = Path.Combine(RepositoryRoot(), "tests", "AppGraph.Tests", "Reports", "Snapshots");

    public static void Verify(string fileName, string actual)
    {
        if (Check(fileName, actual) is { } failure)
            Assert.Fail(failure);
    }

    /// <summary>Compares (or, in update mode, writes) one snapshot; returns the failure message, or null.</summary>
    public static string? Check(string fileName, string actual)
    {
        actual = actual.Replace("\r\n", "\n", StringComparison.Ordinal);
        var path = Path.Combine(Directory, fileName);
        var received = Path.Combine(Directory, Path.GetFileNameWithoutExtension(fileName) + ".received" + Path.GetExtension(fileName));

        System.IO.Directory.CreateDirectory(Directory);
        if (Environment.GetEnvironmentVariable("APPGRAPH_UPDATE_SNAPSHOTS") == "1")
        {
            File.WriteAllText(path, actual);
            File.Delete(received);
            return null;
        }
        if (!File.Exists(path))
        {
            File.WriteAllText(received, actual);
            return $"No snapshot {path}; wrote {received}. Review it, then accept with APPGRAPH_UPDATE_SNAPSHOTS=1.";
        }

        var expected = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
        if (expected == actual)
        {
            File.Delete(received);
            return null;
        }

        File.WriteAllText(received, actual);
        var e = expected.Split('\n');
        var a = actual.Split('\n');
        var line = Enumerable.Range(0, Math.Min(e.Length, a.Length)).FirstOrDefault(i => e[i] != a[i], Math.Min(e.Length, a.Length));
        return ($"{fileName} differs at line {line + 1} (wrote {received}):\n  expected: {(line < e.Length ? e[line] : "<end>")}\n  actual:   {(line < a.Length ? a[line] : "<end>")}");
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AppGraph.sln")))
                return dir.FullName;
        }
        throw new InvalidOperationException("AppGraph.sln not found above the test output directory.");
    }
}

internal static class ReportSupport
{
    /// <summary>
    /// Writes the graph to a fresh SQLite database with a fixed scan record (scan 1, fixed times, relative solution path) and
    /// loads the reports from it, so the snapshots exercise the real store round trip and do not depend on the machine.
    /// </summary>
    public static ReportGenerator FromStore(CodeGraph graph, string? databaseName, Action<ReportGenerator> use, string? frontendPath = null, string? frontendConfiguration = null)
    {
        var path = GraphTestSupport.TempDatabase();
        try
        {
            using (var store = GraphStore.Open(path))
                store.WriteScan(graph, "fixtures/SampleShop/SampleShop.sln", databaseName, GraphTestSupport.Started, GraphTestSupport.Started.AddSeconds(5),
                    frontendPath, frontendConfiguration);
            var generator = ReportGenerator.Load(path);
            use(generator);
            return generator;
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }

    public static void VerifyBoth(string name, RenderedReport report)
    {
        // Check both before failing, so one run writes every received file.
        var failures = new[] { Snapshot.Check(name + ".md", report.Markdown), Snapshot.Check(name + ".json", report.Json) }.OfType<string>().ToList();
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    public static string Id(ReportGenerator g, string name, params string[] types)
    {
        var lookup = g.Engine.Lookup.Resolve(name, types);
        Assert.True(lookup.IsUnique, $"'{name}' is not unique");
        return lookup.NodeId!;
    }
}

/// <summary>Stage 6 snapshots on the code-only SampleShop graph (always run).</summary>
[Collection(DiscoveryCollection.Name)]
public class CodeReportTests(DiscoveryFixture fixture)
{
    private CodeGraph Graph() => GraphBuilder.Build(new GraphInputs(
        fixture.SampleShop, new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships), fixture.SampleShopApi));

    [Fact]
    public void Solution_summary_snapshot()
        => ReportSupport.FromStore(Graph(), null, g => ReportSupport.VerifyBoth("code.summary", ReportWriter.Render(g.Summary())));

    [Fact]
    public void Dependency_report_snapshot()
        => ReportSupport.FromStore(Graph(), null, g => ReportSupport.VerifyBoth("code.dependencies", ReportWriter.Render(g.Dependencies())));

    [Fact]
    public void Api_report_snapshot_without_database()
        => ReportSupport.FromStore(Graph(), null, g => ReportSupport.VerifyBoth("code.api", ReportWriter.Render(g.Api())));

    [Fact]
    public void Database_report_without_database_states_the_gap()
        => ReportSupport.FromStore(Graph(), null, g =>
        {
            var report = g.Database();
            Assert.Empty(report.Tables);
            var gap = Assert.Single(report.Coverage.Gaps);
            Assert.Equal(("Database", "all database objects"), (gap.Area, gap.Subject));
        });

    [Fact]
    public void Impact_report_snapshot_for_a_method()
        => ReportSupport.FromStore(Graph(), null, g =>
            ReportSupport.VerifyBoth("code.impact-ProductRepository.GetByIdAsync",
                ReportWriter.Render(g.Impact(ReportSupport.Id(g, "ProductRepository.GetByIdAsync")))));

    [Fact]
    public void Exact_facts_behind_the_snapshots()
        => ReportSupport.FromStore(Graph(), null, g =>
        {
            // Spot checks with exact values, so a wrong snapshot cannot be accepted by accident.
            var summary = g.Summary();
            Assert.Equal((5, 28, 7, 104), (summary.Projects.Count, summary.Classes.Count, summary.Interfaces.Count, summary.Methods.Count));
            Assert.Equal(new ScanHeader(1, "2026-11-09T10:00:00.0000000Z", "2026-11-09T10:00:05.0000000Z", "fixtures/SampleShop/SampleShop.sln", null, 2, 169, 304), summary.Header);
            Assert.Equal(["PricingService.PricingService() (implicit)", "Category.Category() (implicit)"],
                summary.Methods.Where(m => m.Kind == "Synthesized").Select(m => $"{m.Type}.{m.Signature}").Order(StringComparer.Ordinal).Reverse());

            var dependencies = g.Dependencies();
            Assert.Equal("Method: TextNormalizer.Collapse(string), TextNormalizer.Normalize(string)",
                string.Join("; ", dependencies.Cycles.Select(c => $"{c.Level}: {string.Join(", ", c.Members)}")));
            Assert.Equal(["OrderRepository.GetByIdAsync(int)"],
                Assert.Single(dependencies.MethodDependencies, d => d.Caller == "OrderService.GetOrderAsync(int)" && d.Callee.Contains("GetByIdAsync")).PossibleTargets);

            var api = g.Api();
            var quote = Assert.Single(api.Endpoints, e => e.Route == "/api/pricing/quote");
            Assert.False(quote.Traced);
            var place = Assert.Single(api.Endpoints, e => e.Route == "/api/orders" && e.HttpMethod == "POST");
            Assert.Equal(["OrderService", "PricingService", "SqlConnectionFactory"], place.Services);
            Assert.Equal(["OrderRepository", "ProductRepository"], place.Repositories);
            Assert.Empty(place.Tables); // no database in this scan

            var impact = g.Impact(ReportSupport.Id(g, "ProductRepository.GetByIdAsync"));
            Assert.Equal(["Controller 2", "Service 2", "Repository 1", "StoredProcedure 0", "Table 0", "Endpoint 2", "Method 4"],
                impact.Counts.Select(c => $"{c.Name} {c.Value}"));
            Assert.Contains(impact.Coverage.Gaps, x => x.Area == "Database");
        });
}

/// <summary>Stage 6 snapshots on the full SampleShop graph (code + SampleShopDb). Skipped without APPGRAPH_SQL_PASSWORD.</summary>
[Collection(LinkCollection.Name)]
public class DatabaseReportTests(LinkFixture fixture)
{
    private CodeGraph Graph()
    {
        Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
        return GraphBuilder.Build(fixture.GraphInputs);
    }

    [SkippableFact]
    public void Database_report_snapshot()
        => ReportSupport.FromStore(Graph(), "SampleShopDb", g => ReportSupport.VerifyBoth("full.database", ReportWriter.Render(g.Database())));

    [SkippableFact]
    public void Api_report_snapshot_with_tables_reached()
        => ReportSupport.FromStore(Graph(), "SampleShopDb", g => ReportSupport.VerifyBoth("full.api", ReportWriter.Render(g.Api())));

    [SkippableFact]
    public void Impact_report_snapshot_for_a_column()
        => ReportSupport.FromStore(Graph(), "SampleShopDb", g =>
            ReportSupport.VerifyBoth("full.impact-dbo.Products.StockQuantity",
                ReportWriter.Render(g.Impact(ReportSupport.Id(g, "dbo.Products.StockQuantity", NodeTypes.Column)))));

    [SkippableFact]
    public void Exact_facts_behind_the_snapshots()
        => ReportSupport.FromStore(Graph(), "SampleShopDb", g =>
        {
            var db = g.Database();
            Assert.Equal(["Tables 6", "Views 2", "Stored procedures 9", "Functions 2", "Columns 43", "Foreign keys 4", "EF entity mappings 3",
                          "C# data accesses 14", "Modules not fully analyzable 1", "Objects not referenced by code 8"], db.Totals.Select(c => $"{c.Name} {c.Value}"));
            Assert.Equal(["dbo.OrderLines (Insert)", "dbo.Orders (Insert)", "dbo.Products (Update)"], Assert.Single(db.Procedures, p => p.Name == "dbo.usp_CreateOrder").Writes);
            Assert.Equal(["PK", "FK -> dbo.Orders.OrderId"], db.Tables.Single(t => t.Name == "dbo.OrderLines").Columns.Single(c => c.Name == "OrderId").Notes);
            Assert.Contains(db.Coverage.Gaps, x => x is { Area: "Dynamic SQL", Subject: "dbo.usp_SearchProducts" });
            Assert.Equal(2, db.Coverage.Gaps.Count(x => x.Area == "SQL built at run time"));

            var place = Assert.Single(g.Api().Endpoints, e => e.Route == "/api/orders" && e.HttpMethod == "POST");
            Assert.Equal(["audit.OrderAudit (WRITES Insert)", "dbo.OrderLines (WRITES Insert)", "dbo.Orders (WRITES Insert)", "dbo.Products (READS, WRITES Update)"], place.Tables);

            var impact = g.Impact(ReportSupport.Id(g, "dbo.Products.StockQuantity", NodeTypes.Column));
            Assert.Equal(["Controller 2", "Service 2", "Repository 2", "StoredProcedure 3", "Table 0", "Endpoint 3", "Method 10", "View 1"],
                impact.Counts.Select(c => $"{c.Name} {c.Value}"));
            Assert.Equal(["dbo.usp_SearchProducts"], impact.Unknown);
        });
}
