using System.Text;
using System.Text.Json;
using AppGraph.Core.Graph;
using AppGraph.Query;

namespace AppGraph.Reports;

/// <summary>One file of the context pack, with its estimated token count.</summary>
public sealed record ContextFile(string Path, string Content, int EstimatedTokens);

/// <summary>Stage 7h: the context pack for AI coding agents (an index and one file per feature).</summary>
public sealed record ContextPackResult(IReadOnlyList<ContextFile> Files)
{
    public int TotalTokens => Files.Sum(f => f.EstimatedTokens);

    /// <summary>Writes the pack under <paramref name="directory"/> (index.md, features/*.md); returns the paths written.</summary>
    public IReadOnlyList<string> Write(string directory)
    {
        var written = new List<string>();
        foreach (var file in Files)
        {
            var path = System.IO.Path.Combine(directory, file.Path);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Content);
            written.Add(path);
        }
        return written;
    }
}

/// <summary>
/// A deterministic token estimate: characters / 3, rounded up. No tokenizer is available offline; for code-like text (paths,
/// identifiers, punctuation) this errs on the high side of typical tokenizers (about 3-4 characters per token).
/// </summary>
public static class TokenEstimate
{
    public static int Of(string text) => (text.Length + 2) / 3;
}

/// <summary>
/// Stage 7h: a compact, deduplicated, one-fact-per-line description of the application for AI coding agents, built from the
/// stored graph (like the reports). Features follow the frontend's first route segment; endpoints no screen reaches are
/// grouped by their controller. The per-feature token budget is a soft target: nothing is ever cut; a feature file over it is
/// flagged in the index, so an agent knows before reading it.
/// </summary>
/// <remarks>
/// Notation (also in the index): <c>&gt;</c> shows / handled by, <c>-&gt;</c> calls, <c>~&gt;</c> calls through an interface or DI
/// binding (a possible run-time target), <c>=&gt;</c> HTTP call to a backend endpoint (<c>=&gt;?</c> when the link is only medium
/// confidence), <c>x&gt;</c> executes a stored procedure, <c>R</c> / <c>W(op)</c> reads / writes a table. Aliases are labels without
/// parameter lists (kept where overloads would collide); frontend names get <c>ui.</c> only where a backend name is the same.
/// </remarks>
public sealed class ContextPack
{
    public const int DefaultFeatureBudget = 2000;

    private readonly ReportGenerator _reports;
    private readonly GraphIndex _index;
    private readonly int _featureBudget;
    private readonly Dictionary<string, string> _aliases = new(StringComparer.Ordinal);

    public ContextPack(ReportGenerator reports, int featureBudget = DefaultFeatureBudget)
    {
        _reports = reports;
        _index = reports.Engine.Index;
        _featureBudget = featureBudget;
        BuildAliases();
    }

    private QueryEngine Engine => _reports.Engine;

    // ================================================================== aliases

    private void BuildAliases()
    {
        static string Strip(string label)
        {
            var paren = label.IndexOf('(');
            return paren > 0 ? label[..paren] : label;
        }

        var nodes = _index.Nodes.Values.ToList();
        var stripped = nodes.ToDictionary(n => n.Id, n => n.Type == NodeTypes.Method ? Strip(_index.Label(n.Id)) : _index.Label(n.Id), StringComparer.Ordinal);
        // Overloads (same name without parameters, on the same side of the stack) keep their parameter lists.
        var overloaded = stripped.GroupBy(kv => (GraphIndex.IsFrontend(kv.Key), kv.Value)).Where(g => g.Count() > 1)
            .SelectMany(g => g.Select(kv => kv.Key)).ToHashSet(StringComparer.Ordinal);
        var backendNames = stripped.Where(kv => !GraphIndex.IsFrontend(kv.Key)).Select(kv => FirstPart(kv.Value)).ToHashSet(StringComparer.Ordinal);

        foreach (var n in nodes)
        {
            var alias = overloaded.Contains(n.Id) ? _index.Label(n.Id) : stripped[n.Id];
            // Frontend code names that collide with a backend name (ProductService on both sides) are prefixed.
            if (GraphIndex.IsFrontend(n.Id) && n.Type is not NodeTypes.ClientRoute and not NodeTypes.FrontendApp && backendNames.Contains(FirstPart(alias)))
                alias = "ui." + alias;
            _aliases[n.Id] = alias;
        }

        static string FirstPart(string label) => label.Split('.')[0];
    }

    private string A(string id) => _aliases.TryGetValue(id, out var a) ? a : _index.Label(id);

