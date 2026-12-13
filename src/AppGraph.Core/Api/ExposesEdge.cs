using AppGraph.Core.Code;

namespace AppGraph.Core.Api;

public enum EndpointSource
{
    /// <summary>Controller action with attribute routing ([Route], [HttpGet("...")], ...).</summary>
    AttributeRoute,

    /// <summary>Controller action reached through a conventional route (MapControllerRoute / MapDefaultControllerRoute / MapAreaControllerRoute).</summary>
    ConventionalRoute,

    /// <summary>Minimal API (MapGet / MapPost / ... / MapMethods / Map).</summary>
    MinimalApi,
}

public enum HandlerKind
{
    /// <summary>A method in the code inventory (controller action or method-group handler).</summary>
    Method,

    /// <summary>A lambda: <see cref="ExposesEdge.FromId"/> is the member that registers it; <see cref="ExposesEdge.Location"/> is the lambda.</summary>
    Lambda,

    /// <summary>A handler that is neither a method group nor a lambda (e.g. a delegate variable): not resolvable statically.</summary>
    Unresolved,
}

/// <summary>EXPOSES: action/handler → endpoint.</summary>
/// <param name="FromId">Action member ID; for minimal APIs the handler method's member ID, or the registering member for lambdas/unresolved handlers.</param>
/// <param name="ControllerTypeId">For controller actions.</param>
/// <param name="ConventionalRouteName">For <see cref="EndpointSource.ConventionalRoute"/>: the route's name.</param>
/// <param name="Location">Action declaration, or the Map* call for minimal APIs.</param>
public sealed record ExposesEdge(
    string FromId,
    string EndpointId,
    EndpointSource Source,
    HandlerKind HandlerKind,
    string? ControllerTypeId,
    string? ConventionalRouteName,
    SourceLocation Location,
    IReadOnlyList<string> TargetFrameworks);
