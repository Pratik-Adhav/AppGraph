using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Api;

/// <summary>Output of Layer 2d. All lists sorted deterministically (ordinal).</summary>
public sealed record ApiSurface(
    IReadOnlyList<ControllerNode> Controllers,
    IReadOnlyList<EndpointNode> Endpoints,
    IReadOnlyList<ExposesEdge> Exposes,
    IReadOnlyList<ConventionalRoute> ConventionalRoutes,
    IReadOnlyList<TypeRole> TypeRoles,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);
