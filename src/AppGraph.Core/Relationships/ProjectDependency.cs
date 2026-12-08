namespace AppGraph.Core.Relationships;

/// <summary>DEPENDS_ON: a direct project reference (from Layer 1).</summary>
public sealed record ProjectDependency(string FromProjectId, string ToProjectId, IReadOnlyList<string> TargetFrameworks);
