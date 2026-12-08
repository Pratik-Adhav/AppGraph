using AppGraph.Core.Api;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Frontend;
using AppGraph.FrontendAnalysis;
using AppGraph.Tests.Discovery;

namespace AppGraph.Tests.Frontend;

/// <summary>One analysis of the SampleShop UI shared by test classes outside the Frontend collection.</summary>
internal static class FrontendRuns
{
    public static readonly Lazy<Task<FrontendInventory>> SampleShopUi = new(() => FrontendAnalyzer.AnalyzeAsync(FixturePaths.SampleShopUiDir));

    /// <summary>The FE001/FE002 message when Node or the tool is unavailable (the test is then skipped).</summary>
    public static string? Unavailable(FrontendInventory f)
        => f.Diagnostics.FirstOrDefault(d => d.Code is DiagnosticCodes.NodeUnavailable or DiagnosticCodes.FrontendToolNotInstalled)?.Message;
}

internal static class Http
{
    public static string Short(string id) => id.Contains('#', StringComparison.Ordinal) ? id[(id.IndexOf('#', StringComparison.Ordinal) + 1)..] : id;

    public static string Link(FrontendApiLink l)
        => $"{Short(l.From)} {l.HttpMethod ?? "?"} {l.Path ?? l.Url} -> {l.EndpointId ?? "-"} {l.Status}/{l.Confidence?.ToString() ?? "-"}";
}

/// <summary>Stage 7e, tool side: HTTP calls and their URLs folded per build configuration.</summary>
[Collection(FrontendCollection.Name)]
public class FrontendHttpCallTests(FrontendFixture fixture)
{
    private void SkipIfUnavailable() => Skip.If(fixture.SkipReason is not null, fixture.SkipReason);

    private static IEnumerable<string> Urls(FrontendInventory f)
        => f.HttpCalls.SelectMany(c => c.Urls.Select(u => $"{Http.Short(c.From)} {c.Client} {c.Method ?? "?"} [{u.Configuration}] {u.Pattern}{(u.Complete ? "" : " (partial)")}"));

    [SkippableFact]
    public void SampleShop_ui_urls_per_build_configuration()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "checkHealth Fetch GET [development] https://localhost:5001/api/health",
                "checkHealth Fetch GET [production] /api/health",
                "OrderService.placeOrder HttpClient POST [development] https://localhost:5001/api/orders",
                "OrderService.placeOrder HttpClient POST [production] /api/orders",
                // request('GET', ...): the method comes from the first argument.
                "OrderService.getOrder HttpClient GET [development] https://localhost:5001/api/orders/{id:string} (partial)",
                "OrderService.getOrder HttpClient GET [production] /api/orders/{id:string} (partial)",
                // this.baseUrl -> `${environment.apiUrl}/Products`; development swaps environment.ts for environment.development.ts.
                "ProductService.getProducts HttpClient GET [development] https://localhost:5001/api/Products",
                "ProductService.getProducts HttpClient GET [production] /api/Products",
                "ProductService.getProduct HttpClient GET [development] https://localhost:5001/api/Products/{id:number} (partial)",
                "ProductService.getProduct HttpClient GET [production] /api/Products/{id:number} (partial)",
                "ProductService.getQuote HttpClient GET [development] https://localhost:5001/api/pricing/quote?productId={productId:number}&quantity={quantity:number} (partial)",
                "ProductService.getQuote HttpClient GET [production] /api/pricing/quote?productId={productId:number}&quantity={quantity:number} (partial)",
                // '+' concatenation.
                "ProductService.getCategories HttpClient GET [development] https://localhost:5001/api/Categories",
                "ProductService.getCategories HttpClient GET [production] /api/Categories",
            ],
            Urls(fixture.SampleShopUi));

        var getProducts = fixture.SampleShopUi.HttpCalls.Single(c => c.From.EndsWith("#ProductService.getProducts", StringComparison.Ordinal));
        Assert.Equal(("Product[]", false, 14), (getProducts.ResponseType, getProducts.HasBody, getProducts.Line));
        Assert.True(fixture.SampleShopUi.HttpCalls.Single(c => c.From.EndsWith("#OrderService.placeOrder", StringComparison.Ordinal)).HasBody);

        Assert.Equal(["src/app/shared/api-version.interceptor.ts#apiVersionInterceptor line 5"],
            fixture.SampleShopUi.UrlRewrites.Select(r => $"{r.From} line {r.Line}"));
    }

    [SkippableFact]
    public void Edge_case_urls_without_type_information()
    {
        SkipIfUnavailable();
        Assert.Equal(
            [
                "EdgeApi.byUrl HttpClient GET [production] {url:string} (partial)",
                "EdgeApi.byUrl HttpClient GET [staging] {url:string} (partial)",
                "EdgeApi.item HttpClient GET [production] http://localhost:5000/api/items/{id:number} (partial)",
                "EdgeApi.item HttpClient GET [staging] http://localhost:5000/api/items/{id:number} (partial)",
                "EdgeApi.send HttpClient ? [production] http://localhost:5000/api/items",
                "EdgeApi.send HttpClient ? [staging] http://localhost:5000/api/items",
                // production replaces the environment file; staging's replacement file is missing, so the original applies.
                "EdgeApi.fromEnvironment HttpClient GET [production] /api/env",
                "EdgeApi.fromEnvironment HttpClient GET [staging] http://localhost:5000/api/env",
            ],
            Urls(fixture.EdgeCases));
    }
}

