namespace AppGraph.Core.Api;

public enum ControllerDetection
{
    /// <summary>Derives from Microsoft.AspNetCore.Mvc.ControllerBase (or Controller).</summary>
    BaseType,

    /// <summary>Has [ApiController] or [Controller] (on the class, a base class, or the assembly).</summary>
    Attribute,

    /// <summary>POCO controller: public class whose name ends with "Controller" (ASP.NET's convention). Low confidence.</summary>
    NameConvention,
}

/// <param name="Name">Controller name as used for the [controller] token / route value (class name without the "Controller" suffix).</param>
/// <param name="Area">From [Area] (inherited), or null.</param>
/// <param name="RouteTemplates">Controller-level [Route] templates (own and inherited), before token replacement.</param>
public sealed record ControllerNode(
    string TypeId,
    string Name,
    string? Area,
    bool IsApiController,
    IReadOnlyList<string> RouteTemplates,
    ControllerDetection DetectedBy,
    Confidence Confidence);
