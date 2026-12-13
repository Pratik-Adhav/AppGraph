using System.Text.Json;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Graph;
using AppGraph.Graph;
using AppGraph.Query;

namespace AppGraph.Reports;

/// <summary>
/// Builds the five reports from one stored scan. Reports read only the graph (nodes, edges, diagnostics and the scan record),
/// never the in-memory analysis results, so any stored scan can be reported later and a report states exactly what the graph
/// contains. Traversals (services reached, data paths, impact, dispatch) go through <see cref="QueryEngine"/>, so a report and
/// the console queries cannot disagree.
/// </summary>
public sealed class ReportGenerator
{
    private static readonly string[] BackendLayers = ["Discovery", "CodeAnalysis", "Relationships", "ApiSurface", "Database", "SqlModules", "Links"];
    private static readonly string[] AllLayers = [.. BackendLayers, "Frontend", "FrontendLinks"];
    private static readonly string[] TypeNodeTypes = [NodeTypes.Class, NodeTypes.Interface, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository];
    private static readonly string[] ModuleTypes = [NodeTypes.StoredProcedure, NodeTypes.Function, NodeTypes.View];
    private static readonly string[] DataObjectTypes = [NodeTypes.Table, NodeTypes.View, NodeTypes.StoredProcedure, NodeTypes.Function];

    private readonly CodeGraph _graph;
    private readonly ScanRecord _scan;
    private readonly Dictionary<string, JsonElement> _meta = new(StringComparer.Ordinal);

    public ReportGenerator(CodeGraph graph, ScanRecord scan)
    {
        _graph = graph;
        _scan = scan;
        Engine = new QueryEngine(graph);
    }

    public QueryEngine Engine { get; }

    private GraphIndex Index => Engine.Index;

    /// <summary>Loads a scan (default: the latest) from a graph database.</summary>
    public static ReportGenerator Load(string databasePath, long? scanId = null)
    {
        using var store = GraphStore.Open(databasePath);
        var scan = (scanId is { } id ? store.Scan(id) : store.LatestScan())
                   ?? throw new InvalidOperationException(scanId is null ? $"'{databasePath}' contains no scans." : $"Scan {scanId} not found in '{databasePath}'.");
        return new ReportGenerator(store.ReadScan(scan.Id), scan);
    }

    public ScanHeader Header => new(_scan.Id, _scan.StartedAt, _scan.CompletedAt, _scan.SolutionPath, _scan.DatabaseName, _scan.SchemaVersion,
        _graph.Nodes.Count, _graph.Edges.Count);

    // ================================================================== 1. Solution summary

