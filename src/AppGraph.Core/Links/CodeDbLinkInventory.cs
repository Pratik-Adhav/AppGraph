using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Links;

/// <summary>Output of Layer 3c: C# members linked to SQL Server objects. All lists sorted ordinally.</summary>
public sealed record CodeDbLinkInventory(
    IReadOnlyList<EfEntityMapping> EfMappings,
    IReadOnlyList<ExecutesEdge> Executes,
    IReadOnlyList<TableAccessEdge> TableAccesses,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);
