namespace AppGraph.Core.Graph;

/// <summary>A diagnostic from any layer, flattened for the graph store.</summary>
/// <param name="Layer">Discovery, CodeAnalysis, Relationships, ApiSurface, Database, SqlModules, Links, Graph.</param>
/// <param name="Location"><c>path:line</c> (or <c>module:line</c> for SQL modules); null when not attributable.</param>
public sealed record GraphDiagnostic(string Layer, string Severity, string Code, string Message, string? ProjectId, string? Location);
