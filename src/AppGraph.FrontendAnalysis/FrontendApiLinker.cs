using AppGraph.Core.Api;
using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Frontend;

namespace AppGraph.FrontendAnalysis;

/// <summary>
/// Stage 7e: links frontend HTTP calls to backend endpoints. The URL of the requested build configuration is matched with
/// <see cref="AspNetRouteMatcher"/> against every endpoint whose method accepts the call's (ANY accepts all); the
/// highest-precedence match wins. Every other configuration is matched too and reported where it differs.
/// </summary>
public static class FrontendApiLinker
{
    public static FrontendApiLinkInventory Link(FrontendInventory frontend, ApiSurface api, string configuration)
    {
        var diagnostics = new List<AnalysisDiagnostic>();
        var routes = api.Endpoints.OrderBy(e => e.Id, StringComparer.Ordinal)
            .Select(e => (Endpoint: e, Segments: AspNetRouteMatcher.Parse(e.Route))).ToList();
        var rewrites = frontend.UrlRewrites.Count > 0;
        var missingConfigurationReported = new HashSet<string>(StringComparer.Ordinal);
        var links = new List<FrontendApiLink>();

        void Report(DiagnosticSeverity severity, string code, string message, string? project, FrontendHttpCall call)
            => diagnostics.Add(new AnalysisDiagnostic(severity, code, DiagnosticSource.Frontend, message, project, Location(call, frontend)));

        foreach (var call in frontend.HttpCalls)
        {
            if (call.Urls.Count == 0)
                continue;
            var project = call.Urls[0].Project;

            // The requested configuration, else the project's default configuration (reported once per project).
            var chosen = call.Urls.FirstOrDefault(u => u.Configuration == configuration);
            if (chosen is null)
            {
                var fallback = frontend.Projects.FirstOrDefault(p => p.Name == project)?.DefaultConfiguration;
                chosen = call.Urls.FirstOrDefault(u => u.Configuration == fallback) ?? call.Urls[0];
                if (missingConfigurationReported.Add(project))
                    Report(DiagnosticSeverity.Warning, DiagnosticCodes.FrontendConfigurationMissing,
                        $"Project '{project}' has no build configuration '{configuration}'; its HTTP calls are linked with '{chosen.Configuration ?? "(none)"}'.", project, call);
            }

            var main = Resolve(call, chosen, routes);
            var others = call.Urls.Where(u => u != chosen && u.Project == chosen.Project)
                .Select(u => (Url: u, Result: Resolve(call, u, routes))).ToList();

            var reasons = new List<string>(main.Reasons);
            if (rewrites && main.Status == ApiLinkStatus.Linked)
                reasons.Add("a URL-rewriting interceptor exists (FE152); it may change this request's URL");

            var who = Short(call.From);
            var verb = call.Method ?? "(method unknown)";
            switch (main.Status)
            {
                case ApiLinkStatus.Unresolved:
                    Report(DiagnosticSeverity.Info, DiagnosticCodes.HttpUrlNotStatic, $"{who}: {verb} {chosen.Pattern} is not linked: {main.Reasons[0]}.", project, call);
                    break;
                case ApiLinkStatus.NotLinked:
                    Report(DiagnosticSeverity.Info, DiagnosticCodes.FetchNotLinked, $"{who}: fetch({chosen.Pattern}) is not linked to backend endpoints (only HttpClient calls are).", project, call);
                    break;
                case ApiLinkStatus.Unmatched:
                    Report(DiagnosticSeverity.Warning, DiagnosticCodes.HttpCallUnmatched, $"{who}: {verb} {main.Path} matches no backend endpoint.", project, call);
                    break;
                case ApiLinkStatus.MethodMismatch:
                    Report(DiagnosticSeverity.Warning, DiagnosticCodes.HttpCallUnmatched, $"{who}: {verb} {main.Path} matches no endpoint for its method ({main.Reasons[0]}).", project, call);
                    break;
            }
            if (main.Status == ApiLinkStatus.Linked && call.Method is null)
                Report(DiagnosticSeverity.Info, DiagnosticCodes.HttpMethodNotStatic, $"{who}: the HTTP method is not statically known; linked to {main.EndpointId} by path only.", project, call);

            foreach (var (url, result) in others)
            {
                if (result.Status == main.Status && result.EndpointId == main.EndpointId)
                    continue;
                if (main.Status == ApiLinkStatus.NotLinked)
                    continue;
                var there = result.EndpointId ?? result.Status.ToString().ToLowerInvariant();
                var here = main.EndpointId ?? main.Status.ToString().ToLowerInvariant();
                Report(DiagnosticSeverity.Info, DiagnosticCodes.HttpLinkDiffersByConfiguration,
                    $"{who}: in configuration '{url.Configuration ?? "(none)"}' the URL is {url.Pattern} ({there}); in '{chosen.Configuration ?? "(none)"}' it is {here}.", project, call);
            }

            links.Add(new FrontendApiLink(call.From, call.Line, call.Method, chosen.Configuration, chosen.Pattern, main.Path, main.EndpointId, main.Status,
                main.Confidence, reasons, others.Select(o => new ConfigurationLink(o.Url.Configuration, o.Url.Pattern, o.Result.EndpointId, o.Result.Status)).ToList()));
        }

        return new FrontendApiLinkInventory(configuration, links, diagnostics);
    }