    // ================================================================== chains

    /// <summary>A path as one line in the pack's notation, interface hops folded into <c>~&gt;</c>.</summary>
    private string Chain(string start, IReadOnlyList<PathStep> steps, string? httpConfidence = null)
    {
        var tokens = new List<(string Separator, string Text)> { ("", A(steps.Count > 0 ? steps[0].FromId : start)) };
        foreach (var s in steps)
        {
            switch (s.EdgeType)
            {
                case EdgeTypes.Contains when s.Direction == StepDirection.Forward:
                    tokens[^1] = (tokens[^1].Separator, A(s.ToId)); // component -> its member: Component.member
                    break;
                case EdgeTypes.Implements or EdgeTypes.Overrides when s.Direction == StepDirection.Reverse:
                    tokens[^1] = (" ~> ", A(s.ToId)); // the call reaches an implementation of what it names
                    break;
                case EdgeTypes.Exposes when s.Direction == StepDirection.Reverse:
                    tokens.Add((" > ", A(s.ToId)));
                    break;
                case EdgeTypes.RoutesTo:
                    tokens.Add((" > ", A(s.ToId)));
                    break;
                case EdgeTypes.Renders:
                    tokens.Add((" > ", A(s.ToId)));
                    break;
                case EdgeTypes.CallsApi:
                    tokens.Add((httpConfidence == Confidence.Medium ? " =>? " : " => ", A(s.ToId)));
                    break;
                case EdgeTypes.Executes:
                    tokens.Add((" x> ", A(s.ToId)));
                    break;
                case EdgeTypes.Reads:
                    tokens.Add((" R ", A(s.ToId)));
                    break;
                case EdgeTypes.Writes:
                    tokens.Add(($" W({WriteOperation(s)}) ", A(s.ToId)));
                    break;
                default:
                    tokens.Add((s.Direction == StepDirection.Forward ? " -> " : " <- ", A(s.ToId)));
                    break;
            }
        }
        return string.Concat(tokens.Select(t => t.Separator + t.Text));
    }

    private string WriteOperation(PathStep s)
    {
        var edge = _index.Out(s.FromId, EdgeTypes.Writes).FirstOrDefault(e => e.TargetId == s.ToId);
        return edge?.Key.Split(':')[0] is { Length: > 0 } op ? op : "?";
    }

    // ================================================================== build

