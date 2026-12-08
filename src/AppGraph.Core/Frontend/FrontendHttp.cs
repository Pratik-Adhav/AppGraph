using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Frontend;

public enum HttpClientKind
{
    /// <summary>Angular's HttpClient (get, post, put, delete, patch, head, options, jsonp, request).</summary>
    HttpClient,

    /// <summary>The browser's fetch(): detected and recorded, not linked to endpoints.</summary>
    Fetch,
}

/// <summary>Stage 7e: an HTTP call in the frontend code, with its URL folded to constants for every build configuration.</summary>
/// <param name="From">The calling member or function.</param>
/// <param name="Method">GET, POST, ...; null when not statically known (e.g. <c>request(method, url)</c>).</param>
/// <param name="ResponseType">The response type argument as written, e.g. <c>Product[]</c>.</param>
/// <param name="HasBody">A request body is sent (post/put/patch body argument, fetch body).</param>
/// <param name="Urls">One URL per project and build configuration that compiles the calling file.</param>
public sealed record FrontendHttpCall(
    string From,
    int Line,
    HttpClientKind Client,
    string? Method,
    string? ResponseType,
    bool HasBody,
    IReadOnlyList<HttpCallUrl> Urls);

/// <param name="Configuration">The build configuration (its fileReplacements applied); null when the project has none.</param>
/// <param name="Pattern">The URL with run-time values as typed placeholders: <c>https://localhost:5001/api/Products/{id:number}</c>.</param>
/// <param name="Complete">Every part is known at build time.</param>
public sealed record HttpCallUrl(string Project, string? Configuration, string Pattern, IReadOnlyList<UrlPart> Parts, bool Complete);

/// <param name="Dynamic">Only known at run time; <see cref="Text"/> is the expression.</param>
/// <param name="Type">For dynamic parts: number, string, boolean, or the TypeScript type; null when unknown.</param>
public sealed record UrlPart(string Text, bool Dynamic, string? Type);

/// <summary>Stage 7e: <c>req.clone({ url })</c> in an interceptor: requests may reach a different URL than the code says.</summary>
public sealed record FrontendUrlRewrite(string From, int Line);

public enum ApiLinkStatus
{
    /// <summary>Linked to a backend endpoint.</summary>
    Linked,

    /// <summary>The path matches no endpoint.</summary>
    Unmatched,

    /// <summary>The path matches endpoints, but none accepts the HTTP method.</summary>
    MethodMismatch,

    /// <summary>The URL is not statically known (its start, or its host, is a run-time value).</summary>
    Unresolved,

    /// <summary>A fetch() call: recorded, not linked.</summary>
    NotLinked,
}

public enum ApiLinkConfidence
{
    /// <summary>Method, every literal segment and every route constraint verified.</summary>
    High,

    /// <summary>Linked, but something could not be verified (see the reasons).</summary>
    Medium,
}

/// <summary>Stage 7e: a frontend HTTP call linked (or not) to the backend endpoint it reaches, in the chosen build configuration.</summary>
/// <param name="Url">The call's URL in the chosen configuration.</param>
/// <param name="Path">The URL path matched against routes (scheme, host, query and fragment removed).</param>
/// <param name="EndpointId">The backend endpoint, e.g. <c>GET /api/Products/{id:int}</c>, when linked.</param>
/// <param name="Reasons">Why the confidence is Medium, or why it is not linked; candidates for ambiguous matches.</param>
/// <param name="OtherConfigurations">The outcome in every other build configuration.</param>
public sealed record FrontendApiLink(
    string From,
    int Line,
    string? HttpMethod,
    string? Configuration,
    string Url,
    string? Path,
    string? EndpointId,
    ApiLinkStatus Status,
    ApiLinkConfidence? Confidence,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<ConfigurationLink> OtherConfigurations);

public sealed record ConfigurationLink(string? Configuration, string Url, string? EndpointId, ApiLinkStatus Status);

/// <summary>Stage 7e: every frontend HTTP call matched against the backend's endpoints.</summary>
/// <param name="Configuration">The build configuration requested for linking (AppGraph.Console's FrontendConfiguration).</param>
public sealed record FrontendApiLinkInventory(string Configuration, IReadOnlyList<FrontendApiLink> Links, IReadOnlyList<AnalysisDiagnostic> Diagnostics);
