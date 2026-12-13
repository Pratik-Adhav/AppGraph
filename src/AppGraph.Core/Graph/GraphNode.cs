namespace AppGraph.Core.Graph;

/// <param name="Id">Kind-prefixed stable ID, e.g. <c>type:src/Lib/Lib.csproj|Lib.Thing</c>, <c>table:dbo.Products</c>.</param>
/// <param name="ProjectId">Owning project ID for code nodes; null for database nodes.</param>
/// <param name="File">Path relative to the solution directory of the first declaration; null when not applicable.</param>
/// <param name="Line">1-based start line in <see cref="File"/>.</param>
/// <param name="MetadataJson">Type-specific facts as canonical JSON (deterministic property order).</param>
public sealed record GraphNode(string Id, string Type, string Name, string? ProjectId, string? File, int? Line, string MetadataJson);
