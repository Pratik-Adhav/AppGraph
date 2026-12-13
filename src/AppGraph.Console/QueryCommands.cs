using AppGraph.Core.Graph;
using AppGraph.Query;

namespace AppGraph.ConsoleHost;

/// <summary>
/// <c>appgraph query &lt;command&gt; &lt;name or ID&gt; [--depth N] [--type NodeType] [--pick N] [--scan ID]</c>, against the
/// latest scan (or --scan) in out/appgraph.db. Names are resolved with fuzzy lookup; ambiguous names list the candidates.
/// </summary>
internal static class QueryCommands
{
    private static readonly string[] TypeNodes = [NodeTypes.Class, NodeTypes.Interface, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository];

    private sealed record Command(string Name, string Help, string[] Accepts);

    private static readonly Command[] Commands =
    [
        new("find", "list nodes matching a name", []),
        new("callers", "who calls this method / executes this procedure", [NodeTypes.Method, NodeTypes.StoredProcedure, NodeTypes.Function]),
        new("callees", "what this method calls (incl. possible implementations)", [NodeTypes.Method, NodeTypes.StoredProcedure, NodeTypes.Function]),
        new("dependents", "types that use / inherit / implement this type", TypeNodes),
        new("interfaces", "interfaces this type implements (incl. inherited)", TypeNodes),
        new("exposing", "controllers / handlers exposing this endpoint", [NodeTypes.Endpoint]),
        new("services", "services used by this controller", [NodeTypes.Controller]),
        new("tables", "tables/views touched by this repository (or any type)", TypeNodes),
        new("procedures", "stored procedures executed by this method", [NodeTypes.Method]),
        new("affecting", "stored procedures that write this table / column", [NodeTypes.Table, NodeTypes.View, NodeTypes.Column]),
        new("paths", "flows: [route -> component -> service ->] endpoint -> controller -> service -> repository -> procedure -> table",
            [NodeTypes.Endpoint, NodeTypes.ClientRoute, NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe, NodeTypes.Method]),
        new("impact", "what may be affected if this node changes (frontend screens included)", []),
        new("screens", "screens (frontend routes) a change of this node may affect", []),
        new("api-calls", "backend endpoints this route / component / frontend method calls", [NodeTypes.ClientRoute, NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe, NodeTypes.Method]),
        new("unused-endpoints", "backend endpoints no frontend code calls (no target)", []),
    ];

