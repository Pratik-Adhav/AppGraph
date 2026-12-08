namespace AppGraph.Core.Graph;

/// <param name="Key">
/// Distinguishes edges with the same source, type and target but different meaning (e.g. WRITES with Insert vs Update,
/// a read via inline SQL vs via EF). Empty when there is only one possible edge.
/// </param>
public sealed record GraphEdge(string SourceId, string TargetId, string Type, string Key, string Confidence, string MetadataJson);
