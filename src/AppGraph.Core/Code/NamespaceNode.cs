namespace AppGraph.Core.Code;

/// <summary>A namespace that directly contains at least one analyzed type, per project.</summary>
/// <param name="Id"><c>{ProjectId}|{Name}</c>; the global namespace is named <c>&lt;global&gt;</c>.</param>
/// <param name="Name">Full namespace name, or <c>&lt;global&gt;</c>.</param>
/// <param name="TypeCount">Top-level types directly in this namespace (nested types not counted).</param>
public sealed record NamespaceNode(string Id, string ProjectId, string Name, int TypeCount);
