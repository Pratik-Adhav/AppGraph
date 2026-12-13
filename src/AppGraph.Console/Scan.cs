using AppGraph.CodeAnalysis;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Graph;
using AppGraph.DbAnalysis;
using AppGraph.Discovery;
using AppGraph.FrontendAnalysis;
using AppGraph.Graph;
using AppGraph.Reports;

namespace AppGraph.ConsoleHost;

/// <summary>
/// <c>appgraph scan</c>: every layer into a new run folder. By default the console shows one line per step, the diagnostics
/// grouped by code, and where the results are; <c>--verbose</c> also prints each layer's full tables (the JSON files in the
/// run folder always hold everything).
/// </summary>
internal static class Scan
{
    /// <summary>
    /// The connection string with the password from <see cref="AppGraphConfig.PasswordVariable"/>. Returns null and the reason
    /// when there is no database or no password; a password written in the connection string is used, with a warning.
    /// </summary>
    public static (string? Connection, string? Problem) ConnectionString(AppGraphConfig config)
    {
        if (config.Database is null)
            return (null, "no database is configured");
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(config.Database);
        if (!string.IsNullOrEmpty(builder.Password))
            return (builder.ConnectionString, "the connection string contains a password; keep it out of files by using an environment variable");
        if (builder.IntegratedSecurity)
            return (builder.ConnectionString, null);
        var password = Environment.GetEnvironmentVariable(config.PasswordVariable);
        if (string.IsNullOrEmpty(password))
            return (null, $"{config.PasswordVariable} is not set, so the database cannot be read");
        builder.Password = password;
        return (builder.ConnectionString, null);
    }

