using System.Text.Json;
using AppGraph.Core.Graph;

namespace AppGraph.Query;

/// <summary>In-memory adjacency over one scan's graph: outgoing/incoming edges per node, plus derived facts (containers, roles,
/// subtyping, labels). Built once; all lists are ordinally sorted so every traversal is deterministic.</summary>
public sealed class GraphIndex
{
    private static readonly HashSet<string> TypeNodeTypes =
    [
        NodeTypes.Class, NodeTypes.Interface, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository,
        // Frontend (Stage 7): classes with members, like the backend's.
        NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe, NodeTypes.NgModule, NodeTypes.ClientService,
    ];

    private static readonly HashSet<string> DisplayTypes = [NodeTypes.Component, NodeTypes.Directive, NodeTypes.Pipe];

    /// <summary>A frontend class that is displayed (component, directive, pipe): what it shows affects the screens using it.</summary>
    public bool IsDisplayed(string id) => _nodes.TryGetValue(id, out var n) && DisplayTypes.Contains(n.Type);

    /// <summary>Frontend nodes have IDs starting with "fe" (fe:, fe-app:, fe-route:).</summary>
    public static bool IsFrontend(string id) => id.StartsWith("fe", StringComparison.Ordinal);

    private readonly Dictionary<string, GraphNode> _nodes;
    private readonly Dictionary<string, List<GraphEdge>> _out = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<GraphEdge>> _in = new(StringComparer.Ordinal);
    private readonly Dictionary<GraphEdge, string?> _receivers = [];
    private readonly Dictionary<(string, string), bool> _subtype = [];
    private readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);

    public GraphIndex(CodeGraph graph)
    {
        Graph = graph;
        _nodes = graph.Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        foreach (var e in graph.Edges)
        {
            List(_out, e.SourceId).Add(e);
            List(_in, e.TargetId).Add(e);
        }
        foreach (var list in _in.Values)
            list.Sort((a, b) => string.CompareOrdinal($"{a.Type}\0{a.SourceId}\0{a.Key}", $"{b.Type}\0{b.SourceId}\0{b.Key}"));
    }

    public CodeGraph Graph { get; }

    public IReadOnlyDictionary<string, GraphNode> Nodes => _nodes;

    public GraphNode Node(string id) => _nodes[id];

    public bool Contains(string id) => _nodes.ContainsKey(id);

    public IEnumerable<GraphEdge> Out(string id, params string[] types)
        => (_out.GetValueOrDefault(id) ?? []).Where(e => types.Length == 0 || types.Contains(e.Type));

    public IEnumerable<GraphEdge> In(string id, params string[] types)
        => (_in.GetValueOrDefault(id) ?? []).Where(e => types.Length == 0 || types.Contains(e.Type));

    public static bool IsTypeNode(GraphNode node) => TypeNodeTypes.Contains(node.Type);

    public bool IsType(string id) => _nodes.TryGetValue(id, out var n) && IsTypeNode(n);

    public bool Is(string id, params string[] types) => _nodes.TryGetValue(id, out var n) && types.Contains(n.Type);

    /// <summary>The node that CONTAINS this one (member → type, local function → member, column → table, ...).</summary>
    public string? ContainerOf(string id) => In(id, EdgeTypes.Contains).FirstOrDefault()?.SourceId;

    /// <summary>The type that (transitively) contains a member or local function.</summary>
    public string? ContainingTypeOf(string id)
    {
        for (var current = ContainerOf(id); current is not null; current = ContainerOf(current))
        {
            if (IsType(current))
                return current;
        }
        return null;
    }

    /// <summary>Role of a type node: its node type when it is a role type, else the role hint in its metadata (interfaces).</summary>
    public string? Role(string id)
    {
        if (!_nodes.TryGetValue(id, out var node))
            return null;
        if (node.Type is NodeTypes.Controller or NodeTypes.Service or NodeTypes.Repository)
            return node.Type;
        using var doc = JsonDocument.Parse(node.MetadataJson);
        return doc.RootElement.TryGetProperty("role", out var role) && role.TryGetProperty("role", out var value) ? value.GetString() : null;
    }

    /// <summary>The receiver static type (node ID) recorded on a CALLS edge, or null.</summary>
    public string? Receiver(GraphEdge callEdge)
    {
        if (!_receivers.TryGetValue(callEdge, out var receiver))
        {
            using var doc = JsonDocument.Parse(callEdge.MetadataJson);
            receiver = doc.RootElement.TryGetProperty("receiverTypeId", out var value) ? value.GetString() : null;
            _receivers[callEdge] = receiver;
        }
        return receiver;
    }

    public string? Metadata(GraphEdge edge, string property)
    {
        using var doc = JsonDocument.Parse(edge.MetadataJson);
        return doc.RootElement.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    /// <summary>Reflexive, transitive subtyping over INHERITS/IMPLEMENTS between type nodes.</summary>
    public bool IsSubtypeOf(string typeId, string ancestorId)
    {
        if (typeId == ancestorId)
            return true;
        if (_subtype.TryGetValue((typeId, ancestorId), out var cached))
            return cached;

        var seen = new HashSet<string>(StringComparer.Ordinal) { typeId };
        var queue = new Queue<string>([typeId]);
        var result = false;
        while (queue.Count > 0 && !result)
        {
            foreach (var e in Out(queue.Dequeue(), EdgeTypes.Inherits, EdgeTypes.Implements).Where(e => IsType(e.TargetId)))
            {
                if (e.TargetId == ancestorId)
                {
                    result = true;
                    break;
                }
                if (seen.Add(e.TargetId))
                    queue.Enqueue(e.TargetId);
            }
        }
        _subtype[(typeId, ancestorId)] = result;
        return result;
    }

    /// <summary>Human-readable label: <c>OrderService.PlaceOrderAsync(int, int, int)</c>, <c>dbo.Products</c>, <c>GET /api/x</c>.</summary>
    public string Label(string id)
    {
        if (_labels.TryGetValue(id, out var label))
            return label;
        if (!_nodes.TryGetValue(id, out var node))
            return id;

        label = node.Type switch
        {
            // Compiler-synthesized call targets (implicit constructors) are named by documentation ID: show C# instead.
            NodeTypes.Method when node.Name.StartsWith("M:", StringComparison.Ordinal) && ContainingTypeOf(id) is { } type
                => $"{TypeLabel(type)}.{SynthesizedName(node.Name, TypeLabel(type))} (implicit)",
            NodeTypes.Method when ContainingTypeOf(id) is { } type => $"{TypeLabel(type)}.{node.Name}",
            NodeTypes.Column when ContainerOf(id) is { } table => $"{Node(table).Name}.{node.Name}",
            // Route IDs are unique where names are not (an empty-path child shares its parent's path: /admin and /admin#2).
            NodeTypes.ClientRoute => id[(id.IndexOf('|', StringComparison.Ordinal) + 1)..],
            _ when IsTypeNode(node) => TypeLabel(id),
            _ => node.Name,
        };
        _labels[id] = label;
        return label;
    }

    /// <summary><c>M:N.T.#ctor</c> → <c>T()</c>, <c>#cctor</c> → <c>static T()</c>; other names: the simple member name.</summary>
    private static string SynthesizedName(string documentationId, string typeLabel)
    {
        var withoutParameters = documentationId.Split('(')[0];
        var member = withoutParameters[(withoutParameters.LastIndexOf('.') + 1)..];
        var typeName = typeLabel[(typeLabel.LastIndexOf('.') + 1)..].Split('<')[0];
        return member switch
        {
            "#ctor" => $"{typeName}()",
            "#cctor" => $"static {typeName}()",
            _ => member + "()",
        };
    }

    /// <summary>Type display name including containing types (<c>PricingService.PriceBreak</c>).</summary>
    private string TypeLabel(string typeId) => Node(typeId).Name;

    private static List<GraphEdge> List(Dictionary<string, List<GraphEdge>> map, string key)
    {
        if (!map.TryGetValue(key, out var list))
            map[key] = list = [];
        return list;
    }
}