    private sealed record Resolution(ApiLinkStatus Status, string? Path, string? EndpointId, ApiLinkConfidence? Confidence, IReadOnlyList<string> Reasons);

    private static Resolution Resolve(FrontendHttpCall call, HttpCallUrl url, List<(EndpointNode Endpoint, List<AspNetRouteMatcher.RouteSegment> Segments)> routes)
    {
        var (segments, problem, note) = AspNetRouteMatcher.PathOf(url.Parts);
        if (segments is null)
            return new Resolution(ApiLinkStatus.Unresolved, null, null, null, [problem!]);
        var path = "/" + string.Join('/', segments.Select(s => s.Text));
        if (call.Client == HttpClientKind.Fetch)
            return new Resolution(ApiLinkStatus.NotLinked, path, null, null, ["fetch() calls are not linked"]);

        var matches = routes
            .Select(r => (r.Endpoint, Result: AspNetRouteMatcher.Match(r.Segments, segments)))
            .Where(m => m.Result.Matches)
            .ToList();
        if (matches.Count == 0)
            return new Resolution(ApiLinkStatus.Unmatched, path, null, null, ["no endpoint route matches the path"]);

        var accepted = matches.Where(m => call.Method is null || m.Endpoint.HttpMethod == "ANY"
                                          || string.Equals(m.Endpoint.HttpMethod, call.Method, StringComparison.OrdinalIgnoreCase)).ToList();
        if (accepted.Count == 0)
            return new Resolution(ApiLinkStatus.MethodMismatch, path, null, null,
                [$"the path matches {string.Join(", ", matches.Select(m => m.Endpoint.Id))}"]);

        // ASP.NET Core picks the highest-precedence route; an exact method beats ANY.
        var ordered = accepted
            .OrderBy(m => m.Result.Precedence, Comparer<int[]>.Create(AspNetRouteMatcher.Compare))
            .ThenBy(m => m.Endpoint.HttpMethod == "ANY" ? 1 : 0)
            .ThenBy(m => m.Endpoint.Id, StringComparer.Ordinal)
            .ToList();
        var best = ordered[0];
        var reasons = new List<string>(best.Result.Unverified);
        if (note is not null)
            reasons.Add(note);
        if (call.Method is null)
            reasons.Add("the HTTP method is not statically known: matched by path only");
        var tied = ordered.Skip(1).Where(m => AspNetRouteMatcher.Compare(m.Result.Precedence, best.Result.Precedence) == 0 && (m.Endpoint.HttpMethod == "ANY") == (best.Endpoint.HttpMethod == "ANY")).ToList();
        if (tied.Count > 0)
            reasons.Add($"ambiguous: also matches {string.Join(", ", tied.Select(t => t.Endpoint.Id))}");

        // A relative URL depends on the page's <base href> (assumed "/"): not fully verified either.
        var confidence = best.Result.Unverified.Count == 0 && note is null && call.Method is not null && tied.Count == 0 ? ApiLinkConfidence.High : ApiLinkConfidence.Medium;
        return new Resolution(ApiLinkStatus.Linked, path, best.Endpoint.Id, confidence, reasons);
    }

    private static SourceLocation? Location(FrontendHttpCall call, FrontendInventory frontend)
    {
        var hash = call.From.IndexOf('#', StringComparison.Ordinal);
        var file = hash < 0 ? call.From : call.From[..hash];
        return frontend.Files.Any(f => f.Path == file) ? new SourceLocation(file, call.Line, call.Line) : null;
    }

    private static string Short(string id) => id.Contains('#', StringComparison.Ordinal) ? id[(id.IndexOf('#', StringComparison.Ordinal) + 1)..] : id;
}