    public SolutionSummaryReport Summary()
    {
        var types = Nodes(TypeNodeTypes).ToList();
        var methods = Nodes(NodeTypes.Method).ToList();
        var projects = Nodes(NodeTypes.Project).Select(p =>
        {
            var m = Meta(p);
            var mine = (Func<GraphNode, bool>)(n => n.ProjectId == p.ProjectId);
            return new ProjectSummary(p.Id, p.Name, Str(m, "kind"), Strs(m, "targetFrameworks"), Int(m, "sourceDocumentCount"),
                Nodes(NodeTypes.Namespace).Count(mine),
                types.Count(t => mine(t) && t.Type != NodeTypes.Interface),
                types.Count(t => mine(t) && t.Type == NodeTypes.Interface),
                methods.Count(mine),
                Str(m, "skipped") is { } skipped ? $"{skipped}: {Str(m, "detail")}" : null);
        }).ToList();

        var typeSummaries = types.Select(TypeSummary).OrderBy(t => t.Project, StringComparer.Ordinal).ThenBy(t => t.Namespace, StringComparer.Ordinal)
            .ThenBy(t => t.Name, StringComparer.Ordinal).ToList();
        var methodSummaries = methods.Select(MethodSummary).OrderBy(m => m.Type, StringComparer.Ordinal).ThenBy(m => m.Signature, StringComparer.Ordinal)
            .ThenBy(m => m.Id, StringComparer.Ordinal).ToList();

        var totals = new List<Count>
        {
            new("Projects analyzed", projects.Count(p => p.Skipped is null)),
            new("Projects skipped", projects.Count(p => p.Skipped is not null)),
            new("Namespaces", Nodes(NodeTypes.Namespace).Count()),
            new("Types", types.Count),
        };
        totals.AddRange(typeSummaries.GroupBy(t => t.Kind).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new Count($"  {g.Key}", g.Count())));
        totals.Add(new("Members (methods, constructors, properties, ...)", methods.Count));
        totals.AddRange(methodSummaries.GroupBy(m => m.Kind).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new Count($"  {g.Key}", g.Count())));
        totals.Add(new("Endpoints", Nodes(NodeTypes.Endpoint).Count()));
        totals.Add(new("Packages", Nodes(NodeTypes.Package).Count()));

        return new SolutionSummaryReport(Header, totals, projects,
            typeSummaries.Where(t => t.Kind != "Interface").ToList(),
            typeSummaries.Where(t => t.Kind == "Interface").ToList(),
            methodSummaries,
            Coverage(BackendLayers, CodeGaps()));
    }

    private TypeSummary TypeSummary(GraphNode t)
    {
        var m = Meta(t);
        var modifiers = new[] { ("abstract", "isAbstract"), ("sealed", "isSealed"), ("static", "isStatic"), ("partial", "isPartial"), ("implicit", "isImplicitlyDeclared") }
            .Where(x => Bool(m, x.Item2)).Select(x => x.Item1).ToList();
        return new TypeSummary(t.Id, Index.Label(t.Id), Str(m, "namespace") ?? "", ProjectName(t.ProjectId), Str(m, "kind") ?? t.Type, Index.Role(t.Id),
            Str(m, "accessibility") ?? "", modifiers, Index.Out(t.Id, EdgeTypes.Contains).Count(e => Index.Is(e.TargetId, NodeTypes.Method)), Location(t));
    }

    private MethodSummary MethodSummary(GraphNode n)
    {
        var m = Meta(n);
        var synthesized = Bool(m, "synthesized");
        var modifiers = new[] { ("static", "isStatic"), ("async", "isAsync"), ("abstract", "isAbstract"), ("virtual", "isVirtual"), ("override", "isOverride"),
                ("sealed", "isSealed"), ("extension", "isExtensionMethod"), ("partial", "isPartial"), ("implicit", "isImplicitlyDeclared") }
            .Where(x => Bool(m, x.Item2)).Select(x => x.Item1).ToList();
        var type = Index.ContainingTypeOf(n.Id) is { } t ? Index.Label(t) : "";
        var label = Index.Label(n.Id);
        var signature = type.Length > 0 && label.StartsWith(type + ".", StringComparison.Ordinal) ? label[(type.Length + 1)..] : n.Name;
        return new MethodSummary(n.Id, type, signature, synthesized ? "Synthesized" : Str(m, "memberKind") ?? "Method", Str(m, "accessibility"), modifiers, Location(n));
    }

    // ================================================================== 2. Dependencies

    public DependencyReport Dependencies()
    {
        var projectDeps = Edges(EdgeTypes.DependsOn)
            .Select(e => new ProjectDependency(Index.Label(e.SourceId), Index.Label(e.TargetId), Strs(EdgeMeta(e), "targetFrameworks")))
            .OrderBy(d => d.From, StringComparer.Ordinal).ThenBy(d => d.To, StringComparer.Ordinal).ToList();
        var packages = Edges(EdgeTypes.References).Where(e => Index.Is(e.SourceId, NodeTypes.Project) && Index.Is(e.TargetId, NodeTypes.Package))
            .Select(e => new PackageReference(Index.Label(e.SourceId), Index.Label(e.TargetId), e.Key.Length == 0 ? null : e.Key))
            .OrderBy(p => p.Project, StringComparer.Ordinal).ThenBy(p => p.Package, StringComparer.Ordinal).ToList();

        var typeEdges = Edges(EdgeTypes.Uses, EdgeTypes.Inherits, EdgeTypes.Implements).Where(e => Index.IsType(e.SourceId) && Index.IsType(e.TargetId)).ToList();
        var typeDeps = typeEdges
            .Select(e => new TypeDependency(Index.Label(e.SourceId), Index.Label(e.TargetId), e.Type, e.Type == EdgeTypes.Uses ? Strs(EdgeMeta(e), "kinds") : []))
            .OrderBy(d => d.From, StringComparer.Ordinal).ThenBy(d => d.To, StringComparer.Ordinal).ThenBy(d => d.Kind, StringComparer.Ordinal).ToList();
        var coupling = Nodes(TypeNodeTypes)
            .Select(t => new TypeCoupling(Index.Label(t.Id), Index.Role(t.Id) ?? Str(Meta(t), "kind") ?? t.Type,
                typeEdges.Where(e => e.SourceId == t.Id).Select(e => e.TargetId).Distinct().Count(),
                typeEdges.Where(e => e.TargetId == t.Id).Select(e => e.SourceId).Distinct().Count()))
            .OrderByDescending(c => c.DependsOn + c.DependedOnBy).ThenBy(c => c.Type, StringComparer.Ordinal).ToList();

        var bindings = Edges(EdgeTypes.BindsTo)
            .Select(e => new DiBinding(Index.Label(e.SourceId), Index.Label(e.TargetId), Str(EdgeMeta(e), "lifetime") ?? "", EdgeLocation(EdgeMeta(e))))
            .OrderBy(b => b.Service, StringComparer.Ordinal).ThenBy(b => b.Implementation, StringComparer.Ordinal).ToList();

        var calls = Edges(EdgeTypes.Calls).Where(e => Index.Is(e.TargetId, NodeTypes.Method) && (Index.Is(e.SourceId, NodeTypes.Method) || Index.IsType(e.SourceId))).ToList();
        var methodDeps = calls
            .Select(e =>
            {
                var meta = EdgeMeta(e);
                var caller = Index.Label(e.SourceId) + (Index.IsType(e.SourceId) ? " (initializer)" : "");
                return new MethodDependency(caller, Index.Label(e.TargetId), e.Key.Split(':')[0], Index.Receiver(e) is { } r ? Index.Label(r) : null,
                    Array(meta, "locations").Count, Engine.DispatchTargets(e).Select(Index.Label).Order(StringComparer.Ordinal).ToList());
            })
            .OrderBy(d => d.Caller, StringComparer.Ordinal).ThenBy(d => d.Callee, StringComparer.Ordinal).ThenBy(d => d.Kind, StringComparer.Ordinal).ToList();

        var cycles = new List<Cycle>();
        cycles.AddRange(Cycles("Project", Nodes(NodeTypes.Project).Select(n => n.Id), n => Index.Out(n, EdgeTypes.DependsOn).Select(e => e.TargetId)));
        cycles.AddRange(Cycles("Type", Nodes(TypeNodeTypes).Select(n => n.Id), n => typeEdges.Where(e => e.SourceId == n).Select(e => e.TargetId)));
        cycles.AddRange(Cycles("Method", Nodes(NodeTypes.Method).Select(n => n.Id), n => calls.Where(e => e.SourceId == n)
            .SelectMany(e => Engine.DispatchTargets(e).Prepend(e.TargetId))));

        return new DependencyReport(Header, projectDeps, packages, typeDeps, coupling, bindings, methodDeps, cycles,
            Coverage(["Discovery", "CodeAnalysis", "Relationships"], CodeGaps()));
    }

    /// <summary>Strongly connected components with more than one member, or a self-loop (iterative Tarjan).</summary>
    private IEnumerable<Cycle> Cycles(string level, IEnumerable<string> nodes, Func<string, IEnumerable<string>> next)
    {
        var successors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        List<string> Next(string n)
        {
            if (!successors.TryGetValue(n, out var list))
                successors[n] = list = next(n).Distinct().Order(StringComparer.Ordinal).ToList();
            return list;
        }

        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var low = new Dictionary<string, int>(StringComparer.Ordinal);
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var counter = 0;
        var components = new List<List<string>>();

        foreach (var root in nodes.Order(StringComparer.Ordinal))
        {
            if (index.ContainsKey(root))
                continue;
            var work = new Stack<(string Node, IEnumerator<string> Successors)>();
            void Push(string n)
            {
                index[n] = low[n] = counter++;
                stack.Push(n);
                onStack.Add(n);
                work.Push((n, ((IEnumerable<string>)Next(n)).GetEnumerator()));
            }

            Push(root);
            while (work.Count > 0)
            {
                var (n, successorsOfN) = work.Peek();
                if (successorsOfN.MoveNext())
                {
                    var m = successorsOfN.Current;
                    if (!index.ContainsKey(m))
                        Push(m);
                    else if (onStack.Contains(m))
                        low[n] = Math.Min(low[n], index[m]);
                    continue;
                }
                work.Pop();
                if (work.Count > 0)
                    low[work.Peek().Node] = Math.Min(low[work.Peek().Node], low[n]);
                if (low[n] != index[n])
                    continue;
                var component = new List<string>();
                string x;
                do
                {
                    x = stack.Pop();
                    onStack.Remove(x);
                    component.Add(x);
                }
                while (x != n);
                if (component.Count > 1 || Next(n).Contains(n))
                    components.Add(component);
            }
        }

        return components
            .Select(c => new Cycle(level, c.Select(Index.Label).Order(StringComparer.Ordinal).ToList()))
            .OrderBy(c => string.Join("|", c.Members), StringComparer.Ordinal);
    }

    // ================================================================== 3. API

    public ApiReport Api()
    {
        var controllers = Nodes(NodeTypes.Controller).Select(c =>
        {
            var controller = Meta(c).TryGetProperty("controller", out var x) && x.ValueKind == JsonValueKind.Object ? x : default;
            var endpoints = Index.Out(c.Id, EdgeTypes.Contains).SelectMany(e => Index.Out(e.TargetId, EdgeTypes.Exposes))
                .Select(e => Index.Label(e.TargetId)).Distinct().Order(StringComparer.Ordinal).ToList();
            var services = Engine.ServicesUsedBy(c.Id).Hits
                .Select(h => h.Flags.HasFlag(ResultFlags.ViaDiBinding) ? $"{h.Label} (DI binding)" : h.Label).ToList();
            return new ControllerEntry(c.Id, Index.Label(c.Id), ProjectName(c.ProjectId),
                controller.ValueKind == JsonValueKind.Object && Bool(controller, "isApiController"),
                controller.ValueKind == JsonValueKind.Object ? Strs(controller, "routeTemplates") : [],
                RoleEvidence(c), endpoints, services);
        }).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();

        var endpoints = new List<EndpointEntry>();
        foreach (var endpoint in Nodes(NodeTypes.Endpoint))
        {
            var em = Meta(endpoint);
            var exposes = Index.In(endpoint.Id, EdgeTypes.Exposes).ToList();
            var tables = TablesReached(endpoint.Id);
            foreach (var e in exposes)
            {
                var meta = EdgeMeta(e);
                var handlerKind = Str(meta, "handlerKind") ?? "";
                var traced = handlerKind != "Lambda";
                var reached = traced ? Engine.Callees(e.SourceId).Hits : [];
                List<string> TypesOf(string role) => reached.Select(h => Index.ContainingTypeOf(h.NodeId)).OfType<string>()
                    .Where(t => Index.Is(t, role)).Select(Index.Label).Distinct().Order(StringComparer.Ordinal).ToList();

                endpoints.Add(new EndpointEntry(endpoint.Id, Str(em, "httpMethod") ?? "", Str(em, "route") ?? "", Str(meta, "source") ?? "",
                    traced ? Index.Label(e.SourceId) : $"lambda in {Index.Label(e.SourceId)}", handlerKind,
                    Index.ContainingTypeOf(e.SourceId) is { } owner ? Index.Label(owner) : null,
                    traced, TypesOf(NodeTypes.Service), TypesOf(NodeTypes.Repository), traced ? tables : [], CalledByFrontend(endpoint.Id)));
            }
            if (exposes.Count == 0)
                endpoints.Add(new EndpointEntry(endpoint.Id, Str(em, "httpMethod") ?? "", Str(em, "route") ?? "", "", "", "", null, false, [], [], [], CalledByFrontend(endpoint.Id)));
        }
        endpoints = endpoints.OrderBy(e => e.Route, StringComparer.Ordinal).ThenBy(e => e.HttpMethod, StringComparer.Ordinal).ThenBy(e => e.Handler, StringComparer.Ordinal).ToList();

        var services = Nodes(NodeTypes.Service, NodeTypes.Interface).Where(n => Index.Role(n.Id) == NodeTypes.Service).Select(n =>
        {
            var isInterface = n.Type == NodeTypes.Interface;
            var bound = isInterface
                ? Index.Out(n.Id, EdgeTypes.BindsTo).Select(e => $"{Index.Label(e.TargetId)} ({Str(EdgeMeta(e), "lifetime")})")
                : Index.In(n.Id, EdgeTypes.BindsTo).Select(e => $"{Index.Label(e.SourceId)} ({Str(EdgeMeta(e), "lifetime")})");
            var usedBy = Index.In(n.Id, EdgeTypes.Uses).Where(e => Index.IsType(e.SourceId)).Select(e => Index.Label(e.SourceId));
            return new ServiceEntry(n.Id, Index.Label(n.Id), isInterface ? "Interface" : "Class", RoleEvidence(n),
                bound.Distinct().Order(StringComparer.Ordinal).ToList(), usedBy.Distinct().Order(StringComparer.Ordinal).ToList());
        }).OrderBy(s => s.Name, StringComparer.Ordinal).ToList();

        var gaps = new List<CoverageGap>();
        foreach (var e in endpoints.Where(e => e.HandlerKind == "Lambda"))
            gaps.Add(new("Lambda handler", $"{e.HttpMethod} {e.Route}",
                $"the handler is a {e.Handler}; its calls are not separated from the enclosing method, so services and tables are not traced"));
        foreach (var e in endpoints.Where(e => e.Source.Length == 0))
            gaps.Add(new("Endpoint", $"{e.HttpMethod} {e.Route}", "no handler is linked to this endpoint"));
        gaps.Add(new("Interface dispatch", "services, repositories and tables reached",
            "calls through interfaces are followed to the in-solution implementations of the receiver type (DI binding is not required); other run-time implementations (mocks, decorators, reflection) are not known"));
        if (!HasDatabase)
            gaps.Add(new("Database", "tables reached", "no database was analyzed in this scan, so endpoint data access is not shown"));
        if (HasFrontend)
        {
            var uncalled = endpoints.Count(e => e.CalledByFrontend is { Count: 0 });
            if (uncalled > 0)
                gaps.Add(new("Frontend", $"{uncalled} endpoint(s) called by no frontend code",
                    "only HttpClient calls with statically known URLs are linked; fetch() calls, run-time URLs and other clients (mobile, other services) are not seen"));
        }

        return new ApiReport(Header, controllers, endpoints, services, Coverage(["Relationships", "ApiSurface", "Links"], gaps));
    }

    /// <summary>Frontend methods calling the endpoint (CALLS_API), or null when the scan has no frontend.</summary>
    private List<string>? CalledByFrontend(string endpointId)
        => HasFrontend
            ? Index.In(endpointId, EdgeTypes.CallsApi).Select(e => Index.Label(e.SourceId) + (e.Confidence == Confidence.Medium ? " (medium)" : ""))
                .Distinct().Order(StringComparer.Ordinal).ToList()
            : null;

    private List<string> TablesReached(string endpointId)
        => Engine.FlowPaths(endpointId).Paths
            .GroupBy(p => Index.Label(p.TableId), StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Key} ({string.Join(", ", g.Select(p => p.Access).Distinct().Order(StringComparer.Ordinal))})")
            .ToList();

    // ================================================================== 4. Database

    public DatabaseReport Database()
    {
        var tables = Nodes(NodeTypes.Table).Select(t =>
        {
            var pk = Meta(t).TryGetProperty("primaryKey", out var p) && p.ValueKind == JsonValueKind.Object ? Strs(p, "columns") : [];
            return new TableEntry(t.Id, t.Name, pk, Columns(t.Id, pk), Readers(t.Id), Writers(t.Id));
        }).OrderBy(t => t.Name, StringComparer.Ordinal).ToList();

        var views = Nodes(NodeTypes.View).Select(v => new ViewEntry(v.Id, v.Name, Str(Meta(v), "analyzability") ?? "", Columns(v.Id, []),
            ObjectsRead(v.Id), Readers(v.Id))).OrderBy(v => v.Name, StringComparer.Ordinal).ToList();

        ModuleEntry Module(GraphNode n) => new(n.Id, n.Name, Str(Meta(n), "analyzability") ?? "",
            Array(Meta(n), "parameters").Select(p => $"{Str(p, "name")} {Str(p, "dataType")}{(Bool(p, "isOutput") ? " OUTPUT" : "")}").ToList(),
            ObjectsRead(n.Id),
            Index.Out(n.Id, EdgeTypes.Writes).Where(e => Index.Is(e.TargetId, NodeTypes.Table, NodeTypes.View))
                .Select(e => $"{Index.Label(e.TargetId)} ({e.Key})").Distinct().Order(StringComparer.Ordinal).ToList(),
            Index.Out(n.Id, EdgeTypes.Calls).Select(e => Index.Label(e.TargetId)).Distinct().Order(StringComparer.Ordinal).ToList(),
            Index.In(n.Id, EdgeTypes.Executes, EdgeTypes.Calls).Select(e => Index.Label(e.SourceId)).Distinct().Order(StringComparer.Ordinal).ToList());

        var procedures = Nodes(NodeTypes.StoredProcedure).Select(Module).OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
        var functions = Nodes(NodeTypes.Function).Select(Module).OrderBy(m => m.Name, StringComparer.Ordinal).ToList();

        var foreignKeys = Edges(EdgeTypes.References).Where(e => Index.Is(e.SourceId, NodeTypes.Table) && Index.Is(e.TargetId, NodeTypes.Table)).Select(e =>
        {
            var m = EdgeMeta(e);
            var notes = new List<string>();
            if (Bool(m, "isDisabled")) notes.Add("disabled");
            if (Bool(m, "isNotTrusted")) notes.Add("not trusted");
            return new ForeignKeyEntry(Str(m, "foreignKey") ?? e.Key, Index.Label(e.SourceId), Index.Label(e.TargetId),
                Array(m, "columns").Select(c => $"{Str(c, "fromColumn")} -> {Str(c, "toColumn")}").ToList(), Str(m, "onDelete"), Str(m, "onUpdate"), notes);
        }).OrderBy(f => f.Name, StringComparer.Ordinal).ToList();

        var mappings = Edges(EdgeTypes.MapsTo)
            .Select(e => new EntityMapping(Index.Label(e.SourceId), Index.Label(e.TargetId), Str(EdgeMeta(e), "rule") ?? "", e.Confidence))
            .OrderBy(m => m.Table, StringComparer.Ordinal).ThenBy(m => m.Entity, StringComparer.Ordinal).ToList();

        var codeEdges = CodeDataEdges().ToList();
        var access = codeEdges.Select(e =>
        {
            var m = EdgeMeta(e);
            var kind = e.Type == EdgeTypes.Writes ? $"WRITES {Str(m, "operation") ?? e.Key.Split(':')[0]}" : e.Type;
            return new CodeAccess(Index.Label(e.SourceId), Index.Label(e.TargetId), kind, Str(m, "technology") ?? "", Str(m, "via") ?? "", e.Confidence);
        }).OrderBy(a => a.Member, StringComparer.Ordinal).ThenBy(a => a.Object, StringComparer.Ordinal).ThenBy(a => a.Access, StringComparer.Ordinal).ToList();

        // Reachable from code: direct accesses, EF mappings, and everything the executed/called modules read, write or call.
        var reached = new HashSet<string>(codeEdges.Select(e => e.TargetId).Concat(Edges(EdgeTypes.MapsTo).Select(e => e.TargetId)), StringComparer.Ordinal);
        var queue = new Queue<string>(reached);
        while (queue.Count > 0)
        {
            foreach (var e in Index.Out(queue.Dequeue(), EdgeTypes.Reads, EdgeTypes.Writes, EdgeTypes.Calls).Where(e => Index.Is(e.TargetId, DataObjectTypes)))
            {
                if (reached.Add(e.TargetId))
                    queue.Enqueue(e.TargetId);
            }
        }
        var unreferenced = Nodes(DataObjectTypes).Where(n => !reached.Contains(n.Id)).Select(n => $"{n.Name} ({n.Type})").Order(StringComparer.Ordinal).ToList();

        var totals = new List<Count>
        {
            new("Tables", tables.Count),
            new("Views", views.Count),
            new("Stored procedures", procedures.Count),
            new("Functions", functions.Count),
            new("Columns", Nodes(NodeTypes.Column).Count()),
            new("Foreign keys", foreignKeys.Count),
            new("EF entity mappings", mappings.Count),
            new("C# data accesses", access.Count),
            new("Modules not fully analyzable", Nodes(ModuleTypes).Count(n => Str(Meta(n), "analyzability") is { } a && a != "Full")),
            new("Objects not referenced by code", unreferenced.Count),
        };

        return new DatabaseReport(Header, totals, tables, views, procedures, functions, foreignKeys, mappings, access, unreferenced,
            Coverage(["Database", "SqlModules", "Links"], DatabaseGaps()));
    }

    private IEnumerable<GraphEdge> CodeDataEdges()
        => Edges(EdgeTypes.Executes, EdgeTypes.Reads, EdgeTypes.Writes)
            .Where(e => Index.Is(e.SourceId, NodeTypes.Method) && Index.Is(e.TargetId, DataObjectTypes));

    private List<ColumnEntry> Columns(string ownerId, IReadOnlyList<string> primaryKey)
        => Index.Out(ownerId, EdgeTypes.Contains).Where(e => Index.Is(e.TargetId, NodeTypes.Column)).Select(e => Index.Node(e.TargetId))
            .OrderBy(c => Int(Meta(c), "ordinal"))
            .Select(c =>
            {
                var m = Meta(c);
                var notes = new List<string>();
                if (primaryKey.Contains(c.Name)) notes.Add("PK");
                if (m.TryGetProperty("identity", out var identity) && identity.ValueKind != JsonValueKind.Null) notes.Add("identity");
                if (Str(m, "computed") is { } computed) notes.Add($"computed {computed}{(Bool(m, "isPersisted") ? " persisted" : "")}");
                if (Str(m, "default") is { } def) notes.Add($"default {def}");
                notes.AddRange(Index.Out(c.Id, EdgeTypes.References).Where(r => Index.Is(r.TargetId, NodeTypes.Column)).Select(r => $"FK -> {Index.Label(r.TargetId)}"));
                return new ColumnEntry(c.Name, Str(m, "dataType") ?? "", Bool(m, "isNullable"), notes);
            }).ToList();

    private List<string> Readers(string objectId)
        => Index.In(objectId, EdgeTypes.Reads).Select(e => Index.Label(e.SourceId)).Distinct().Order(StringComparer.Ordinal).ToList();

    private List<string> Writers(string objectId)
        => Index.In(objectId, EdgeTypes.Writes).Select(e => $"{Index.Label(e.SourceId)} ({Str(EdgeMeta(e), "operation") ?? e.Key.Split(':')[0]})")
            .Distinct().Order(StringComparer.Ordinal).ToList();

    private List<string> ObjectsRead(string moduleId)
        => Index.Out(moduleId, EdgeTypes.Reads).Where(e => Index.Is(e.TargetId, NodeTypes.Table, NodeTypes.View, NodeTypes.Function))
            .Select(e => Index.Label(e.TargetId)).Distinct().Order(StringComparer.Ordinal).ToList();

    // ================================================================== 6. Frontend

    /// <summary>
    /// The frontend and how it reaches the backend: apps, screens (routes) with the endpoints and tables they reach, components,
    /// services and their HTTP calls, every HTTP call with its link status, and backend endpoints no frontend code calls.
    /// </summary>
    public FrontendReport Frontend()
    {
        var apps = FrontendNodes(NodeTypes.FrontendApp).Select(a =>
        {
            var m = Meta(a);
            var configurations = Array(m, "configurations").Select(c =>
            {
                var replacements = Array(c, "fileReplacements").Count;
                return replacements == 0 ? Str(c, "name") ?? "" : $"{Str(c, "name")} ({replacements} file replacement(s))";
            }).ToList();
            return new FrontendAppEntry(a.Id, a.Name, Str(m, "builder"), Str(m, "angular"), Str(m, "defaultConfiguration"), configurations);
        }).ToList();

        var screens = FrontendNodes(NodeTypes.ClientRoute).Select(r =>
        {
            var m = Meta(r);
            var showsEdge = Index.Out(r.Id, EdgeTypes.RoutesTo).FirstOrDefault();
            var shows = showsEdge is null ? (Str(m, "loadChildren") is { } lc ? $"lazy children {Short(lc)}" : "children only")
                : showsEdge.Key switch
                {
                    "redirect" => $"redirect -> {Index.Label(showsEdge.TargetId)}",
                    "lazy" => $"lazy {Index.Label(showsEdge.TargetId)}",
                    _ => Index.Label(showsEdge.TargetId),
                };
            var guards = Index.Out(r.Id, EdgeTypes.Uses).Select(e => $"{e.Key} {Index.Label(e.TargetId)}").ToList();
            var paths = Engine.ScreenPaths(r.Id);
            var endpoints = paths.ApiPaths.Select(p => $"{Index.Label(p.EndpointId)} ({p.Confidence})").ToList();
            var tables = paths.DataPaths.SelectMany(d => d.Paths).GroupBy(p => Index.Label(p.TableId), StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => $"{g.Key} ({string.Join(", ", g.Select(p => p.Access).Distinct().Order(StringComparer.Ordinal))})").ToList();
            return new ScreenEntry(r.Id, Index.Label(r.Id), shows, guards, endpoints, tables);
        }).OrderBy(x => x.Route, StringComparer.Ordinal).ToList();

        var components = FrontendNodes(NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe).Select(c =>
        {
            var m = Meta(c);
            var template = m.TryGetProperty("template", out var t) && t.ValueKind == JsonValueKind.Object
                ? (Bool(t, "inline") ? $"inline (line {Int(t, "line")})" : Str(t, "path")) : null;
            var renders = Index.Out(c.Id, EdgeTypes.Renders).Select(e => Index.Label(e.TargetId))
                .Concat(Array(m, "externalRenders").Select(x => $"{Str(x, "name")} ({Str(x, "module")})"))
                .Concat(Index.Out(c.Id, EdgeTypes.Uses).Where(e => e.Key == "pipe").Select(e => $"{Index.Label(e.TargetId)} (pipe)"))
                .Concat(Array(m, "externalPipes").Select(x => $"{Str(x, "pipe")} ({Str(x, "module")})"))
                .Distinct().ToList();
            var injects = Index.Out(c.Id, EdgeTypes.Injects).Select(e => Index.Label(e.TargetId))
                .Concat(Array(m, "externalInjections").Select(x => $"{Str(x, "token")} ({Str(x, "module")})")).Distinct().ToList();
            var shownBy = Index.In(c.Id, EdgeTypes.Bootstraps).Select(e => $"bootstrap ({Index.Label(e.SourceId)})")
                .Concat(Index.In(c.Id, EdgeTypes.RoutesTo).Select(e => $"route {Index.Label(e.SourceId)}"))
                .Concat(Index.In(c.Id, EdgeTypes.Renders).Select(e => Index.Label(e.SourceId))).Distinct().ToList();
            return new ComponentEntry(c.Id, c.Name, c.Type, Str(m, "selector") ?? Str(m, "pipeName"), template, renders, injects, shownBy);
        }).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();

        var httpCalls = new List<HttpCallEntry>();
        foreach (var e in _graph.Edges.Where(e => e.Type == EdgeTypes.CallsApi))
        {
            var m = EdgeMeta(e);
            httpCalls.Add(new HttpCallEntry(Index.Label(e.SourceId), e.Key.Length == 0 ? null : e.Key, Str(m, "url") ?? "", Index.Label(e.TargetId), "Linked",
                e.Confidence, Strs(m, "reasons"), Array(m, "lines").Select(l => l.GetInt32()).ToList()));
        }
        foreach (var n in FrontendNodes(NodeTypes.Method, NodeTypes.Variable))
        {
            foreach (var h in Array(Meta(n), "http"))
            {
                var client = Str(h, "client");
                httpCalls.Add(new HttpCallEntry(Index.Label(n.Id) + (client is null ? "" : $" ({client})"), Str(h, "method"), Str(h, "url") ?? "", null,
                    Str(h, "status") ?? "", null, Strs(h, "reasons"), [Int(h, "line")]));
            }
        }
        httpCalls = httpCalls.OrderBy(c => c.Caller, StringComparer.Ordinal).ThenBy(c => c.Lines.FirstOrDefault()).ToList();

        var services = FrontendNodes(NodeTypes.ClientService).Select(sv =>
        {
            var members = new HashSet<string>(Index.Out(sv.Id, EdgeTypes.Contains).Select(e => Index.Label(e.TargetId)), StringComparer.Ordinal);
            var calls = httpCalls.Where(c => members.Contains(c.Caller.Split(' ')[0]))
                .Select(c => $"{c.Caller[(c.Caller.IndexOf('.') + 1)..]}: {c.Method ?? "?"} {c.Url} -> {c.Endpoint ?? c.Status}{(c.Confidence is { } conf ? $" ({conf})" : "")}").ToList();
            var injectedBy = Index.In(sv.Id, EdgeTypes.Injects).Select(e => Index.Label(e.SourceId)).Distinct().Order(StringComparer.Ordinal).ToList();
            return new ClientServiceEntry(sv.Id, sv.Name, Str(Meta(sv), "providedIn"), calls, injectedBy);
        }).OrderBy(x => x.Name, StringComparer.Ordinal).ToList();

        var unused = HasFrontend ? Engine.UnusedEndpoints(out _).Select(Index.Label).ToList() : [];

        var gaps = new List<CoverageGap>();
        if (!HasFrontend)
            gaps.Add(new("Frontend", "the whole frontend", "no frontend was analyzed in this scan (FrontendPath not set, or the analyzer could not run: see diagnostics)"));
        foreach (var g in httpCalls.Where(c => c.Status != "Linked").GroupBy(c => c.Status).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            gaps.Add(new("HTTP call not linked", $"{g.Count()} x {g.Key}", g.Key switch
            {
                "NotLinked" => "fetch() calls are detected but not linked to endpoints",
                "Unresolved" => "the URL is not statically known (its start or host is a run-time value)",
                "Unmatched" => "the path matches no backend endpoint (a missing endpoint, or a URL the build configuration changes)",
                "MethodMismatch" => "the path matches endpoints, but none accepts the HTTP method",
                _ => g.Key,
            }));
        }
        var medium = httpCalls.Count(c => c.Confidence == Confidence.Medium);
        if (medium > 0)
            gaps.Add(new("HTTP link not fully verified", $"{medium} call(s) linked with medium confidence", "see each call's reasons (e.g. a string value against an int route constraint)"));
        foreach (var n in FrontendNodes(NodeTypes.Variable, NodeTypes.Method, NodeTypes.ClientService).Where(n => Bool(Meta(n), "rewritesUrls")))
            gaps.Add(new("URL rewriting", Index.Label(n.Id), "an interceptor rewrites request URLs (req.clone({ url })); requests may reach other endpoints than linked"));
        var navigations = _graph.Nodes.Where(n => GraphIndex.IsFrontend(n.Id)).SelectMany(n => Array(Meta(n), "navigations").Select(x => (n, x))).ToList();
        if (navigations.Count > 0)
            gaps.Add(new("Navigation not resolved", $"{navigations.Count} navigation(s)", "relative, dynamic or unmatched router.navigate / routerLink targets (kept in node metadata)"));
        var syntactic = _graph.Nodes.Count(n => GraphIndex.IsFrontend(n.Id) && Str(Meta(n), "confidence") == Confidence.Medium);
        if (syntactic > 0)
            gaps.Add(new("Angular without type information", $"{syntactic} class(es)", "recognized from import declarations only (node_modules missing): confidence medium"));

        return new FrontendReport(Header, _scan.FrontendPath, _scan.FrontendConfiguration, apps, screens, components, services, httpCalls, unused,
            Coverage(["Frontend", "FrontendLinks"], gaps));

        static string Short(string id) => id.Contains('#', StringComparison.Ordinal) ? id[(id.IndexOf('#', StringComparison.Ordinal) + 1)..] : id;
    }

    // ================================================================== 5. Impact

    public ImpactReport Impact(string nodeId, int maxDepth = QueryEngine.DefaultDepth)
    {
        if (!Index.Contains(nodeId))
            throw new ArgumentException($"Node '{nodeId}' is not in scan {_scan.Id}.");
        var impact = Engine.Impact(nodeId, maxDepth);

        var groups = impact.Groups.Select(g => new ImpactGroup(g.NodeType, g.Hits
                .OrderBy(h => h.Depth).ThenBy(h => h.Label, StringComparer.Ordinal).ThenBy(h => h.NodeId, StringComparer.Ordinal)
                .Select(h => new ImpactEntry(h.NodeId, h.Label, h.Depth, h.Flags, h.Details, RenderPath(Index, nodeId, h.Path), h.Path)).ToList()))
            .ToList();

        string[] headline = [NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository, NodeTypes.StoredProcedure, NodeTypes.Table];
        var counts = headline.Select(t => new Count(t, groups.FirstOrDefault(g => g.NodeType == t)?.Entries.Count ?? 0))
            .Concat(groups.Where(g => !headline.Contains(g.NodeType)).Select(g => new Count(g.NodeType, g.Entries.Count)))
            .ToList();

        var gaps = new List<CoverageGap>();
        foreach (var id in impact.Unanalyzable)
            gaps.Add(new("Dynamic SQL", Index.Label(id), $"{Index.Node(id).Type} is only partly analyzed (analyzability {Str(Meta(Index.Node(id)), "analyzability")}); whether it is affected is unknown"));
        if (impact.Traversal.Truncated)
            gaps.Add(new("Depth limit", $"depth {maxDepth}", "the traversal stopped at the depth limit; more nodes may be affected"));
        var possible = impact.Traversal.Hits.Count(h => (h.Flags & (ResultFlags.ViaInterface | ResultFlags.ViaImplementation)) != 0);
        if (possible > 0)
            gaps.Add(new("Interface dispatch", $"{possible} result(s) flagged ViaInterface/ViaImplementation",
                "reached through interface or virtual dispatch: affected if the run-time implementation is the in-solution one (narrowed by receiver type)"));
        var tableLevel = impact.Traversal.Hits.Count(h => h.Flags.HasFlag(ResultFlags.TableLevel));
        if (tableLevel > 0)
            gaps.Add(new("Table-level access", $"{tableLevel} result(s) flagged TableLevel", "the access names no columns (EF entity access, DELETE, SELECT *); it may or may not touch the column"));
        foreach (var h in impact.Traversal.Hits.Where(h => h.NodeType == NodeTypes.Endpoint))
        {
            var exposes = h.Path.LastOrDefault(s => s.EdgeType == EdgeTypes.Exposes);
            var edge = exposes is null ? null : Index.Out(exposes.FromId, EdgeTypes.Exposes).FirstOrDefault(e => e.TargetId == h.NodeId);
            if (edge is not null && Str(EdgeMeta(edge), "handlerKind") == "Lambda")
                gaps.Add(new("Lambda handler", h.Label, $"exposed by a lambda inside {Index.Label(edge.SourceId)}; calls of the enclosing method are attributed to it, so this may be a false positive"));
        }
        if (!HasDatabase)
            gaps.Add(new("Database", "data objects", "no database was analyzed in this scan, so procedures, tables and views are not assessed"));

        return new ImpactReport(Header, new ImpactTarget(nodeId, Index.Node(nodeId).Type, Index.Label(nodeId)), maxDepth, counts, groups,
            impact.Unanalyzable.Select(Index.Label).ToList(),
            impact.Traversal.Cycles.Select(c => string.Join(" -> ", c.NodeIds.Select(Index.Label))).ToList(),
            impact.Traversal.Truncated,
            Coverage(AllLayers, gaps));
    }

    /// <summary><c>A -CALLS-&gt; B &lt;-IMPLEMENTS- C</c>: forward edges as <c>-T-&gt;</c>, edges walked backwards as <c>&lt;-T-</c>.</summary>
    public static string RenderPath(GraphIndex index, string start, IReadOnlyList<PathStep> steps)
    {
        var text = new System.Text.StringBuilder(index.Label(steps.Count > 0 ? steps[0].FromId : start));
        foreach (var s in steps)
            text.Append(s.Direction == StepDirection.Forward ? $" -{s.EdgeType}-> " : $" <-{s.EdgeType}- ").Append(index.Label(s.ToId));
        return text.ToString();
    }

    // ================================================================== coverage

    private bool HasDatabase => _scan.DatabaseName is not null || Nodes(NodeTypes.Table).Any();

    private CoverageSection Coverage(string[] layers, IEnumerable<CoverageGap> gaps)
    {
        static int Severity(string s) => s switch { "Error" => 0, "Warning" => 1, "Info" => 2, _ => 3 };
        var diagnostics = _graph.Diagnostics.Where(d => layers.Contains(d.Layer))
            .OrderBy(d => System.Array.IndexOf(AllLayers, d.Layer)).ThenBy(d => Severity(d.Severity)).ThenBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .Select(d => new ReportDiagnostic(d.Layer, d.Severity, d.Code, d.Message, d.Location)).ToList();
        return new CoverageSection(layers, gaps.ToList(), diagnostics);
    }

    private IEnumerable<CoverageGap> CodeGaps()
    {
        foreach (var p in Nodes(NodeTypes.Project).Where(p => Str(Meta(p), "skipped") is not null).OrderBy(p => p.Name, StringComparer.Ordinal))
            yield return new("Project", p.Name, $"not analyzed: {Str(Meta(p), "skipped")} ({Str(Meta(p), "detail")})");

        foreach (var d in _graph.Diagnostics.Where(d => d.Code == DiagnosticCodes.GeneratedCodeExcluded).OrderBy(d => d.Message, StringComparer.Ordinal))
            yield return new("Generated code", ProjectName(d.ProjectId), d.Message);

        foreach (var m in Nodes(NodeTypes.Method).Where(m => Bool(Meta(m), "synthesized")).OrderBy(m => Index.Label(m.Id), StringComparer.Ordinal))
            yield return new("Compiler-synthesized member", Index.Label(m.Id), "no source: it is a call target only and its body is not analyzed");

        var external = Nodes(NodeTypes.Method).SelectMany(m => Array(Meta(m), "externalCalls")).ToList();
        if (external.Count > 0)
        {
            yield return new("External calls", $"{external.Sum(x => Int(x, "sites"))} call sites to {external.Select(x => Str(x, "documentationId")).Distinct().Count()} external members",
                "calls into framework and package assemblies are recorded on the calling member but are not followed (external code is not analyzed)");
        }

        foreach (var g in _graph.Diagnostics.Where(d => d.Layer == "Relationships").GroupBy(d => d.Code).OrderBy(g => g.Key, StringComparer.Ordinal))
            yield return new("Unresolved calls", $"{g.Count()} x {g.Key}", "dynamic, delegate, reflection or function-pointer calls whose targets are not known statically (see diagnostics)");
    }

    private IEnumerable<CoverageGap> DatabaseGaps()
    {
        if (!HasDatabase)
        {
            yield return new("Database", "all database objects", "no database was analyzed in this scan (no connection configured or available)");
            yield break;
        }

        foreach (var n in Nodes(ModuleTypes).Where(n => Str(Meta(n), "analyzability") is { } a && a != "Full").OrderBy(n => n.Name, StringComparer.Ordinal))
        {
            var why = _graph.Diagnostics.Where(d => d.Layer == "SqlModules" && d.Message.Contains($"'{n.Name}'", StringComparison.Ordinal))
                .Select(d => d.Message).Order(StringComparer.Ordinal).ToList();
            yield return new("Dynamic SQL", n.Name, $"analyzability {Str(Meta(n), "analyzability")}" + (why.Count > 0 ? ": " + string.Join(" ", why) : ""));
        }

        foreach (var d in _graph.Diagnostics.Where(d => d.Layer == "Links" && d.Severity != "Info").OrderBy(d => d.Location, StringComparer.Ordinal).ThenBy(d => d.Message, StringComparer.Ordinal))
            yield return new("SQL built at run time", d.Location ?? ProjectName(d.ProjectId), d.Message);

        var inferred = _graph.Edges.Where(e => e.Confidence != Confidence.High && e.Type is EdgeTypes.MapsTo or EdgeTypes.Reads or EdgeTypes.Writes or EdgeTypes.Executes)
            .GroupBy(e => e.Type).OrderBy(g => g.Key, StringComparer.Ordinal);
        foreach (var g in inferred)
            yield return new("Inferred by convention", $"{g.Count()} {g.Key} edge(s) at {string.Join("/", g.Select(e => e.Confidence).Distinct().Order(StringComparer.Ordinal))} confidence",
                "EF Core mappings and entity accesses follow EF conventions (DbSet names, entity types), not SQL text; columns touched are not known");
    }

    // ================================================================== graph helpers

    /// <summary>Backend and database nodes (the solution and database reports); frontend nodes (IDs "fe...") are reported separately.</summary>
    private IEnumerable<GraphNode> Nodes(params string[] types)
        => _graph.Nodes.Where(n => types.Contains(n.Type) && !GraphIndex.IsFrontend(n.Id)).OrderBy(n => n.Id, StringComparer.Ordinal);

    private IEnumerable<GraphEdge> Edges(params string[] types)
        => _graph.Edges.Where(e => types.Contains(e.Type) && !GraphIndex.IsFrontend(e.SourceId) && !GraphIndex.IsFrontend(e.TargetId));

    private IEnumerable<GraphNode> FrontendNodes(params string[] types)
        => _graph.Nodes.Where(n => types.Contains(n.Type) && GraphIndex.IsFrontend(n.Id)).OrderBy(n => n.Id, StringComparer.Ordinal);

    private bool HasFrontend => _graph.Nodes.Any(n => n.Type == NodeTypes.FrontendApp);

    private string ProjectName(string? projectId)
        => projectId is not null && Index.Contains(GraphBuilder.Ids.Project(projectId)) ? Index.Node(GraphBuilder.Ids.Project(projectId)).Name : projectId ?? "";

    private string RoleEvidence(GraphNode n)
        => Meta(n).TryGetProperty("role", out var r) && r.ValueKind == JsonValueKind.Object
            ? $"{Str(r, "rule")} ({Str(r, "confidence")}): {Str(r, "evidence")}"
            : "";

    private static string? Location(GraphNode n) => n.File is null ? null : n.Line is { } line ? $"{n.File}:{line}" : n.File;

    private static string? EdgeLocation(JsonElement m)
        => m.TryGetProperty("location", out var l) && l.ValueKind == JsonValueKind.Object ? $"{Str(l, "path")}:{Int(l, "startLine")}" : null;

    private JsonElement Meta(GraphNode n)
    {
        if (!_meta.TryGetValue(n.Id, out var element))
        {
            using var doc = JsonDocument.Parse(n.MetadataJson);
            _meta[n.Id] = element = doc.RootElement.Clone();
        }
        return element;
    }

    private static JsonElement EdgeMeta(GraphEdge e)
    {
        using var doc = JsonDocument.Parse(e.MetadataJson);
        return doc.RootElement.Clone();
    }

    private static string? Str(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool Bool(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    private static int Int(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;

    private static List<string> Strs(JsonElement e, string name) => Array(e, name).Select(x => x.GetString() ?? "").ToList();

    private static List<JsonElement> Array(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToList() : [];
}
