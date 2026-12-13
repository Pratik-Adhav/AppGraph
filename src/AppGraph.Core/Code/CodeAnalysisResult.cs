using AppGraph.Core.Relationships;

namespace AppGraph.Core.Code;

/// <summary>Everything Layer 2 produces from one pass over the compilations.</summary>
public sealed record CodeAnalysisResult(CodeInventory Code, RelationshipInventory Relationships);