    public ContextPackResult Build()
    {
        var frontend = _reports.Frontend();
        var api = _reports.Api();
        var header = _reports.Header;

        // Features: first route segment; then backend-only endpoint groups.
        var routes = _index.Nodes.Values.Where(n => n.Type == NodeTypes.ClientRoute).OrderBy(n => _index.Label(n.Id), StringComparer.Ordinal).ToList();
        var features = routes.GroupBy(r => FeatureOf(_index.Label(r.Id))).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => FrontendFeature(g.Key, g.ToList())).ToList();
        var reached = features.SelectMany(f => f.Endpoints).Select(e => "endpoint:" + e).ToHashSet(StringComparer.Ordinal);
        var apiOnly = api.Endpoints.Where(e => !reached.Contains(e.Id))
            .GroupBy(e => "api-" + OwnerFeature(e.Owner)).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => BackendFeature(g.Key, g.Select(e => e.Id).Distinct().ToList())).ToList();
        var all = features.Concat(apiOnly).ToList();

        var files = all.Select(f => Render(f)).ToList();
        files.Insert(0, Index(header, frontend, api, all, files));
        return new ContextPackResult(files);
    }

    private sealed record Feature(string Name, List<string> Routes, List<string> Endpoints, Dictionary<string, List<string>> Sections, HashSet<string> Mentioned);

    private static string FeatureOf(string routeLabel)
    {
        var segment = routeLabel.TrimStart('/').Split('/', '#')[0];
        return segment is "" or "**" ? "root" : segment.StartsWith(':') ? "root" : segment;
    }

    private static string OwnerFeature(string? owner)
    {
        if (owner is null)
            return "other";
        var name = owner.EndsWith("Controller", StringComparison.Ordinal) ? owner[..^"Controller".Length] : owner;
        return name.ToLowerInvariant();
    }

    private Feature FrontendFeature(string name, List<GraphNode> routes)
    {
        var sections = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        List<string> S(string key) => sections.TryGetValue(key, out var l) ? l : sections[key] = [];
        var mentioned = new HashSet<string>(StringComparer.Ordinal);
        var endpoints = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var r in routes)
        {
            mentioned.Add(r.Id);
            var shows = _index.Out(r.Id, EdgeTypes.RoutesTo).Select(e => (e.Key == "redirect" ? ">> " : e.Key == "lazy" ? "> lazy " : "> ") + A(e.TargetId)).ToList();
            var meta = Meta(r);
            if (shows.Count == 0 && Str(meta, "loadChildren") is { } lc)
                shows.Add("> lazy children " + lc[(lc.IndexOf('#') + 1)..]);
            var guards = _index.Out(r.Id, EdgeTypes.Uses).Select(e => $"{e.Key} {A(e.TargetId)}").ToList();
            S("screens").Add($"{A(r.Id)} {string.Join(" ", shows)}{(guards.Count > 0 ? " [" + string.Join(", ", guards) + "]" : "")}".TrimEnd());
            foreach (var e in _index.Out(r.Id, EdgeTypes.RoutesTo).Where(e => e.Key != "redirect"))
                mentioned.Add(e.TargetId);

            var screen = Engine.ScreenPaths(r.Id);
            foreach (var p in screen.ApiPaths)
            {
                S("flows").Add(Chain(r.Id, p.Steps, p.Confidence));
                endpoints.Add(p.EndpointId);
                foreach (var step in p.Steps)
                    mentioned.Add(step.ToId);
            }
        }

        foreach (var endpoint in endpoints)
            S("api").AddRange(EndpointLines(endpoint, mentioned));

        // Components shown on these screens (and those they render).
        var components = new SortedSet<string>(mentioned.Where(_index.IsDisplayed), StringComparer.Ordinal);
        var queue = new Queue<string>(components);
        while (queue.Count > 0)
        {
            foreach (var e in _index.Out(queue.Dequeue(), EdgeTypes.Renders))
            {
                if (components.Add(e.TargetId))
                    queue.Enqueue(e.TargetId);
            }
        }
        foreach (var c in components)
        {
            mentioned.Add(c);
            S("components").Add(ComponentLine(c));
        }

        S("issues").AddRange(Issues(mentioned));
        S("locations").AddRange(Locations(mentioned));
        return new Feature(name, routes.Select(r => r.Id).ToList(), endpoints.Select(e => e["endpoint:".Length..]).ToList(), sections, mentioned);
    }

    private Feature BackendFeature(string name, List<string> endpointReportIds)
    {
        var sections = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var mentioned = new HashSet<string>(StringComparer.Ordinal);
        var lines = new List<string>();
        foreach (var id in endpointReportIds)
        {
            lines.AddRange(EndpointLines(id, mentioned));
            // Called by frontend code that no screen reaches (e.g. a service method nothing calls yet).
            var callers = _index.In(id, EdgeTypes.CallsApi).Select(e => (e.Confidence == Confidence.Medium ? "=>? " : "=> ") + A(e.SourceId)).ToList();
            foreach (var caller in _index.In(id, EdgeTypes.CallsApi))
                mentioned.Add(caller.SourceId);
            if (callers.Count > 0)
                lines.Add($"{A(id)} <{string.Join(", ", callers)} (no screen reaches the caller)");
        }
        sections["api"] = lines;
        sections["issues"] = Issues(mentioned).ToList();
        sections["locations"] = Locations(mentioned).ToList();
        return new Feature(name, [], endpointReportIds.Select(e => e["endpoint:".Length..]).ToList(), sections, mentioned);
    }

    /// <summary>An endpoint down the backend: data paths to tables when there are any, else handler and the services/repositories it reaches.</summary>
    private IEnumerable<string> EndpointLines(string endpointId, HashSet<string> mentioned)
    {
        mentioned.Add(endpointId);
        var flows = Engine.FlowPaths(endpointId);
        if (flows.Paths.Count > 0)
        {
            // Paths that share everything but their last table are one line: "... R dbo.A, dbo.B".
            var merged = new List<(string Prefix, List<string> Tables)>();
            foreach (var p in flows.Paths)
            {
                foreach (var s in p.Steps)
                    mentioned.Add(s.ToId);
                var full = Chain(endpointId, p.Steps);
                var table = A(p.Steps[^1].ToId);
                var prefix = full.EndsWith(" " + table, StringComparison.Ordinal) ? full[..^(table.Length + 1)] : full;
                var group = merged.FindIndex(m => m.Prefix == prefix);
                if (group < 0)
                    merged.Add((prefix, [table]));
                else if (!merged[group].Tables.Contains(table))
                    merged[group].Tables.Add(table);
            }
            foreach (var (prefix, tables) in merged)
                yield return $"{prefix} {string.Join(", ", tables)}";
            yield break;
        }

        var handlers = _index.In(endpointId, EdgeTypes.Exposes).ToList();
        if (handlers.Count == 0)
        {
            yield return $"{A(endpointId)} (no handler)";
            yield break;
        }
        foreach (var h in handlers)
        {
            mentioned.Add(h.SourceId);
            var lambda = h.MetadataJson.Contains("\"handlerKind\":\"Lambda\"", StringComparison.Ordinal);
            if (lambda)
            {
                yield return $"{A(endpointId)} > lambda in {A(h.SourceId)} (not traced)";
                continue;
            }
            var reached = Engine.Callees(h.SourceId).Hits.Select(x => _index.ContainingTypeOf(x.NodeId)).OfType<string>()
                .Where(t => _index.Is(t, NodeTypes.Service, NodeTypes.Repository)).Distinct().Order(StringComparer.Ordinal).ToList();
            yield return $"{A(endpointId)} > {A(h.SourceId)}{(reached.Count > 0 ? " ~> " + string.Join(", ", reached.Select(A)) : "")}";
        }
    }

    private string ComponentLine(string id)
    {
        var node = _index.Node(id);
        var meta = Meta(node);
        var parts = new List<string> { $"{A(id)} {(node.Type == NodeTypes.Pipe ? "| " + Str(meta, "pipeName") : "<" + Str(meta, "selector") + ">")}" };
        var members = _index.Out(id, EdgeTypes.Contains).Select(e => _index.Node(e.TargetId)).ToList();
        var inputs = members.Where(m => IsInput(Meta(m))).Select(m => m.Name).ToList();
        var outputs = members.Where(m => IsOutput(Meta(m))).Select(m => m.Name).ToList();
        if (inputs.Count > 0) parts.Add("in: " + string.Join(", ", inputs));
        if (outputs.Count > 0) parts.Add("out: " + string.Join(", ", outputs));
        var renders = _index.Out(id, EdgeTypes.Renders).Select(e => A(e.TargetId)).ToList();
        if (renders.Count > 0) parts.Add("renders " + string.Join(", ", renders));
        var injects = _index.Out(id, EdgeTypes.Injects).Select(e => A(e.TargetId)).ToList();
        if (injects.Count > 0) parts.Add("injects " + string.Join(", ", injects));
        return string.Join("; ", parts);

        static bool IsInput(JsonElement m) => Strs(m, "decorators").Contains("Input") || Str(m, "signal") is "input" or "input.required" or "model" or "model.required";
        static bool IsOutput(JsonElement m) => Strs(m, "decorators").Contains("Output") || Str(m, "signal") is "output";
    }

    /// <summary>Warnings and errors located in the files of the nodes a feature mentions (both stacks).</summary>
    private IEnumerable<string> Issues(HashSet<string> mentioned)
    {
        var files = mentioned.Where(_index.Contains).Select(id => _index.Node(id).File).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return _index.Graph.Diagnostics
            .Where(d => d.Severity is "Warning" or "Error" && d.Location is { } loc && files.Contains(loc[..loc.LastIndexOf(':')]))
            .Select(d => $"{d.Severity[0]} {d.Code} {d.Location}: {d.Message}")
            .Distinct().Order(StringComparer.Ordinal);
    }

    private IEnumerable<string> Locations(HashSet<string> mentioned)
        => mentioned.Where(_index.Contains).Select(_index.Node)
            .Where(n => n.File is not null && n.Type is not NodeTypes.FrontendApp and not NodeTypes.Project)
            .Select(n => $"{A(n.Id)} {(GraphIndex.IsFrontend(n.Id) ? "ui:" : "")}{n.File}{(n.Line is { } l ? ":" + l : "")}")
            .Distinct().Order(StringComparer.Ordinal);

    // ================================================================== rendering

    private static readonly string[] SectionOrder = ["screens", "flows", "api", "issues", "components", "locations"];

    /// <summary>A feature file: every section in priority order, complete (the budget never cuts content).</summary>
    private static ContextFile Render(Feature f)
    {
        var text = new StringBuilder();
        text.Append("# ").Append(f.Name).Append('\n');
        foreach (var section in SectionOrder)
        {
            if (!f.Sections.TryGetValue(section, out var lines) || lines.Count == 0)
                continue;
            text.Append(section).Append(":\n");
            foreach (var line in lines)
                text.Append(line).Append('\n');
        }
        var content = text.ToString();
        return new ContextFile($"features/{f.Name}.md", content, TokenEstimate.Of(content));
    }

    private ContextFile Index(ScanHeader h, FrontendReport frontend, ApiReport api, List<Feature> features, List<ContextFile> files)
    {
        var t = new StringBuilder();
        var solution = h.SolutionPath;
        var app = frontend.Apps.FirstOrDefault();
        t.Append($"# AppGraph context: {System.IO.Path.GetFileNameWithoutExtension(solution)}\n");
        t.Append($"scan {h.ScanId} {h.StartedAt[..Math.Min(10, h.StartedAt.Length)]} | sln {solution} | ui {frontend.FrontendPath ?? "-"}{(frontend.Configuration is { } c ? $" ({c})" : "")} | db {h.DatabaseName ?? "-"}\n");
        t.Append("read: this index, then only the feature files your task touches. Paths: ui: = frontend workspace, else solution-relative.\n");
        t.Append("legend: > shows/handled by | -> calls | ~> via interface/DI (possible target) | => HTTP to endpoint (=>? medium confidence) | >> redirect | x> executes proc | R/W(op) reads/writes table | ui. = frontend name where a backend name is the same\n");

        int Count(params string[] types) => _index.Nodes.Values.Count(n => types.Contains(n.Type));
        var backendProjects = _index.Nodes.Values.Where(n => n.Type == NodeTypes.Project).Select(n => n.Name).Order(StringComparer.Ordinal).ToList();
        t.Append($"stack: ui {(app is null ? "-" : $"{app.Name} (Angular {app.Angular})")}: {Count(NodeTypes.ClientRoute)} routes, {Count(NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe)} components, {Count(NodeTypes.ClientService)} services | ");
        t.Append($"api: {backendProjects.Count} projects ({string.Join(", ", backendProjects)}), {Count(NodeTypes.Endpoint)} endpoints, {Count(NodeTypes.Controller)} controllers | ");
        t.Append($"db: {Count(NodeTypes.Table)} tables, {Count(NodeTypes.View)} views, {Count(NodeTypes.StoredProcedure)} procs\n");

        t.Append("features (file ~tokens: routes | endpoints):\n");
        foreach (var f in features)
        {
            var file = files.First(x => x.Path == $"features/{f.Name}.md");
            var routes = string.Join(",", f.Routes.Select(A));
            var over = file.EstimatedTokens > _featureBudget ? $" (over {_featureBudget}: large, complete)" : "";
            t.Append($"{file.Path} ~{file.EstimatedTokens}{over}: {(routes.Length > 0 ? routes : "-")} | {(f.Endpoints.Count > 0 ? string.Join(", ", f.Endpoints) : "-")}\n");
        }

        var unlinked = frontend.HttpCalls.Where(c => c.Status != "Linked").Select(c => $"{c.Status} {c.Method ?? "?"} {c.Url} from {c.Caller}").ToList();
        if (unlinked.Count > 0)
            t.Append("http not linked: ").Append(string.Join("; ", unlinked)).Append('\n');
        if (frontend.UnusedEndpoints.Count > 0)
            t.Append("endpoints no frontend calls: ").Append(string.Join(", ", frontend.UnusedEndpoints)).Append('\n');
        var errors = _index.Graph.Diagnostics.Count(d => d.Severity == "Error");
        var warnings = _index.Graph.Diagnostics.Count(d => d.Severity == "Warning");
        t.Append($"diagnostics: {errors} errors, {warnings} warnings (feature files list those in their files; reports/*.md list all)\n");

        // The budget line counts itself: estimate the index with the line in place (its numbers barely change its length).
        var total = files.Sum(f => f.EstimatedTokens);
        var body = t.ToString();
        string Budget(int index) => $"budget: index ~{index}, features ~{total}, all ~{index + total} tokens (estimate: characters/3); per feature target {_featureBudget} (soft: nothing is cut)\n";
        var indexTokens = TokenEstimate.Of(body + Budget(0));
        indexTokens = TokenEstimate.Of(body + Budget(indexTokens));
        body += Budget(indexTokens);
        return new ContextFile("index.md", body, TokenEstimate.Of(body));
    }

    // ================================================================== metadata helpers

    private static JsonElement Meta(GraphNode n)
    {
        using var doc = JsonDocument.Parse(n.MetadataJson);
        return doc.RootElement.Clone();
    }

    private static string? Str(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static List<string> Strs(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList() : [];
}