    public static int Run(string[] args, string databasePath)
    {
        if (args.Length == 0 || args[0] is "help" or "--help")
            return Usage();

        var command = Commands.FirstOrDefault(c => c.Name == args[0]);
        if (command is null)
        {
            Console.Error.WriteLine($"Unknown query command '{args[0]}'.");
            return Usage();
        }

        var options = Options(args.Skip(1).ToArray(), out var target);
        if (string.IsNullOrWhiteSpace(target) && command.Name != "unused-endpoints")
        {
            Console.Error.WriteLine($"'{command.Name}' needs a node name or ID.");
            return 2;
        }
        if (!File.Exists(databasePath))
        {
            Console.Error.WriteLine($"No graph database at {databasePath}; run a scan first (appgraph scan).");
            return 2;
        }

        var engine = QueryEngine.Load(databasePath, options.TryGetValue("scan", out var scan) ? long.Parse(scan) : null);
        if (command.Name == "unused-endpoints")
            return PrintUnused(engine);
        var accepts = options.TryGetValue("type", out var type) ? [type] : command.Accepts;
        var lookup = engine.Lookup.Resolve(target, accepts);

        if (command.Name == "find")
        {
            PrintCandidates(lookup.Candidates);
            return lookup.Candidates.Count == 0 ? 1 : 0;
        }

        var id = Choose(lookup, target, options.GetValueOrDefault("pick"));
        if (id is null)
            return 2;

        var depth = options.TryGetValue("depth", out var d) ? int.Parse(d) : (int?)null;
        Console.WriteLine($"{command.Name} of {engine.Index.Label(id)}  [{engine.Index.Node(id).Type}] {id}");
        Console.WriteLine();
        switch (command.Name)
        {
            case "callers": Print(engine, engine.Callers(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "callees": Print(engine, engine.Callees(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "dependents": Print(engine, engine.DependentTypes(id, depth ?? 1)); break;
            case "interfaces": Print(engine, engine.InterfacesOf(id)); break;
            case "exposing": Print(engine, engine.ControllersExposing(id)); break;
            case "services": Print(engine, engine.ServicesUsedBy(id)); break;
            case "tables": Print(engine, engine.TablesTouchedBy(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "procedures": Print(engine, engine.ProceduresExecutedBy(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "affecting": Print(engine, engine.ProceduresAffecting(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "paths" when engine.Index.Is(id, NodeTypes.Endpoint): PrintPaths(engine, engine.FlowPaths(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "paths": PrintScreenPaths(engine, engine.ScreenPaths(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "impact": PrintImpact(engine, engine.Impact(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "screens": Print(engine, engine.Screens(id, depth ?? QueryEngine.DefaultDepth)); break;
            case "api-calls": Print(engine, engine.ApiCalls(id, depth ?? QueryEngine.DefaultDepth)); break;
        }
        return 0;
    }

    private static int Usage()
    {
        Console.WriteLine("Usage: appgraph query <command> <name or ID> [--depth N] [--type NodeType] [--pick N] [--scan ID]");
        foreach (var c in Commands)
            Console.WriteLine($"  {c.Name,-11} {c.Help}");
        return 2;
    }

    internal static Dictionary<string, string> Options(string[] args, out string target)
    {
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var words = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal) && i + 1 < args.Length)
                options[args[i][2..]] = args[++i];
            else
                words.Add(args[i]);
        }
        target = string.Join(' ', words);
        return options;
    }

    internal static string? Choose(LookupResult lookup, string target, string? pick)
    {
        if (lookup.IsUnique)
            return lookup.NodeId;
        if (lookup.Candidates.Count == 0)
        {
            Console.Error.WriteLine($"No node matches '{target}'. Try: appgraph query find <part of the name>");
            return null;
        }
        if (pick is not null && int.TryParse(pick, out var n) && n >= 1 && n <= lookup.Candidates.Count)
            return lookup.Candidates[n - 1].NodeId;

        Console.WriteLine($"'{target}' is ambiguous ({lookup.Candidates[0].Match} match):");
        PrintCandidates(lookup.Candidates);
        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Re-run with --pick N or with the full node ID.");
            return null;
        }
        Console.Write($"Choose 1-{lookup.Candidates.Count}: ");
        return int.TryParse(Console.ReadLine(), out var choice) && choice >= 1 && choice <= lookup.Candidates.Count
            ? lookup.Candidates[choice - 1].NodeId
            : null;
    }

    private static void PrintCandidates(IReadOnlyList<LookupCandidate> candidates)
    {
        for (var i = 0; i < candidates.Count; i++)
            Console.WriteLine($"  {i + 1,2}. [{candidates[i].NodeType}] {candidates[i].Label}   {candidates[i].NodeId}");
    }

    private static void Print(QueryEngine engine, QueryResult result)
    {
        if (result.Hits.Count == 0)
            Console.WriteLine("  (none)");
        foreach (var hit in result.Hits)
        {
            var flags = hit.Flags == ResultFlags.None ? "" : $"  <{hit.Flags}>";
            var details = hit.Details.Count == 0 ? "" : $"  ({string.Join("; ", hit.Details)})";
            Console.WriteLine($"  {hit.Depth}  [{hit.NodeType}] {hit.Label}{flags}{details}");
            Console.WriteLine($"       {Path(engine, result.Start[0], hit.Path)}");
        }
        foreach (var cycle in result.Cycles)
            Console.WriteLine($"  cycle: {string.Join(" -> ", cycle.NodeIds.Select(engine.Index.Label))}");
        if (result.Truncated)
            Console.WriteLine("  (depth limit reached: results may be incomplete; use --depth)");
    }

    private static int PrintUnused(QueryEngine engine)
    {
        var unused = engine.UnusedEndpoints(out var hasFrontend);
        if (!hasFrontend)
        {
            Console.WriteLine("This scan has no frontend: every endpoint is uncalled by frontend code. Set FrontendPath and scan again.");
            return 1;
        }
        Console.WriteLine($"Backend endpoints no frontend code calls ({unused.Count}):");
        foreach (var id in unused)
            Console.WriteLine($"  {engine.Index.Label(id)}");
        Console.WriteLine("  (fetch() calls and URLs not statically known are not linked: see the frontend report)");
        return 0;
    }

    private static void PrintScreenPaths(QueryEngine engine, ScreenPathsResult result)
    {
        if (result.ApiPaths.Count == 0)
            Console.WriteLine("  (reaches no backend endpoint)");
        foreach (var api in result.ApiPaths)
        {
            Console.WriteLine($"  {engine.Index.Label(api.EndpointId)}  <CALLS_API {api.Confidence}>");
            Console.WriteLine($"       {Path(engine, result.StartId, api.Steps, withRoles: true)}");
            var data = result.DataPaths.FirstOrDefault(d => d.EndpointId == api.EndpointId);
            foreach (var flow in data?.Paths ?? [])
                Console.WriteLine($"         -> {engine.Index.Label(flow.TableId)} {flow.Access}");
        }
        foreach (var cycle in result.Cycles)
            Console.WriteLine($"  cycle: {string.Join(" -> ", cycle.NodeIds.Select(engine.Index.Label))}");
        if (result.Truncated)
            Console.WriteLine("  (depth/path limit reached)");
    }

    private static void PrintPaths(QueryEngine engine, FlowPathsResult result)
    {
        if (result.Paths.Count == 0)
            Console.WriteLine("  (no data flows)");
        foreach (var path in result.Paths)
        {
            Console.WriteLine($"  {engine.Index.Label(path.TableId)}  {path.Access}{(path.Flags == ResultFlags.None ? "" : $"  <{path.Flags}>")}");
            Console.WriteLine($"       {Path(engine, result.EndpointId, path.Steps, withRoles: true)}");
        }
        foreach (var cycle in result.Cycles)
            Console.WriteLine($"  cycle: {string.Join(" -> ", cycle.NodeIds.Select(engine.Index.Label))}");
        if (result.Truncated)
            Console.WriteLine("  (depth/path limit reached)");
    }

    private static void PrintImpact(QueryEngine engine, ImpactResult impact)
    {
        foreach (var (type, hits) in impact.Groups)
        {
            Console.WriteLine($"{type} ({hits.Count})");
            foreach (var hit in hits)
            {
                var flags = hit.Flags == ResultFlags.None ? "" : $"  <{hit.Flags}>";
                Console.WriteLine($"  {hit.Label}{flags}");
                Console.WriteLine($"       {Path(engine, impact.Traversal.Start[0], hit.Path)}");
            }
        }
        if (impact.Unanalyzable.Count > 0)
        {
            Console.WriteLine($"Unknown (SQL not fully analyzable, e.g. dynamic SQL; review by hand) ({impact.Unanalyzable.Count})");
            foreach (var id in impact.Unanalyzable)
                Console.WriteLine($"  {engine.Index.Label(id)}");
        }
        foreach (var cycle in impact.Traversal.Cycles)
            Console.WriteLine($"cycle: {string.Join(" -> ", cycle.NodeIds.Select(engine.Index.Label))}");
        if (impact.Traversal.Truncated)
            Console.WriteLine("(depth limit reached: results may be incomplete; use --depth)");
    }

    /// <summary>A -CALLS-> B =IMPLEMENTS=> C ... ("&lt;-" when the edge was walked backwards).</summary>
    private static string Path(QueryEngine engine, string start, IReadOnlyList<PathStep> steps, bool withRoles = false)
    {
        string Show(string id)
        {
            var label = engine.Index.Label(id);
            if (!withRoles)
                return label;
            var node = engine.Index.Node(id);
            var role = node.Type == NodeTypes.Method && engine.Index.ContainingTypeOf(id) is { } t ? engine.Index.Node(t).Type : node.Type;
            return $"[{role}] {label}";
        }

        var text = new System.Text.StringBuilder(Show(steps.Count > 0 ? steps[0].FromId : start));
        foreach (var s in steps)
            text.Append(s.Direction == StepDirection.Forward ? $" -{s.EdgeType}-> " : $" <-{s.EdgeType}- ").Append(Show(s.ToId));
        return text.ToString();
    }
}