    /// <summary>The connection string with any password masked, for display.</summary>
    public static string Masked(string connection)
    {
        var shown = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);
        if (!string.IsNullOrEmpty(shown.Password))
            shown.Password = "*****";
        return shown.ConnectionString;
    }

    public static async Task<int> RunAsync(AppGraphConfig config, bool verbose)
    {
        var problems = config.ProblemsForScan();
        if (problems.Count > 0)
        {
            foreach (var p in problems)
                Console.Error.WriteLine($"✗ {p}");
            Console.Error.WriteLine("Run ./appgraph doctor to check the whole setup.");
            return 2;
        }

        var startedAt = DateTimeOffset.UtcNow;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // Register MSBuild before anything that could touch MSBuild types gets JIT-compiled.
        MsBuildRegistration.EnsureRegistered();

        var solutionPath = config.SolutionPath!;
        var (connection, dbProblem) = ConnectionString(config);
        var notes = new List<string>(); // parts skipped, shown in the final summary

        Console.WriteLine("AppGraph scan");
        Console.WriteLine($"  solution  {solutionPath}");
        Console.WriteLine($"  database  {(config.Database is null ? "(none)" : Masked(connection ?? config.Database))}");
        Console.WriteLine($"  frontend  {(config.FrontendPath is null ? "(none)" : $"{config.FrontendPath} ({config.FrontendConfiguration})")}");
        if (config.SourceFile is not null)
            Console.WriteLine($"  config    {config.SourceFile}");
        var run = RunFolders.Create(config.OutputPath, solutionPath, startedAt);
        Console.WriteLine();

        var details = verbose ? Console.Out : TextWriter.Null;
        void Step(string text) => Console.WriteLine($"  {text}");
        void Section(string title)
        {
            if (verbose)
                Console.WriteLine($"\n== {title} ==");
        }
        async Task WriteAsync(string fileName, string content) => await File.WriteAllTextAsync(Path.Combine(run, fileName), content);

        // Layer 1
        Section("Layer 1: projects");
        using var loaded = await SolutionDiscovery.LoadAsync(solutionPath);
        var inventory = loaded.Inventory;
        InventoryPrinter.Print(inventory, details);
        await WriteAsync("inventory.json", OutputJson.Serialize(inventory));
        Step($"✓ projects       {inventory.Projects.Count}");

        // Layer 2 (2a types, 2b members, 2c relationships) in one pass, then 2d
        Section("Layer 2: code");
        var analysis = await CodeInventoryBuilder.AnalyzeAsync(loaded);
        CodeInventoryPrinter.Print(analysis.Code, details);
        await WriteAsync("code.json", OutputJson.Serialize(analysis.Code));
        Section("Layer 2c: relationships");
        RelationshipPrinter.Print(analysis.Relationships, details);
        await WriteAsync("relationships.json", OutputJson.Serialize(analysis.Relationships));
        Section("Layer 2d: API surface");
        var api = await ApiSurfaceBuilder.BuildAsync(loaded, analysis);
        ApiSurfacePrinter.Print(api, details);
        await WriteAsync("api.json", OutputJson.Serialize(api));
        Step($"✓ code           analyzed (types, members, calls, API surface)");

        // Layer 3
        Core.Database.DatabaseInventory? database = null;
        Core.Database.SqlRelationshipInventory? sql = null;
        Core.Links.CodeDbLinkInventory? links = null;
        if (connection is null)
        {
            Step($"! database       skipped: {dbProblem}");
            if (config.Database is not null)
                notes.Add($"Database skipped: {dbProblem}. Fix: export {config.PasswordVariable}='<password>' and scan again.");
        }
        else
        {
            Section("Layer 3a: database");
            database = await DatabaseCatalogReader.ReadAsync(connection);
            DatabasePrinter.Print(database, details);
            await WriteAsync("database.json", OutputJson.Serialize(database));

            Section("Layer 3b: SQL module relationships");
            sql = SqlModuleAnalyzer.Analyze(database);
            SqlRelationshipPrinter.Print(sql, details);
            await WriteAsync("sql-relationships.json", OutputJson.Serialize(sql));

            Section("Layer 3c: code ↔ database links");
            links = await CodeDbLinker.LinkAsync(loaded, analysis, database);
            LinkPrinter.Print(links, details);
            await WriteAsync("links.json", OutputJson.Serialize(links));
            var failed = database.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
            Step(failed
                ? $"✗ database       could not be read completely (see diagnostics below)"
                : $"✓ database       {database.DatabaseName}");
            if (dbProblem is not null)
                notes.Add($"Database: {dbProblem}.");
        }

        // Layer 7: frontend
        Core.Frontend.FrontendInventory? frontend = null;
        Core.Frontend.FrontendApiLinkInventory? frontendLinks = null;
        if (config.FrontendPath is null)
            Step("- frontend       none configured");
        else
        {
            Section($"Layer 7: frontend (configuration for API links: {config.FrontendConfiguration})");
            frontend = await FrontendAnalyzer.AnalyzeAsync(config.FrontendPath);
            FrontendPrinter.Print(frontend, details);
            await WriteAsync("frontend.json", OutputJson.Serialize(frontend));

            Section($"Layer 7e: frontend → backend links (configuration {config.FrontendConfiguration})");
            frontendLinks = FrontendApiLinker.Link(frontend, api, config.FrontendConfiguration);
            FrontendLinkPrinter.Print(frontendLinks, details);
            await WriteAsync("frontend-links.json", OutputJson.Serialize(frontendLinks));
            var failed = frontend.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
            Step(failed ? "✗ frontend       could not be analyzed (see diagnostics below)" : $"✓ frontend       {frontend.WorkspaceId}");
        }

        // Layer 4: unified graph, persisted as a new (versioned) scan
        var graph = GraphBuilder.Build(new GraphInputs(inventory, analysis, api, database, sql, links, frontend, frontendLinks));
        Section("Layer 4: graph");
        GraphPrinter.Print(graph, details);
        var graphPath = Path.Combine(run, "appgraph.db");
        using (var store = GraphStore.Open(graphPath))
            store.WriteScan(graph, inventory.SolutionPath, database?.DatabaseName, startedAt, DateTimeOffset.UtcNow,
                frontend?.WorkspacePath, frontend is null ? null : config.FrontendConfiguration);
        RunFolders.MarkLatest(config.OutputPath, run);
        Step($"✓ graph          {graph.Nodes.Count} nodes, {graph.Edges.Count} edges");

        // Reports and the context pack for AI coding agents, from the stored scan
        var generator = ReportGenerator.Load(graphPath);
        var reportsDir = Path.Combine(run, "reports");
        if (verbose)
            Console.WriteLine("\n== Reports ==");
        ReportCommands.WriteAll(reportsDir, ReportWriter.RenderStandard(generator), details);
        var pack = new ContextPack(generator).Build();
        foreach (var path in pack.Write(Path.Combine(run, "context")))
            details.WriteLine($"Wrote {path}");
        Step($"✓ reports        5 reports + AI context pack (~{pack.TotalTokens} tokens)");

        PrintSummary(graph, run, notes, clock.Elapsed, verbose);

        // Non-zero exit when anything failed, so scripts cannot mistake a partial result for a clean one.
        return graph.Diagnostics.Any(d => d.Severity == nameof(DiagnosticSeverity.Error)) ? 1 : 0;
    }

    private static void PrintSummary(CodeGraph graph, string run, List<string> notes, TimeSpan elapsed, bool verbose)
    {
        var counts = graph.NodeCounts;
        int C(params string[] types) => types.Sum(t => counts.GetValueOrDefault(t));
        var edges = graph.EdgeCounts;

        Console.WriteLine();
        Console.WriteLine("What was found");
        Console.WriteLine($"  backend   {C(NodeTypes.Project)} projects, {C(NodeTypes.Controller)} controllers, {C(NodeTypes.Endpoint)} endpoints");
        if (C(NodeTypes.Table, NodeTypes.View, NodeTypes.StoredProcedure) > 0)
            Console.WriteLine($"  database  {C(NodeTypes.Table)} tables, {C(NodeTypes.View)} views, {C(NodeTypes.StoredProcedure)} procedures; " +
                              $"code reads {edges.GetValueOrDefault(EdgeTypes.Reads)} / writes {edges.GetValueOrDefault(EdgeTypes.Writes)} (incl. procedures)");
        if (C(NodeTypes.FrontendApp) > 0)
            Console.WriteLine($"  frontend  {C(NodeTypes.ClientRoute)} routes, {C(NodeTypes.Component)} components, {C(NodeTypes.ClientService)} services; " +
                              $"{edges.GetValueOrDefault(EdgeTypes.CallsApi)} HTTP calls linked to endpoints");

        // Diagnostics: errors one per line, the rest grouped by code (all of them are in reports/*.md and the JSON files).
        var diagnostics = graph.Diagnostics;
        if (diagnostics.Count > 0)
        {
            Console.WriteLine();
            var errors = diagnostics.Where(d => d.Severity == nameof(DiagnosticSeverity.Error)).ToList();
            var others = diagnostics.Where(d => d.Severity != nameof(DiagnosticSeverity.Error)).ToList();
            Console.WriteLine($"Diagnostics: {errors.Count} errors, {others.Count(d => d.Severity == nameof(DiagnosticSeverity.Warning))} warnings, " +
                              $"{others.Count(d => d.Severity != nameof(DiagnosticSeverity.Warning))} info");
            foreach (var e in errors.Take(verbose ? int.MaxValue : 15))
                Console.WriteLine($"  ✗ {e.Code} {Where(e)}{Short(e.Message, 160)}");
            if (!verbose && errors.Count > 15)
                Console.WriteLine($"  ... {errors.Count - 15} more errors (reports/summary.md)");
            foreach (var group in others.GroupBy(d => (d.Severity, d.Code)).OrderBy(g => g.Key.Severity == nameof(DiagnosticSeverity.Warning) ? 0 : 1)
                         .ThenByDescending(g => g.Count()).ThenBy(g => g.Key.Code, StringComparer.Ordinal))
            {
                var mark = group.Key.Severity == nameof(DiagnosticSeverity.Warning) ? "!" : "i";
                var first = group.First();
                var count = group.Count() > 1 ? $" ×{group.Count()}, e.g." : ":";
                Console.WriteLine($"  {mark} {group.Key.Code}{count} {Short(Essence(first.Message), 140)}");
            }
        }

        if (notes.Count > 0)
        {
            Console.WriteLine();
            foreach (var n in notes)
                Console.WriteLine($"! {n}");
        }

        Console.WriteLine();
        Console.WriteLine($"Done in {elapsed.TotalSeconds:0}s. Results: {run}");
        Console.WriteLine("  Start here:");
        Console.WriteLine($"    {Path.Combine(run, "reports", "summary.md")}   overview for people");
        Console.WriteLine($"    {Path.Combine(run, "context", "index.md")}   context for AI coding agents");
        Console.WriteLine("  Explore:");
        Console.WriteLine("    ./appgraph query screens              ./appgraph query api-calls");
        Console.WriteLine("    ./appgraph report impact <name>       ./appgraph help");
    }

    /// <summary>MSBuild wraps the real problem: "Msbuild failed when processing the file '...' with message: &lt;problem&gt;".</summary>
    private static string Essence(string message)
    {
        const string marker = " with message: ";
        var at = message.IndexOf(marker, StringComparison.Ordinal);
        return at < 0 ? message : message[(at + marker.Length)..];
    }

    private static string Where(GraphDiagnostic d) => d.Location is null ? "" : $"{d.Location}: ";

    private static string Short(string text, int max)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length <= max ? line : line[..(max - 1)] + "…";
    }
}