/// <summary>Stage 7e: the SampleShop UI linked to the SampleShop API (both real fixtures).</summary>
[Collection(DiscoveryCollection.Name)]
public class SampleShopFrontendLinkTests(DiscoveryFixture discovery)
{
    [SkippableFact]
    public async Task Frontend_calls_reach_backend_endpoints()
    {
        var ui = await FrontendRuns.SampleShopUi.Value;
        var unavailable = ui.Diagnostics.FirstOrDefault(d => d.Code is DiagnosticCodes.NodeUnavailable or DiagnosticCodes.FrontendToolNotInstalled);
        Skip.If(unavailable is not null, unavailable?.Message);

        var links = FrontendApiLinker.Link(ui, discovery.SampleShopApi, "development");
        Assert.Equal(
            [
                "checkHealth GET /api/health -> - NotLinked/-",
                "OrderService.placeOrder POST /api/orders -> POST /api/orders Linked/High",
                // A string id against {id:int} cannot be verified.
                "OrderService.getOrder GET /api/orders/{id} -> GET /api/orders/{id:int} Linked/Medium",
                "ProductService.getProducts GET /api/Products -> GET /api/Products Linked/High",
                // A number id satisfies {id:int}.
                "ProductService.getProduct GET /api/Products/{id} -> GET /api/Products/{id:int} Linked/High",
                // The query string is not part of the route; /api/pricing/quote is a minimal API.
                "ProductService.getQuote GET /api/pricing/quote -> GET /api/pricing/quote Linked/High",
                "ProductService.getCategories GET /api/Categories -> - Unmatched/-",
            ],
            links.Links.Select(Http.Link));

        var getOrder = links.Links.Single(l => l.From.EndsWith("#OrderService.getOrder", StringComparison.Ordinal));
        Assert.Equal(["{id} (string) against {id:int} cannot be verified", "a URL-rewriting interceptor exists (FE152); it may change this request's URL"], getOrder.Reasons);
        Assert.Equal([("production", "GET /api/orders/{id:int}", ApiLinkStatus.Linked)], getOrder.OtherConfigurations.Select(o => (o.Configuration!, o.EndpointId!, o.Status)));

        // Both configurations reach the same endpoints, so there is no FE154.
        Assert.Equal(
            [
                "Info FE153 checkHealth: fetch(https://localhost:5001/api/health) is not linked to backend endpoints (only HttpClient calls are). @ src/app/services/health.ts:5",
                "Warning FE151 ProductService.getCategories: GET /api/Categories matches no backend endpoint. @ src/app/services/product.service.ts:28",
            ],
            links.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message} @ {d.Location?.Path}:{d.Location?.StartLine}"));
    }
}

/// <summary>Stage 7e: ASP.NET Core route matching and linking rules, on hand-made endpoints (no Node, no MSBuild).</summary>
public class FrontendApiLinkerTests
{
    private static UrlPart L(string text) => new(text, false, null);

    private static UrlPart D(string text, string? type) => new(text, true, type);

    private static FrontendHttpCall Call(string name, string? method, params UrlPart[] parts)
        => new($"src/api.ts#Api.{name}", 1, HttpClientKind.HttpClient, method, null, false,
            [new HttpCallUrl("app", "development", string.Concat(parts.Select(p => p.Dynamic ? $"{{{p.Text}}}" : p.Text)), parts, parts.All(p => !p.Dynamic))]);

