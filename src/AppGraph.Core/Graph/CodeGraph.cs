namespace AppGraph.Core.Graph;

/// <summary>The unified graph of one scan. Nodes sorted by ID; edges by (source, type, target, key); all ordinal.</summary>
public sealed record CodeGraph(IReadOnlyList<GraphNode> Nodes, IReadOnlyList<GraphEdge> Edges, IReadOnlyList<GraphDiagnostic> Diagnostics)
{
    public IReadOnlyDictionary<string, int> NodeCounts => Nodes.GroupBy(n => n.Type).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count());

    public IReadOnlyDictionary<string, int> EdgeCounts => Edges.GroupBy(e => e.Type).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count());
}
