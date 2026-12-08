using AppGraph.Core.Graph;
using AppGraph.Graph;

namespace AppGraph.Query;

/// <summary>
/// Layer 5: queries over one scan's graph, evaluated in memory.
/// </summary>
/// <remarks>
/// <para><b>Why in memory, not recursive CTEs.</b> The graph of a scan is loaded once (a primary-key range read on scan_id) into
/// <see cref="GraphIndex"/>. Traversals then mix edge directions (callers walk CALLS backwards but IMPLEMENTS forwards), give
/// dispatch hops zero cost (so "direct callers" of an implementation include callers of its interface method), detect and
/// report cycles, and keep an explanation path per result. SQLite's recursive CTEs can only dedupe whole rows, so they keep
/// revisiting cycles until the depth limit and need string-built paths; in memory each node is settled exactly once at its
/// shortest depth (0-1 BFS), back-edges become reported cycles, and paths come from parent pointers.</para>
/// <para><b>Interface/virtual dispatch</b> is never guessed. A CALLS edge targets the bound member; its possible runtime
/// targets are the members that IMPLEMENT or OVERRIDE it, restricted to types that are subtypes of the call's receiver type
/// (recorded by Layer 2c), and are flagged <see cref="ResultFlags.ViaImplementation"/>. Callers of an implementation include
/// callers of the interface member whose receiver type admits it, flagged <see cref="ResultFlags.ViaInterface"/>.</para>
/// </remarks>
public sealed class QueryEngine
{
    public const int DefaultDepth = 10;

    public QueryEngine(CodeGraph graph)
    {
        Index = new GraphIndex(graph);
        Lookup = new NodeLookup(Index);
    }

    public GraphIndex Index { get; }

    public NodeLookup Lookup { get; }

    /// <summary>Loads a scan (default: the latest) from a graph database.</summary>
    public static QueryEngine Load(string databasePath, long? scanId = null)
    {
        using var store = GraphStore.Open(databasePath);
        var id = scanId ?? store.LatestScan()?.Id ?? throw new InvalidOperationException($"'{databasePath}' contains no scans.");
        return new QueryEngine(store.ReadScan(id));
    }

    // ================================================================== traversal core

    /// <summary>One expansion: the hop(s) to the next node.</summary>
    /// <param name="Cost">0 for dispatch/containment hops, 1 for counted hops.</param>
    /// <param name="Hit">Whether arriving here makes the node a result.</param>
    /// <param name="Terminal">Report the node but do not expand it further.</param>
    /// <param name="Detail">How the node was reached (aggregated over every arrival).</param>
    private sealed record Expansion(IReadOnlyList<PathStep> Steps, string Next, int Cost, bool Hit, bool Terminal = false, string? Detail = null);

    private sealed record Visit(string Node, int Depth, IReadOnlyList<PathStep> Path, ResultFlags Flags, bool Hit, bool Terminal, string? Detail);

    private QueryResult Traverse(string query, IReadOnlyList<string> start, Func<string, IEnumerable<Expansion>> expand, int maxDepth)
    {
        var settled = new Dictionary<string, Visit>(StringComparer.Ordinal);
        var details = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var cycles = new SortedDictionary<string, QueryCycle>(StringComparer.Ordinal);
        var truncated = false;
        var deque = new LinkedList<Visit>();
        foreach (var s in start)
            deque.AddLast(new Visit(s, 0, [], ResultFlags.None, false, false, null));

        while (deque.Count > 0)
        {
            var visit = deque.First!.Value;
            deque.RemoveFirst();

            if (visit.Hit && visit.Detail is not null)
                Details(details, visit.Node).Add(visit.Detail);
            if (settled.TryGetValue(visit.Node, out var existing))
            {
                if (visit.Hit && !existing.Hit && existing.Depth == visit.Depth)
                    settled[visit.Node] = visit with { Path = existing.Path.Count <= visit.Path.Count ? visit.Path : existing.Path };
                continue;
            }
            settled[visit.Node] = visit;
            if (visit.Terminal)
                continue;

            var onPath = PathNodes(start, visit);
            foreach (var x in expand(visit.Node))
            {
                var depth = visit.Depth + x.Cost;
                if (onPath.Contains(x.Next))
                {
                    RecordCycle(cycles, visit, x);
                    continue;
                }
                if (depth > maxDepth)
                {
                    truncated = true;
                    continue;
                }
                var flags = visit.Flags | x.Steps.Aggregate(ResultFlags.None, (f, s) => f | s.Flag);
                var next = new Visit(x.Next, depth, [.. visit.Path, .. x.Steps], flags, x.Hit, x.Terminal, x.Detail);
                if (x.Cost == 0)
                    deque.AddFirst(next);
                else
                    deque.AddLast(next);
            }
        }

        var hits = settled.Values
            .Where(v => v.Hit && !start.Contains(v.Node))
            .Select(v => new QueryHit(v.Node, Index.Node(v.Node).Type, Index.Label(v.Node), v.Depth, v.Flags, v.Path,
                details.TryGetValue(v.Node, out var d) ? d.ToList() : []))
            .OrderBy(h => h.Depth).ThenBy(h => h.NodeId, StringComparer.Ordinal)
            .ToList();
        return new QueryResult(query, start, hits, cycles.Values.ToList(), truncated);
    }