    private static FrontendInventory Frontend(IReadOnlyList<FrontendHttpCall> calls, IReadOnlyList<FrontendUrlRewrite>? rewrites = null, string? defaultConfiguration = "development")
        => new("/w", "w", "Angular", 1, new FrontendVersions(null, null, null, null, true),
            [new FrontendProject("app", "application", "", "src", null, null, null, null, [], [new BuildConfiguration("development", []), new BuildConfiguration("production", [])], defaultConfiguration, ["src/api.ts"])],
            [new FrontendFile("src/api.ts", ["app"])], [], [], [], [], [], [], [], [], [], [], calls, rewrites ?? [], null, []);

    private static ApiSurface Api(params string[] endpoints)
        => new([], endpoints.Select(e => new EndpointNode(e, e.Split(' ')[0], e.Split(' ')[1])).ToList(), [], [], [], []);

    private static string One(string? method, string endpoint, params UrlPart[] parts)
        => Http.Link(FrontendApiLinker.Link(Frontend([Call("x", method, parts)]), Api(endpoint), "development").Links.Single());

    [Fact]
    public void Literal_segments_beat_parameters_and_match_case_insensitively()
    {
        var api = Api("GET /api/Course/{id}", "GET /api/Course/Instructors");
        var links = FrontendApiLinker.Link(Frontend([
            Call("instructors", "GET", L("/api/course/instructors")),
            Call("byId", "GET", L("/api/Course/"), D("id", "number")),
        ]), api, "development");
        Assert.Equal(
            ["Api.instructors GET /api/course/instructors -> GET /api/Course/Instructors Linked/High",
             "Api.byId GET /api/Course/{id} -> GET /api/Course/{id} Linked/High"],
            links.Links.Select(Http.Link));
    }

    [Fact]
    public void Route_constraints_are_checked_on_literal_values()
    {
        Assert.Equal("Api.x GET /api/items/42 -> GET /api/items/{id:int} Linked/High", One("GET", "GET /api/items/{id:int}", L("/api/items/42")));
        Assert.Equal("Api.x GET /api/items/abc -> - Unmatched/-", One("GET", "GET /api/items/{id:int}", L("/api/items/abc")));
        Assert.Equal("Api.x GET /api/items/abc -> GET /api/items/{code:alpha:minlength(2)} Linked/High", One("GET", "GET /api/items/{code:alpha:minlength(2)}", L("/api/items/abc")));
        Assert.Equal("Api.x GET /api/items/a -> - Unmatched/-", One("GET", "GET /api/items/{code:alpha:minlength(2)}", L("/api/items/a")));
        // A regex constraint is not evaluated: linked, but Medium.
        Assert.Equal("Api.x GET /api/items/x1 -> GET /api/items/{code:regex(^x\\d$)} Linked/Medium", One("GET", "GET /api/items/{code:regex(^x\\d$)}", L("/api/items/x1")));
    }

    [Fact]
    public void Run_time_values_are_checked_by_their_typescript_type()
    {
        Assert.Equal("Api.x GET /api/items/{id} -> GET /api/items/{id:int} Linked/High", One("GET", "GET /api/items/{id:int}", L("/api/items/"), D("id", "number")));
        Assert.Equal("Api.x GET /api/items/{id} -> GET /api/items/{id:int} Linked/Medium", One("GET", "GET /api/items/{id:int}", L("/api/items/"), D("id", "string")));
        Assert.Equal("Api.x GET /api/items/{flag} -> - Unmatched/-", One("GET", "GET /api/items/{id:int}", L("/api/items/"), D("flag", "boolean")));
        // A run-time value never matches a literal route segment.
        Assert.Equal("Api.x GET /api/items/{kind} -> - Unmatched/-", One("GET", "GET /api/items/special", L("/api/items/"), D("kind", "string")));
    }

    [Fact]
    public void Optional_default_and_catch_all_parameters()
    {
        Assert.Equal("Api.x GET /Status/Version -> GET /Status/Version/{id?} Linked/High", One("GET", "GET /Status/Version/{id?}", L("/Status/Version")));
        Assert.Equal("Api.x GET /page -> GET /page/{n=1} Linked/High", One("GET", "GET /page/{n=1}", L("/page")));
        Assert.Equal("Api.x GET /files/a/b/c -> GET /files/{*path} Linked/High", One("GET", "GET /files/{*path}", L("/files/a/b/c")));
        Assert.Equal("Api.x GET /api/x/y -> - Unmatched/-", One("GET", "GET /api/x", L("/api/x/y")));
    }

