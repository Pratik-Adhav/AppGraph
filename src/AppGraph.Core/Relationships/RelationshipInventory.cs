using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Relationships;

/// <summary>Output of Layer 2c. All lists are sorted deterministically (ordinal).</summary>
/// <param name="ExternalTypeUsages">USES whose target is outside the solution (kept apart from in-solution USES).</param>
/// <param name="Diagnostics">Unresolvable calls (dynamic, delegate, reflection, function pointer, invalid code) and DI registrations, with locations.</param>
public sealed record RelationshipInventory(
    IReadOnlyList<ProjectDependency> ProjectDependencies,
    IReadOnlyList<TypeRelationship> TypeRelationships,
    IReadOnlyList<CallEdge> Calls,
    IReadOnlyList<MemberImplementation> MemberImplementations,
    IReadOnlyList<TypeUsage> TypeUsages,
    IReadOnlyList<TypeUsage> ExternalTypeUsages,
    IReadOnlyList<ConstructorInjection> ConstructorInjections,
    IReadOnlyList<DiBinding> DiBindings,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);
