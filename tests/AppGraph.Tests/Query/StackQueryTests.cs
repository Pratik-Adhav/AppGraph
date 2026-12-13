using AppGraph.Core.Code;
using AppGraph.Core.Graph;
using AppGraph.FrontendAnalysis;
using AppGraph.Graph;
using AppGraph.Query;
using AppGraph.Reports;
using AppGraph.Tests.Discovery;
using AppGraph.Tests.Frontend;
using AppGraph.Tests.Reports;

namespace AppGraph.Tests.Query;

/// <summary>
/// Stage 7g: queries and reports across the whole stack, on the SampleShop backend (code only) plus the SampleShop UI.
/// </summary>
[Collection(DiscoveryCollection.Name)]
public class StackQueryTests(DiscoveryFixture fixture)
{
    private async Task<CodeGraph> GraphAsync()
    {
        var ui = await FrontendRuns.SampleShopUi.Value;
        var unavailable = FrontendRuns.Unavailable(ui);
        Skip.If(unavailable is not null, unavailable);
        return GraphBuilder.Build(new GraphInputs(fixture.SampleShop, new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships),
            fixture.SampleShopApi, Frontend: ui, FrontendLinks: FrontendApiLinker.Link(ui, fixture.SampleShopApi, "development")));
    }

    private async Task<QueryEngine> EngineAsync() => new(await GraphAsync());

    private static string Id(QueryEngine e, string name, params string[] types)
    {
        var lookup = e.Lookup.Resolve(name, types);
        Assert.True(lookup.IsUnique, $"'{name}' is not unique: {string.Join(", ", lookup.Candidates.Select(c => c.NodeId))}");
        return lookup.NodeId!;
    }

    private static string Path(QueryEngine e, IReadOnlyList<PathStep> steps)
        => string.Join(" ", steps.Select(s => s.Direction == StepDirection.Forward ? $"-{s.EdgeType}-> {e.Index.Label(s.ToId)}" : $"<-{s.EdgeType}- {e.Index.Label(s.ToId)}"));

    private static IEnumerable<string> Hits(ImpactResult impact, params string[] types)
        => impact.Traversal.Hits.Where(h => types.Length == 0 || types.Contains(h.NodeType)).Select(h => $"{h.NodeType} {h.Label}").Order(StringComparer.Ordinal);

    [SkippableFact]
    public async Task A_backend_change_reaches_the_screens_that_use_it()
    {
        var e = await EngineAsync();
        var impact = e.Impact(Id(e, "ProductRepository.GetByIdAsync"));

        // Backend -> endpoint -> (CALLS_API) frontend service -> component -> route.
        Assert.Equal(["ClientRoute /orders/new/:productId", "ClientRoute /products/:id", "ClientService OrderService", "ClientService ProductService",
                      "Component PlaceOrder", "Component ProductDetail"],
            Hits(impact, NodeTypes.ClientRoute, NodeTypes.Component, NodeTypes.ClientService));
        Assert.Equal(["Method OrderService.placeOrder", "Method PlaceOrder.submit", "Method ProductDetail.ngOnInit", "Method ProductService.getProduct"],
            Hits(impact, NodeTypes.Method).Where(h => !h.Contains('(')));
        // Screens come first in the grouping.
        Assert.Equal([NodeTypes.ClientRoute, NodeTypes.Component, NodeTypes.ClientService, NodeTypes.Endpoint], impact.Groups.Take(4).Select(g => g.NodeType));

        var screen = impact.Traversal.Hits.Single(h => h.Label == "/products/:id");
        Assert.True(screen.Flags.HasFlag(ResultFlags.ViaHttp));
        Assert.Equal(
            "-IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) -IMPLEMENTS-> IProductService.GetProductAsync(int) " +
            "<-CALLS- ProductsController.GetById(int) -EXPOSES-> GET /api/Products/{id:int} <-CALLS_API- ProductService.getProduct <-CALLS- ProductDetail.ngOnInit " +
            "<-CONTAINS- ProductDetail <-ROUTES_TO- /products/:id",
            Path(e, screen.Path));
    }

    [SkippableFact]
    public async Task Frontend_changes_reach_screens_through_renders_guards_and_injection()
    {
        var e = await EngineAsync();

        // A child component: the component rendering it, and the screen showing that one.
        Assert.Equal(["ClientRoute /orders/new/:productId", "Component PlaceOrder"], Hits(e.Impact(Id(e, "QuantityPicker", NodeTypes.Component))));

        // A service method: its caller, the component containing it (displayed, so expanded), the screen.
        Assert.Equal(["ClientRoute /products/:id", "ClientService ProductService", "Component ProductDetail", "Method ProductDetail.ngOnInit"],
            Hits(e.Impact(Id(e, "ProductService.getProduct"))));

        // A service class: the guard that injects it, and the route it guards.
        Assert.Equal(["ClientRoute /admin", "Variable adminGuard"], Hits(e.Impact(Id(e, "AuthService", NodeTypes.ClientService))));

        // A route: its child routes (their paths start with it), and the navigations to them.
        Assert.Equal(
            ["ClientRoute /admin#2", "ClientRoute /admin/orders", "ClientRoute /admin/stock", "Component AdminDashboard", "Method AdminDashboard.openOrders"],
            Hits(e.Impact("fe-route:ui|/admin")));

        // A backend change no endpoint reaches stays in the backend...
        Assert.DoesNotContain(e.Impact(Id(e, "TextNormalizer.Normalize")).Traversal.Hits, h => GraphIndex.IsFrontend(h.NodeId));
        // ...while pricing reaches the order screen: PlaceOrderAsync -> POST /api/orders -> placeOrder -> PlaceOrder.
        Assert.Equal(["ClientRoute /orders/new/:productId"], Hits(e.Impact(Id(e, "PricingService.CalculateTotal(decimal, int)")), NodeTypes.ClientRoute));
    }

    [SkippableFact]
    public async Task Screen_paths_down_to_the_backend()
    {
        var e = await EngineAsync();
        string Paths(string route) => string.Join(" | ", e.ScreenPaths(Id(e, route, NodeTypes.ClientRoute)).ApiPaths.Select(p => $"{p.EndpointId} {p.Confidence}: {Path(e, p.Steps)}"));

        Assert.Equal("endpoint:GET /api/Products/{id:int} high: -ROUTES_TO-> ProductDetail -CONTAINS-> ProductDetail.ngOnInit -CALLS-> ProductService.getProduct -CALLS_API-> GET /api/Products/{id:int}",
            Paths("/products/:id"));
        Assert.Equal("endpoint:POST /api/orders high: -ROUTES_TO-> PlaceOrder -CONTAINS-> PlaceOrder.submit -CALLS-> OrderService.placeOrder -CALLS_API-> POST /api/orders",
            Paths("/orders/new/:productId"));
        // The root redirect reaches what /products reaches.
        Assert.Equal("endpoint:GET /api/Products high: -ROUTES_TO-> /products -ROUTES_TO-> ProductList -CONTAINS-> ProductList.ngOnInit -CALLS-> ProductService.getProducts -CALLS_API-> GET /api/Products",
            Paths("/"));
        Assert.Empty(e.ScreenPaths("fe-route:ui|/admin#2").ApiPaths);

        // From an endpoint, paths are the endpoint's data paths (no database in this graph: none).
        var endpoint = e.ScreenPaths("endpoint:GET /api/Products");
        Assert.Equal((0, 1), (endpoint.ApiPaths.Count, endpoint.DataPaths.Count));
    }

    [SkippableFact]
    public async Task Screens_api_calls_and_unused_endpoints()
    {
        var e = await EngineAsync();
        Assert.Equal(["/products", "/"], e.Screens("endpoint:GET /api/Products").Hits.Select(h => h.Label));
        Assert.Equal(["/orders/new/:productId"], e.Screens(Id(e, "OrderService.PlaceOrderAsync")).Hits.Select(h => h.Label));

        Assert.Equal(["GET /api/Products/{id:int} (CALLS_API high)"],
            e.ApiCalls(Id(e, "ProductDetail", NodeTypes.Component)).Hits.Select(h => $"{h.Label} ({h.Details.Single()})"));
        Assert.Equal(["GET /api/orders/{id:int} (CALLS_API medium)"],
            e.ApiCalls(Id(e, "OrderService.getOrder")).Hits.Select(h => $"{h.Label} ({h.Details.Single()})"));

        Assert.Equal(["endpoint:ANY /Status/Index/{id?}", "endpoint:GET /Status/Version/{id?}", "endpoint:GET /api/health"], e.UnusedEndpoints(out var hasFrontend));
        Assert.True(hasFrontend);

        // Routes are found by path; /admin is two routes (the lazy one and its empty-path child), so it is ambiguous.
        Assert.Equal(["fe-route:ui|/admin", "fe-route:ui|/admin#2"], e.Lookup.Resolve("/admin", [NodeTypes.ClientRoute]).Candidates.Select(c => c.NodeId));
        Assert.Equal("fe-route:ui|/admin#2", Id(e, "/admin#2"));
    }

    [SkippableFact]
    public async Task Without_a_frontend_unused_endpoints_says_so()
    {
        var backend = new QueryEngine(GraphBuilder.Build(new GraphInputs(fixture.SampleShop,
            new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships), fixture.SampleShopApi)));
        Assert.Equal(8, backend.UnusedEndpoints(out var hasFrontend).Count);
        Assert.False(hasFrontend);
        await Task.CompletedTask;
    }

    [SkippableFact]
    public async Task Frontend_and_api_report_snapshots()
    {
        var graph = await GraphAsync();
        ReportSupport.FromStore(graph, null, g =>
        {
            ReportSupport.VerifyBoth("stack.frontend", ReportWriter.Render(g.Frontend()));
            ReportSupport.VerifyBoth("stack.api", ReportWriter.Render(g.Api()));

            var frontend = g.Frontend();
            Assert.Equal(("fixtures/SampleShop/ui", "development"), (frontend.FrontendPath, frontend.Configuration));
            Assert.Equal(
                ["/ redirect -> /products: GET /api/Products (high)", "/** NotFound: ", "/admin lazy children ADMIN_ROUTES: ", "/admin#2 AdminDashboard: ",
                 "/admin/orders AdminOrders: ", "/admin/stock redirect -> /admin/orders: ", "/orders/new/:productId lazy PlaceOrder: POST /api/orders (high)",
                 "/products ProductList: GET /api/Products (high)", "/products/:id ProductDetail: GET /api/Products/{id:int} (high)"],
                frontend.Screens.Select(s => $"{s.Route} {s.Shows}: {string.Join(", ", s.Endpoints)}"));
            Assert.Equal(["canActivate adminGuard"], frontend.Screens.Single(s => s.Route == "/admin").Guards);
            Assert.Equal(
                ["OrderService.getOrder Linked medium", "OrderService.placeOrder Linked high", "ProductService.getCategories Unmatched",
                 "ProductService.getProduct Linked high", "ProductService.getProducts Linked high", "ProductService.getQuote Linked high", "checkHealth (fetch) NotLinked"],
                frontend.HttpCalls.Select(c => $"{c.Caller} {c.Status}{(c.Confidence is { } x ? " " + x : "")}"));
            Assert.Equal(["ANY /Status/Index/{id?}", "GET /Status/Version/{id?}", "GET /api/health"], frontend.UnusedEndpoints);

            var api = g.Api();
            Assert.Equal(["ProductService.getProduct"], api.Endpoints.Single(x => x.Id == "endpoint:GET /api/Products/{id:int}").CalledByFrontend);
            Assert.Equal(["OrderService.getOrder (medium)"], api.Endpoints.Single(x => x.Id == "endpoint:GET /api/orders/{id:int}").CalledByFrontend);
            Assert.Empty(api.Endpoints.Single(x => x.Id == "endpoint:GET /api/health").CalledByFrontend!);

            // The solution reports stay about the solution.
            Assert.DoesNotContain(g.Summary().Classes, c => GraphIndex.IsFrontend(c.Id));
            Assert.DoesNotContain(g.Dependencies().TypeDependencies, d => d.From == "ProductList");
        }, frontendPath: "fixtures/SampleShop/ui", frontendConfiguration: "development");
    }
}