    private static HashSet<string> PathNodes(IReadOnlyList<string> start, Visit visit)
    {
        var nodes = new HashSet<string>(StringComparer.Ordinal) { visit.Node };
        foreach (var step in visit.Path)
        {
            nodes.Add(step.FromId);
            nodes.Add(step.ToId);
        }
        if (visit.Path.Count == 0)
            nodes.UnionWith(start.Where(s => s == visit.Node));
        return nodes;
    }

    private static void RecordCycle(SortedDictionary<string, QueryCycle> cycles, Visit visit, Expansion x)
    {
        // Path nodes in order, then cut at the first occurrence of the node we are returning to.
        var sequence = new List<string>();
        if (visit.Path.Count > 0)
            sequence.Add(visit.Path[0].FromId);
        sequence.AddRange(visit.Path.Select(s => s.ToId));
        if (sequence.Count == 0)
            sequence.Add(visit.Node);
        sequence.AddRange(x.Steps.Select(s => s.ToId).SkipLast(1));
        var from = sequence.IndexOf(x.Next);
        if (from < 0)
            return;
        var loop = sequence.Skip(from).Distinct().ToList();
        var min = loop.IndexOf(loop.Min(StringComparer.Ordinal)!);
        var rotated = loop.Skip(min).Concat(loop.Take(min)).Append(loop[min]).ToList();
        cycles.TryAdd(string.Join(" > ", rotated), new QueryCycle(rotated));
    }

    private static SortedSet<string> Details(Dictionary<string, SortedSet<string>> map, string key)
    {
        if (!map.TryGetValue(key, out var set))
            map[key] = set = new SortedSet<string>(StringComparer.Ordinal);
        return set;
    }

    private static PathStep Fwd(GraphEdge e, ResultFlags flag = ResultFlags.None) => new(e.SourceId, e.Type, e.TargetId, StepDirection.Forward, flag);

    private static PathStep Rev(GraphEdge e, ResultFlags flag = ResultFlags.None) => new(e.TargetId, e.Type, e.SourceId, StepDirection.Reverse, flag);

    // ================================================================== dispatch

