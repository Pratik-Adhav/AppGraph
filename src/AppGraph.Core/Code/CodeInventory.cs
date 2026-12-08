using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Code;

/// <summary>Output of Layer 2 (types: 2a, members: 2b). All lists are sorted deterministically (ordinal).</summary>
/// <param name="AnalyzedProjectIds">Projects whose code was analyzed.</param>
/// <param name="ExcludedTypes">Types whose every declaration is generated. Their members are not listed anywhere.</param>
public sealed record CodeInventory(
    IReadOnlyList<string> AnalyzedProjectIds,
    IReadOnlyList<NamespaceNode> Namespaces,
    IReadOnlyList<TypeNode> Types,
    IReadOnlyList<TypeEdge> Edges,
    IReadOnlyList<ExternalTypeReference> ExternalReferences,
    IReadOnlyList<MemberNode> Members,
    IReadOnlyList<ExcludedType> ExcludedTypes,
    IReadOnlyList<ExcludedMember> ExcludedMembers,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);
