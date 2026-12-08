using AppGraph.Query;
using AppGraph.Reports;

namespace AppGraph.ConsoleHost;

/// <summary>
/// <c>appgraph report [all|summary|dependencies|api|database] [--scan ID]</c> and
/// <c>appgraph report impact &lt;name or ID&gt; [--depth N] [--type NodeType] [--pick N] [--scan ID]</c>.
/// Reports are written as Markdown + JSON to out/reports.
/// </summary>
internal static class ReportCommands
{
    public static int Run(string[] args, string databasePath, string outputDirectory)
    {
        var options = QueryCommands.Options(args.Skip(1).ToArray(), out var target);
        var which = args.Length == 0 ? "all" : args[0];
        if (which is not ("all" or "summary" or "dependencies" or "api" or "database" or "frontend" or "context" or "impact"))
        {
            Console.Error.WriteLine("Usage: appgraph report [all|summary|dependencies|api|database|frontend|context] [--scan ID]");
            Console.Error.WriteLine("       appgraph report impact <name or ID> [--depth N] [--type NodeType] [--pick N] [--scan ID]");
            return 2;
        }
        if (!File.Exists(databasePath))
        {
            Console.Error.WriteLine($"No graph database at {databasePath}; run a scan first (appgraph scan).");
            return 2;
        }

        var generator = ReportGenerator.Load(databasePath, options.TryGetValue("scan", out var scan) ? long.Parse(scan) : null);
        var reports = new List<RenderedReport>();
        switch (which)
        {
            case "all": reports.AddRange(ReportWriter.RenderStandard(generator)); break;
            case "summary": reports.Add(ReportWriter.Render(generator.Summary())); break;
            case "dependencies": reports.Add(ReportWriter.Render(generator.Dependencies())); break;
            case "api": reports.Add(ReportWriter.Render(generator.Api())); break;
            case "database": reports.Add(ReportWriter.Render(generator.Database())); break;
            case "frontend": reports.Add(ReportWriter.Render(generator.Frontend())); break;
            case "context":
                // The agent context pack goes next to the reports' folder: <run>/context.
                var pack = new ContextPack(generator).Build();
                foreach (var path in pack.Write(Path.Combine(Path.GetDirectoryName(outputDirectory)!, "context")))
                    Console.WriteLine($"Wrote {path}");
                Console.WriteLine($"Context pack: ~{pack.TotalTokens} tokens (estimate)");
                return 0;
            case "impact":
                if (string.IsNullOrWhiteSpace(target))
                {
                    Console.Error.WriteLine("'report impact' needs a node name or ID.");
                    return 2;
                }
                var types = options.TryGetValue("type", out var type) ? new[] { type } : null;
                var id = QueryCommands.Choose(generator.Engine.Lookup.Resolve(target, types), target, options.GetValueOrDefault("pick"));
                if (id is null)
                    return 2;
                reports.Add(ReportWriter.Render(generator.Impact(id, options.TryGetValue("depth", out var d) ? int.Parse(d) : QueryEngine.DefaultDepth)));
                break;
        }

        WriteAll(outputDirectory, reports);
        return 0;
    }

    public static void WriteAll(string directory, IEnumerable<RenderedReport> reports, TextWriter? log = null)
    {
        log ??= Console.Out;
        foreach (var report in reports)
        {
            foreach (var path in ReportWriter.Write(directory, report))
                log.WriteLine($"Wrote {path}");
        }
    }
}