    /// <summary>Members that implement or override <paramref name="member"/> (transitively), whose type is a subtype of the
    /// receiver type when one is known. Each with the reverse IMPLEMENTS/OVERRIDES steps that lead to it.</summary>
    private IEnumerable<(string Member, List<PathStep> Steps)> Implementations(string member, string? receiverTypeId)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { member };
        var queue = new Queue<(string Member, List<PathStep> Steps)>([(member, [])]);
        while (queue.Count > 0)
        {
            var (current, steps) = queue.Dequeue();
            foreach (var e in Index.In(current, EdgeTypes.Implements, EdgeTypes.Overrides).Where(e => Index.Is(e.SourceId, NodeTypes.Method)))
            {
                if (!seen.Add(e.SourceId))
                    continue;
                var path = steps.Append(Rev(e, ResultFlags.ViaImplementation)).ToList();
                queue.Enqueue((e.SourceId, path));
                var type = Index.ContainingTypeOf(e.SourceId);
                if (receiverTypeId is null || (type is not null && Index.IsSubtypeOf(type, receiverTypeId)))
                    yield return (e.SourceId, path);
            }
        }
    }

    /// <summary>Possible runtime targets of a CALLS edge besides its bound target: implementations/overrides of the called
    /// member in subtypes of the call's receiver type (all of them when no receiver type is recorded).</summary>
    public IReadOnlyList<string> DispatchTargets(GraphEdge call)
        => call.Type == EdgeTypes.Calls ? Implementations(call.TargetId, Index.Receiver(call)).Select(i => i.Member).ToList() : [];

    /// <summary>Members that <paramref name="member"/> implements or overrides (transitively), with the forward steps.</summary>
    private IEnumerable<(string Member, List<PathStep> Steps)> Bases(string member)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { member };
        var queue = new Queue<(string, List<PathStep>)>([(member, [])]);
        while (queue.Count > 0)
        {
            var (current, steps) = queue.Dequeue();
            foreach (var e in Index.Out(current, EdgeTypes.Implements, EdgeTypes.Overrides).Where(e => Index.Is(e.TargetId, NodeTypes.Method)))
            {
                if (!seen.Add(e.TargetId))
                    continue;
                var path = steps.Append(Fwd(e, ResultFlags.ViaInterface)).ToList();
                queue.Enqueue((e.TargetId, path));
                yield return (e.TargetId, path);
            }
        }
    }

    /// <summary>Callers of <paramref name="member"/> itself, plus callers through the interface/base members it implements.</summary>
    private IEnumerable<Expansion> CallerExpansions(string member)
    {
        foreach (var e in Index.In(member, EdgeTypes.Calls, EdgeTypes.Executes))
            yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: e.Type == EdgeTypes.Executes ? "EXECUTES" : $"CALLS {e.Key.Split(':')[0]}");

        var type = Index.ContainingTypeOf(member);
        foreach (var (baseMember, steps) in Bases(member))
        {
            foreach (var e in Index.In(baseMember, EdgeTypes.Calls))
            {
                var receiver = Index.Receiver(e);
                if (receiver is not null && (type is null || !Index.IsSubtypeOf(type, receiver)))
                    continue; // e.g. a call through IOrderRepository cannot reach ProductRepository
                yield return new Expansion([.. steps, Rev(e)], e.SourceId, 1, true, Detail: $"CALLS {e.Key.Split(':')[0]} via {Index.Label(baseMember)}");
            }
        }
    }

    /// <summary>Callees: bound targets of CALLS/EXECUTES, plus the possible runtime implementations of each call.</summary>
    private IEnumerable<Expansion> CalleeExpansions(string member)
    {
        foreach (var e in Index.Out(member, EdgeTypes.Calls, EdgeTypes.Executes))
        {
            yield return new Expansion([Fwd(e)], e.TargetId, 1, true, Detail: e.Type == EdgeTypes.Executes ? "EXECUTES" : $"CALLS {e.Key.Split(':')[0]}");
            if (e.Type != EdgeTypes.Calls)
                continue;
            foreach (var (impl, steps) in Implementations(e.TargetId, Index.Receiver(e)))
                yield return new Expansion([Fwd(e), .. steps], impl, 1, true, Detail: $"implementation of {Index.Label(e.TargetId)}");
        }
    }

    private void RequireType(string id, string query, params string[] types)
    {
        if (!Index.Is(id, types))
            throw new ArgumentException($"{query} needs a {string.Join("/", types)} node; '{id}' is a {(Index.Contains(id) ? Index.Node(id).Type : "missing node")}.");
    }

    // ================================================================== queries

    /// <summary>Who calls this method (or executes this procedure)? Depth 1 = direct callers.</summary>
    public QueryResult Callers(string id, int maxDepth = DefaultDepth)
    {
        RequireType(id, "callers", NodeTypes.Method, NodeTypes.StoredProcedure, NodeTypes.Function);
        return Traverse("callers", [id], CallerExpansions, maxDepth);
    }

    /// <summary>What does this method call / execute? Possible implementations of interface calls are included and flagged.</summary>
    public QueryResult Callees(string id, int maxDepth = DefaultDepth)
    {
        RequireType(id, "callees", NodeTypes.Method, NodeTypes.StoredProcedure, NodeTypes.Function);
        return Traverse("callees", [id], CalleeExpansions, maxDepth);
    }

    /// <summary>Types that use, inherit from or implement this type. Depth 1 = direct dependents.</summary>
    public QueryResult DependentTypes(string typeId, int maxDepth = 1)
    {
        RequireType(typeId, "dependents", NodeTypes.Class, NodeTypes.Interface, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository);
        return Traverse("dependents", [typeId], n => Index.In(n, EdgeTypes.Uses, EdgeTypes.Inherits, EdgeTypes.Implements)
            .Where(e => Index.IsType(e.SourceId))
            .Select(e => new Expansion([Rev(e)], e.SourceId, 1, true, Detail: e.Type)), maxDepth);
    }

    /// <summary>Interfaces a type implements, directly or through base classes / base interfaces (flagged Inherited).</summary>
    public QueryResult InterfacesOf(string typeId)
    {
        RequireType(typeId, "interfaces", NodeTypes.Class, NodeTypes.Interface, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository);
        return Traverse("interfaces", [typeId], n =>
        {
            var inherited = n != typeId ? ResultFlags.Inherited : ResultFlags.None;
            return Index.Out(n, EdgeTypes.Implements, EdgeTypes.Inherits).Where(e => Index.IsType(e.TargetId)).Select(e =>
                Index.Is(e.TargetId, NodeTypes.Interface)
                    ? new Expansion([Fwd(e, inherited | (e.Type == EdgeTypes.Inherits ? ResultFlags.Inherited : ResultFlags.None))], e.TargetId, 1, true, Detail: e.Type)
                    : new Expansion([Fwd(e, ResultFlags.Inherited)], e.TargetId, 0, false)); // base class: walk through it
        }, int.MaxValue);
    }

    /// <summary>Controllers (or minimal-API handler types) exposing an endpoint, with the action/handler on the path.</summary>
    public QueryResult ControllersExposing(string endpointId)
    {
        RequireType(endpointId, "exposing", NodeTypes.Endpoint);
        return Traverse("exposing", [endpointId], n =>
        {
            if (n == endpointId)
                return Index.In(n, EdgeTypes.Exposes).Select(e => new Expansion([Rev(e)], e.SourceId, 0, false));
            var type = Index.In(n, EdgeTypes.Contains).FirstOrDefault(e => Index.IsType(e.SourceId));
            if (type is null)
                return [];
            var detail = Index.Is(type.SourceId, NodeTypes.Controller) ? $"action {Index.Label(n)}" : $"minimal API handler {Index.Label(n)} (not a controller)";
            return [new Expansion([Rev(type)], type.SourceId, 1, true, Terminal: true, Detail: detail)];
        }, 2);
    }

    /// <summary>Services a controller uses (USES of Service types or service interfaces), and the implementations DI binds them to.</summary>
    public QueryResult ServicesUsedBy(string controllerId)
    {
        RequireType(controllerId, "services", NodeTypes.Controller);
        return Traverse("services", [controllerId], n =>
        {
            if (n == controllerId)
                return Index.Out(n, EdgeTypes.Uses).Where(e => Index.Role(e.TargetId) == NodeTypes.Service)
                    .Select(e => new Expansion([Fwd(e)], e.TargetId, 1, true, Detail: "USES " + string.Join(",", UsageKinds(e))));
            return Index.Out(n, EdgeTypes.BindsTo).Select(e =>
                new Expansion([Fwd(e, ResultFlags.ViaDiBinding)], e.TargetId, 0, true, Terminal: true, Detail: $"DI {e.Key.Split(':')[0]} binding of {Index.Label(n)}"));
        }, 1);
    }

    /// <summary>Tables/views a repository touches: directly (inline SQL, EF) or through the procedures its members execute.</summary>
    public QueryResult TablesTouchedBy(string typeId, int maxDepth = DefaultDepth)
    {
        RequireType(typeId, "tables", NodeTypes.Class, NodeTypes.Interface, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository);
        return Traverse("tables", [typeId], n => DataAccessExpansions(n, includeCalls: false), maxDepth);
    }

    /// <summary>Procedures a method executes, directly, through its (possible) callees, or through procedures they call.</summary>
    public QueryResult ProceduresExecutedBy(string memberId, int maxDepth = DefaultDepth)
    {
        RequireType(memberId, "procedures", NodeTypes.Method);
        return Traverse("procedures", [memberId], n =>
        {
            if (Index.Is(n, NodeTypes.StoredProcedure))
                return Index.Out(n, EdgeTypes.Calls).Where(e => Index.Is(e.TargetId, NodeTypes.StoredProcedure))
                    .Select(e => new Expansion([Fwd(e, ResultFlags.Indirect)], e.TargetId, 1, true, Detail: $"called by {Index.Label(n)}"));
            return CalleeExpansions(n).Select(x => Index.Is(x.Next, NodeTypes.StoredProcedure)
                ? x with { Detail = $"EXECUTES from {Index.Label(n)}" }
                : x with { Hit = false });
        }, maxDepth);
    }

    /// <summary>Procedures that write a table or column, directly or by calling a procedure that does (flagged Indirect).</summary>
    public QueryResult ProceduresAffecting(string id, int maxDepth = DefaultDepth)
    {
        RequireType(id, "affecting", NodeTypes.Table, NodeTypes.View, NodeTypes.Column);
        return Traverse("affecting", [id], n =>
        {
            if (Index.Is(n, NodeTypes.StoredProcedure))
                return Index.In(n, EdgeTypes.Calls).Where(e => Index.Is(e.SourceId, NodeTypes.StoredProcedure))
                    .Select(e => new Expansion([Rev(e, ResultFlags.Indirect)], e.SourceId, 1, true, Detail: $"calls {Index.Label(n)}"));

            var writers = Index.In(n, EdgeTypes.Writes).Where(e => Index.Is(e.SourceId, NodeTypes.StoredProcedure))
                .Select(e => new Expansion([Rev(e)], e.SourceId, 1, true, Detail: $"WRITES {e.Key}".TrimEnd()));
            if (Index.Is(n, NodeTypes.Column) && Index.ContainerOf(n) is { } table)
            {
                // A DELETE affects every column of its table without naming any.
                var tableLevel = Index.In(table, EdgeTypes.Writes)
                    .Where(e => e.Key == "Delete" && Index.Is(e.SourceId, NodeTypes.StoredProcedure))
                    .Select(e => new Expansion([new PathStep(n, EdgeTypes.Contains, table, StepDirection.Reverse, ResultFlags.TableLevel), Rev(e)],
                        e.SourceId, 1, true, Detail: "WRITES Delete (whole rows)"));
                writers = writers.Concat(tableLevel);
            }
            return writers;
        }, maxDepth);
    }

    /// <summary>
    /// Data reachable from a type/member: its members' direct table accesses and the tables of procedures they execute.
    /// </summary>
    private IEnumerable<Expansion> DataAccessExpansions(string n, bool includeCalls)
    {
        if (Index.IsType(n))
            return Index.Out(n, EdgeTypes.Contains).Where(e => Index.Is(e.TargetId, NodeTypes.Method)).Select(e => new Expansion([Fwd(e)], e.TargetId, 0, false));

        var result = new List<Expansion>();
        foreach (var e in Index.Out(n, EdgeTypes.Reads, EdgeTypes.Writes).Where(e => Index.Is(e.TargetId, NodeTypes.Table, NodeTypes.View)))
        {
            var viaProcedure = Index.Is(n, NodeTypes.StoredProcedure) ? ResultFlags.ViaProcedure : ResultFlags.None;
            var access = e.Type == EdgeTypes.Writes ? $"WRITES {e.Key.Split(':')[0]}" : "READS";
            result.Add(new Expansion([Fwd(e, viaProcedure)], e.TargetId, 1, true, Terminal: true,
                Detail: viaProcedure != 0 ? $"{access} via {Index.Label(n)}" : $"{access} ({TechnologyOf(e)})"));
        }
        foreach (var e in Index.Out(n, EdgeTypes.Executes))
            result.Add(new Expansion([Fwd(e)], e.TargetId, 1, false));
        if (Index.Is(n, NodeTypes.Method))
            result.AddRange(Index.Out(n, EdgeTypes.Contains).Where(e => Index.Is(e.TargetId, NodeTypes.Method)).Select(e => new Expansion([Fwd(e)], e.TargetId, 0, false)));
        if (Index.Is(n, NodeTypes.StoredProcedure))
            result.AddRange(Index.Out(n, EdgeTypes.Calls).Where(e => Index.Is(e.TargetId, NodeTypes.StoredProcedure))
                .Select(e => new Expansion([Fwd(e, ResultFlags.Indirect)], e.TargetId, 1, false)));
        if (includeCalls)
            result.AddRange(CalleeExpansions(n).Select(x => x with { Hit = false, Detail = null }));
        return result;
    }

    private string TechnologyOf(GraphEdge e)
    {
        var parts = e.Key.Split(':');
        return parts.Length == 3 ? $"{parts[1]} {parts[2]}" : "SQL";
    }

    private IEnumerable<string> UsageKinds(GraphEdge usesEdge)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(usesEdge.MetadataJson);
        return doc.RootElement.GetProperty("kinds").EnumerateArray().Select(k => k.GetString()!).ToList();
    }

    // ================================================================== flow paths

    /// <summary>
    /// Every data flow from an endpoint to a table/view: endpoint ← action → (callees, through possible implementations) →
    /// member that reads/writes a table or executes a procedure → (procedures it calls) → table. Cycles are cut and reported.
    /// </summary>
    public FlowPathsResult FlowPaths(string endpointId, int maxDepth = DefaultDepth, int maxPaths = 500)
    {
        RequireType(endpointId, "paths", NodeTypes.Endpoint);
        var paths = new List<FlowPath>();
        var cycles = new SortedDictionary<string, QueryCycle>(StringComparer.Ordinal);
        var truncated = false;

        void Walk(string node, List<PathStep> steps, HashSet<string> onPath, int depth)
        {
            if (paths.Count >= maxPaths)
            {
                truncated = true;
                return;
            }

            foreach (var e in Index.Out(node, EdgeTypes.Reads, EdgeTypes.Writes).Where(e => Index.Is(e.TargetId, NodeTypes.Table, NodeTypes.View)))
            {
                var access = e.Type == EdgeTypes.Writes ? $"WRITES {e.Key.Split(':')[0]}" : "READS";
                var all = steps.Append(Fwd(e)).ToList();
                paths.Add(new FlowPath(all, e.TargetId, access, all.Aggregate(ResultFlags.None, (f, s) => f | s.Flag)));
            }

            var next = Index.Out(node, EdgeTypes.Executes).Select(e => (List<PathStep>)[Fwd(e)])
                .Concat(Index.Is(node, NodeTypes.StoredProcedure)
                    ? Index.Out(node, EdgeTypes.Calls).Where(e => Index.Is(e.TargetId, NodeTypes.StoredProcedure)).Select(e => (List<PathStep>)[Fwd(e, ResultFlags.Indirect)])
                    : CalleeExpansions(node).Where(x => Index.Is(x.Next, NodeTypes.Method)).Select(x => x.Steps.ToList()));

            foreach (var hop in next)
            {
                var target = hop[^1].ToId;
                if (onPath.Contains(target))
                {
                    var loop = steps.Select(s => s.ToId).Prepend(steps.Count > 0 ? steps[0].FromId : node).ToList();
                    var from = loop.IndexOf(target);
                    if (from >= 0)
                    {
                        var cycle = loop.Skip(from).Distinct().ToList();
                        var min = cycle.IndexOf(cycle.Min(StringComparer.Ordinal)!);
                        var rotated = cycle.Skip(min).Concat(cycle.Take(min)).Append(cycle[min]).ToList();
                        cycles.TryAdd(string.Join(" > ", rotated), new QueryCycle(rotated));
                    }
                    continue;
                }
                if (depth + 1 > maxDepth)
                {
                    truncated = true;
                    continue;
                }
                onPath.Add(target);
                Walk(target, [.. steps, .. hop], onPath, depth + 1);
                onPath.Remove(target);
            }
        }

        foreach (var exposes in Index.In(endpointId, EdgeTypes.Exposes))
            Walk(exposes.SourceId, [Rev(exposes)], new HashSet<string>(StringComparer.Ordinal) { endpointId, exposes.SourceId }, 0);

        var distinct = paths
            .GroupBy(p => string.Join("|", p.Steps.Select(s => $"{s.FromId}>{s.EdgeType}>{s.ToId}")) + "|" + p.Access)
            .Select(g => g.First())
            .OrderBy(p => p.TableId, StringComparer.Ordinal)
            .ThenBy(p => p.Access, StringComparer.Ordinal)
            .ThenBy(p => p.Steps.Count)
            .ThenBy(p => string.Join("|", p.Steps.Select(s => s.ToId)), StringComparer.Ordinal)
            .ToList();
        return new FlowPathsResult(endpointId, distinct, cycles.Values.ToList(), truncated);
    }

    // ================================================================== screens (frontend)

    /// <summary>
    /// From a screen (route), a component or a frontend method down the stack: every backend endpoint it reaches (the shortest
    /// path to each) through routes (ROUTES_TO), components and the components they render (RENDERS), their members
    /// (CONTAINS) and calls (CALLS) to the frontend methods that call the API (CALLS_API); then each endpoint's data paths.
    /// </summary>
    /// <remarks>A component's members are all followed (lifecycle hooks, template-called methods, ...): which run depends on
    /// the user. Cycles are cut and reported; the depth limit counts hops.</remarks>
    public ScreenPathsResult ScreenPaths(string id, int maxDepth = DefaultDepth, int maxPaths = 500)
    {
        RequireType(id, "paths", NodeTypes.ClientRoute, NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe, NodeTypes.Method, NodeTypes.Endpoint);
        if (Index.Is(id, NodeTypes.Endpoint))
            return new ScreenPathsResult(id, [], [FlowPaths(id, maxDepth, maxPaths)], [], false);

        var best = new Dictionary<string, ScreenApiPath>(StringComparer.Ordinal);
        var cycles = new SortedDictionary<string, QueryCycle>(StringComparer.Ordinal);
        var truncated = false;
        var explored = 0;

        void Walk(string node, List<PathStep> steps, HashSet<string> onPath)
        {
            if (++explored > maxPaths * 20)
            {
                truncated = true;
                return;
            }
            var next = new List<GraphEdge>();
            if (Index.Is(node, NodeTypes.ClientRoute))
                next.AddRange(Index.Out(node, EdgeTypes.RoutesTo));
            if (Index.IsDisplayed(node))
            {
                next.AddRange(Index.Out(node, EdgeTypes.Contains).Where(e => Index.Is(e.TargetId, NodeTypes.Method)));
                next.AddRange(Index.Out(node, EdgeTypes.Renders));
            }
            if (Index.Is(node, NodeTypes.Method, NodeTypes.Variable))
            {
                foreach (var e in Index.Out(node, EdgeTypes.CallsApi))
                {
                    var path = new ScreenApiPath([.. steps, Fwd(e, ResultFlags.ViaHttp)], e.TargetId, e.Confidence);
                    if (!best.TryGetValue(e.TargetId, out var known) || path.Steps.Count < known.Steps.Count
                        || path.Steps.Count == known.Steps.Count && string.CompareOrdinal(Key(path), Key(known)) < 0)
                        best[e.TargetId] = path;
                }
                next.AddRange(Index.Out(node, EdgeTypes.Calls).Where(e => Index.Is(e.TargetId, NodeTypes.Method, NodeTypes.Variable)));
            }

            foreach (var e in next)
            {
                if (onPath.Contains(e.TargetId))
                {
                    var loop = steps.Select(x => x.ToId).Prepend(steps.Count > 0 ? steps[0].FromId : id).ToList();
                    var from = loop.IndexOf(e.TargetId);
                    if (from >= 0)
                    {
                        var cycle = loop.Skip(from).Distinct().ToList();
                        var min = cycle.IndexOf(cycle.Min(StringComparer.Ordinal)!);
                        var rotated = cycle.Skip(min).Concat(cycle.Take(min)).Append(cycle[min]).ToList();
                        cycles.TryAdd(string.Join(" > ", rotated), new QueryCycle(rotated));
                    }
                    continue;
                }
                if (steps.Count + 1 > maxDepth)
                {
                    truncated = true;
                    continue;
                }
                onPath.Add(e.TargetId);
                Walk(e.TargetId, [.. steps, Fwd(e)], onPath);
                onPath.Remove(e.TargetId);
            }
        }

        Walk(id, [], new HashSet<string>(StringComparer.Ordinal) { id });
        var apiPaths = best.Values.OrderBy(p => p.EndpointId, StringComparer.Ordinal).ToList();
        var dataPaths = apiPaths.Select(p => FlowPaths(p.EndpointId, maxDepth, maxPaths)).ToList();
        return new ScreenPathsResult(id, apiPaths, dataPaths, cycles.Values.ToList(), truncated || dataPaths.Any(d => d.Truncated));

        static string Key(ScreenApiPath p) => string.Join("|", p.Steps.Select(x => x.ToId));
    }

    /// <summary>The backend endpoints a route, component or frontend method calls (transitively), with the path to each.</summary>
    public QueryResult ApiCalls(string id, int maxDepth = DefaultDepth)
    {
        RequireType(id, "api-calls", NodeTypes.ClientRoute, NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe, NodeTypes.Method);
        var screen = ScreenPaths(id, maxDepth);
        var hits = screen.ApiPaths.Select(p => new QueryHit(p.EndpointId, NodeTypes.Endpoint, Index.Label(p.EndpointId), p.Steps.Count,
            p.Steps.Aggregate(ResultFlags.None, (f, x) => f | x.Flag), p.Steps, [$"CALLS_API {p.Confidence}"])).ToList();
        return new QueryResult("api-calls", [id], hits, screen.Cycles, screen.Truncated);
    }

    /// <summary>The screens (routes) that change of this node may affect: <see cref="Impact"/> restricted to routes.</summary>
    public QueryResult Screens(string id, int maxDepth = DefaultDepth)
    {
        var impact = Impact(id, maxDepth).Traversal;
        var hits = impact.Hits.Where(h => h.NodeType == NodeTypes.ClientRoute).ToList();
        return new QueryResult("screens", [id], hits, impact.Cycles, impact.Truncated);
    }

    /// <summary>
    /// Backend endpoints no frontend code calls (no CALLS_API edge). Only meaningful when the scan analyzed a frontend:
    /// <paramref name="hasFrontend"/> says whether it did.
    /// </summary>
    public IReadOnlyList<string> UnusedEndpoints(out bool hasFrontend)
    {
        hasFrontend = Index.Nodes.Values.Any(n => n.Type == NodeTypes.FrontendApp);
        return Index.Nodes.Values.Where(n => n.Type == NodeTypes.Endpoint && !Index.In(n.Id, EdgeTypes.CallsApi).Any())
            .Select(n => n.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    // ================================================================== impact analysis

    private static readonly string[] ImpactGroupOrder =
    [
        // Screens first: what a user sees, then the frontend code, then the backend.
        NodeTypes.ClientRoute, NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe, NodeTypes.ClientService, NodeTypes.NgModule,
        NodeTypes.Endpoint, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository, NodeTypes.Class, NodeTypes.Interface,
        NodeTypes.Method, NodeTypes.StoredProcedure, NodeTypes.Function, NodeTypes.View, NodeTypes.Table, NodeTypes.Column,
        NodeTypes.Project, NodeTypes.Variable, NodeTypes.FrontendApp,
    ];

    /// <summary>
    /// What may be affected if this method, type, table, column, view or procedure changes: everything that depends on it,
    /// transitively, grouped by node type, each with the path that explains why.
    /// </summary>
    /// <remarks>
    /// Dependents: callers and executors (with interface dispatch narrowed by receiver type), readers and writers, users,
    /// subclasses, implementors and overriders, EF entities mapped to a table, tables/columns referencing it through foreign
    /// keys, consumers of an interface whose DI-bound implementation changed, and endpoints exposed by an affected member.
    /// A changed type includes its members; a changed table/view includes its columns; an affected member's containing type is
    /// reported (flagged Container) but not expanded, so one affected method does not mark every user of its type.
    /// <para>Across the stack: an affected endpoint reaches the frontend methods that call it (CALLS_API, flagged ViaHttp),
    /// then their callers (including template calls). A displayed frontend class (component, directive, pipe) is the
    /// exception to the Container rule: when what it shows changes, the components rendering it and the routes (screens)
    /// showing it are affected, up the render tree. Also: classes and functions injecting a changed service, routes guarded by
    /// a changed guard, and, for a changed route, its child routes, redirects into it and navigations to it.</para>
    /// </remarks>
    public ImpactResult Impact(string id, int maxDepth = DefaultDepth)
    {
        var traversal = Traverse("impact", [id], n => ImpactExpansions(n, id), maxDepth);
        var groups = traversal.Hits
            .GroupBy(h => h.NodeType)
            .OrderBy(g => Array.IndexOf(ImpactGroupOrder, g.Key) is var i && i >= 0 ? i : int.MaxValue)
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, (IReadOnlyList<QueryHit>)g.ToList()))
            .ToList();

        var unanalyzable = new List<string>();
        if (Index.Is(id, NodeTypes.Table, NodeTypes.View, NodeTypes.Column, NodeTypes.StoredProcedure, NodeTypes.Function))
        {
            unanalyzable = Index.Nodes.Values
                .Where(n => n.Type is NodeTypes.StoredProcedure or NodeTypes.View or NodeTypes.Function && n.Id != id)
                .Where(n => System.Text.Json.JsonDocument.Parse(n.MetadataJson).RootElement.TryGetProperty("analyzability", out var a) && a.GetString() != "Full")
                .Select(n => n.Id)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();
        }
        return new ImpactResult(traversal, groups, unanalyzable);
    }

    private IEnumerable<Expansion> ImpactExpansions(string n, string seed)
    {
        var node = Index.Node(n);

        // What a changed node consists of. A frontend class reached during the traversal (not the change itself) is affected
        // in what it shows or provides, not in every member.
        if ((GraphIndex.IsTypeNode(node) && !(GraphIndex.IsFrontend(n) && n != seed)) || node.Type is NodeTypes.Table or NodeTypes.View)
        {
            foreach (var e in Index.Out(n, EdgeTypes.Contains).Where(e => Index.Is(e.TargetId, NodeTypes.Method, NodeTypes.Column)))
                yield return new Expansion([Fwd(e)], e.TargetId, 0, false);
        }

        // Frontend: endpoints reach their callers over HTTP; displayed classes reach the screens showing them.
        if (node.Type == NodeTypes.Endpoint)
        {
            foreach (var e in Index.In(n, EdgeTypes.CallsApi))
                yield return new Expansion([Rev(e, ResultFlags.ViaHttp)], e.SourceId, 1, true, Detail: $"calls it over HTTP ({e.Confidence})");
        }
        if (Index.IsDisplayed(n))
        {
            foreach (var e in Index.In(n, EdgeTypes.RoutesTo))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: $"shows it ({e.Key})");
            foreach (var e in Index.In(n, EdgeTypes.Renders))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: $"renders it (<{e.Key}>)");
        }
        if (node.Type == NodeTypes.ClientRoute)
        {
            if (n == seed || Index.Is(seed, NodeTypes.ClientRoute))
            {
                foreach (var e in Index.Out(n, EdgeTypes.Contains).Where(e => Index.Is(e.TargetId, NodeTypes.ClientRoute)))
                    yield return new Expansion([Fwd(e)], e.TargetId, 0, true, Detail: "child route: its full path starts with this route's");
                foreach (var e in Index.In(n, EdgeTypes.Navigates))
                    yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: $"navigates to it ({e.Key})");
            }
            foreach (var e in Index.In(n, EdgeTypes.RoutesTo).Where(e => e.Key == "redirect"))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: "redirects to it");
        }
        if (node.Type is NodeTypes.Method or NodeTypes.Variable)
        {
            foreach (var e in Index.In(n, EdgeTypes.Uses).Where(e => Index.Is(e.SourceId, NodeTypes.ClientRoute)))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: $"guards it ({e.Key})");
        }

        if (node.Type is NodeTypes.Method or NodeTypes.StoredProcedure or NodeTypes.Function)
        {
            foreach (var x in CallerExpansions(n))
                yield return x;
            foreach (var e in Index.Out(n, EdgeTypes.Exposes))
                yield return new Expansion([Fwd(e)], e.TargetId, 1, true, Detail: "exposed by an affected member");
            foreach (var e in Index.In(n, EdgeTypes.Implements, EdgeTypes.Overrides).Where(e => Index.Is(e.SourceId, NodeTypes.Method)))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: e.Type == EdgeTypes.Implements ? "implements it" : "overrides it");
            if (node.Type == NodeTypes.Method && Index.In(n, EdgeTypes.Contains).FirstOrDefault() is { } contains && Index.IsType(contains.SourceId))
                yield return new Expansion([Rev(contains, ResultFlags.Container)], contains.SourceId, 0, true,
                    Terminal: !Index.IsDisplayed(contains.SourceId), Detail: "contains an affected member");
        }

        if (GraphIndex.IsTypeNode(node))
        {
            foreach (var e in Index.In(n, EdgeTypes.Uses, EdgeTypes.Inherits, EdgeTypes.Implements).Where(e => Index.IsType(e.SourceId)))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: e.Type);
            foreach (var e in Index.In(n, EdgeTypes.Injects))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: "INJECTS"); // a class or a function (guard, interceptor)
            foreach (var e in Index.In(n, EdgeTypes.BindsTo))
                yield return new Expansion([Rev(e, ResultFlags.ViaDiBinding)], e.SourceId, 0, false); // its consumers use the interface
        }

        if (node.Type is NodeTypes.Table or NodeTypes.View or NodeTypes.Column)
        {
            foreach (var e in Index.In(n, EdgeTypes.Reads, EdgeTypes.Writes))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: e.Type == EdgeTypes.Writes ? $"WRITES {e.Key.Split(':')[0]}" : "READS");
            foreach (var e in Index.In(n, EdgeTypes.MapsTo))
                yield return new Expansion([Rev(e)], e.SourceId, 1, true, Detail: "EF entity mapped to it");
            foreach (var e in Index.In(n, EdgeTypes.References))
                yield return new Expansion([Rev(e, ResultFlags.ForeignKey)], e.SourceId, 1, true, Detail: $"foreign key {e.Key}");

            if (node.Type == NodeTypes.Column && Index.ContainerOf(n) is { } table)
            {
                // Table-level accesses that name no columns (EF entity access, DELETE) may touch this column too.
                var columnLevel = Index.Out(table, EdgeTypes.Contains).SelectMany(c => Index.In(c.TargetId, EdgeTypes.Reads, EdgeTypes.Writes))
                    .Select(e => (e.SourceId, e.Key)).ToHashSet();
                foreach (var e in Index.In(table, EdgeTypes.Reads, EdgeTypes.Writes).Where(e => !columnLevel.Contains((e.SourceId, e.Key))))
                {
                    yield return new Expansion([new PathStep(n, EdgeTypes.Contains, table, StepDirection.Reverse, ResultFlags.TableLevel), Rev(e)],
                        e.SourceId, 1, true, Detail: $"{(e.Type == EdgeTypes.Writes ? "WRITES " + e.Key.Split(':')[0] : "READS")} (table level)");
                }
            }
        }
    }
}