    [Fact]
    public void Http_methods_any_and_mismatches()
    {
        var api = Api("GET /api/orders", "ANY /api/{controller}");
        var links = FrontendApiLinker.Link(Frontend([
            Call("get", "GET", L("/api/orders")),          // exact method beats ANY
            Call("delete", "DELETE", L("/api/orders")),    // only ANY accepts it
        ]), api, "development");
        Assert.Equal(["Api.get GET /api/orders -> GET /api/orders Linked/High", "Api.delete DELETE /api/orders -> ANY /api/{controller} Linked/High"], links.Links.Select(Http.Link));

        var mismatch = FrontendApiLinker.Link(Frontend([Call("post", "POST", L("/api/x"))]), Api("GET /api/x"), "development");
        Assert.Equal("Api.post POST /api/x -> - MethodMismatch/-", Http.Link(mismatch.Links.Single()));
        Assert.Equal("FE151 Api.post: POST /api/x matches no endpoint for its method (the path matches GET /api/x).", mismatch.Diagnostics.Select(d => $"{d.Code} {d.Message}").Single());

        var unknownMethod = FrontendApiLinker.Link(Frontend([Call("send", null, L("/api/x"))]), Api("GET /api/x"), "development");
        Assert.Equal("Api.send ? /api/x -> GET /api/x Linked/Medium", Http.Link(unknownMethod.Links.Single()));
        Assert.Equal([DiagnosticCodes.HttpMethodNotStatic], unknownMethod.Diagnostics.Select(d => d.Code));
    }

    [Fact]
    public void Urls_that_cannot_be_resolved()
    {
        var links = FrontendApiLinker.Link(Frontend([
            Call("whole", "GET", D("url", "string")),
            Call("host", "GET", L("https://"), D("host", "string"), L("/api/x")),
            Call("relative", "GET", L("api/x")),
            Call("query", "GET", L("https://example.test:8443/api/x?a=1#frag")),
        ]), Api("GET /api/x"), "development");
        Assert.Equal(
            [
                "Api.whole GET {url} -> - Unresolved/-",
                "Api.host GET https://{host}/api/x -> - Unresolved/-",
                // Resolved against "/" (the usual <base href>), so only Medium.
                "Api.relative GET /api/x -> GET /api/x Linked/Medium",
                "Api.query GET /api/x -> GET /api/x Linked/High",
            ],
            links.Links.Select(Http.Link));
        Assert.Equal(["the URL starts with a value only known at run time (url)", "the host is only known at run time (https://{host})"],
            links.Links.Take(2).Select(l => l.Reasons.Single()));
    }

    [Fact]
    public void Ambiguous_routes_are_medium_with_the_candidates()
    {
        var link = FrontendApiLinker.Link(Frontend([Call("x", "GET", L("/a/"), D("v", "string"))]), Api("GET /a/{x}", "GET /a/{y}"), "development").Links.Single();
        Assert.Equal("Api.x GET /a/{v} -> GET /a/{x} Linked/Medium", Http.Link(link));
        Assert.Equal(["ambiguous: also matches GET /a/{y}"], link.Reasons);
    }

    [Fact]
    public void Build_configurations_differences_and_fallback()
    {
        var call = new FrontendHttpCall("src/api.ts#Api.list", 3, HttpClientKind.HttpClient, "GET", null, false,
        [
            new HttpCallUrl("app", "development", "https://localhost:7090/api/Course", [L("https://localhost:7090/api/Course")], true),
            new HttpCallUrl("app", "production", "/Course", [L("/Course")], true),
        ]);
        var links = FrontendApiLinker.Link(Frontend([call]), Api("GET /api/Course"), "development");
        Assert.Equal("Api.list GET /api/Course -> GET /api/Course Linked/High", Http.Link(links.Links.Single()));
        Assert.Equal("Info FE154 Api.list: in configuration 'production' the URL is /Course (unmatched); in 'development' it is GET /api/Course.",
            links.Diagnostics.Select(d => $"{d.Severity} {d.Code} {d.Message}").Single());

        // A configuration the project does not have: its default configuration is used, and that is reported.
        var fallback = FrontendApiLinker.Link(Frontend([call], defaultConfiguration: "production"), Api("GET /api/Course"), "staging");
        Assert.Equal(("production", ApiLinkStatus.Unmatched), (fallback.Links.Single().Configuration, fallback.Links.Single().Status));
        Assert.Equal(DiagnosticCodes.FrontendConfigurationMissing, fallback.Diagnostics[0].Code);
    }

    [Fact]
    public void Url_rewriting_interceptors_are_noted_on_links()
    {
        var link = FrontendApiLinker.Link(Frontend([Call("x", "GET", L("/api/x"))], [new FrontendUrlRewrite("src/i.ts#rewrite", 2)]), Api("GET /api/x"), "development").Links.Single();
        Assert.Equal(["a URL-rewriting interceptor exists (FE152); it may change this request's URL"], link.Reasons);
    }
}
