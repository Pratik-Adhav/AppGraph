using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Frontend;
using AppGraph.Core.Graph;
using AppGraph.FrontendAnalysis;
using AppGraph.Graph;
using AppGraph.Tests.Discovery;
using AppGraph.Tests.Frontend;
using Microsoft.Data.Sqlite;

namespace AppGraph.Tests.Graph;

/// <summary>Stage 7f: the SampleShop UI in one graph with the SampleShop backend (code-only, so no database is needed).</summary>
[Collection(DiscoveryCollection.Name)]
public class FrontendGraphTests(DiscoveryFixture fixture)
{
    private async Task<(CodeGraph Graph, FrontendInventory Ui, FrontendApiLinkInventory Links)> BuildAsync(bool withLinks = true)
    {
        var ui = await FrontendRuns.SampleShopUi.Value;
        var unavailable = FrontendRuns.Unavailable(ui);
        Skip.If(unavailable is not null, unavailable);
        var links = FrontendApiLinker.Link(ui, fixture.SampleShopApi, "development");
        var graph = GraphBuilder.Build(new GraphInputs(fixture.SampleShop, new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships),
            fixture.SampleShopApi, Frontend: ui, FrontendLinks: withLinks ? links : null));
        return (graph, ui, links);
    }

    private static bool IsFrontend(string id) => id.StartsWith("fe", StringComparison.Ordinal);

    /// <summary>`fe:ui|src/app/x.ts#X.y` → `x.ts#X.y`, `fe-route:ui|/a` → `route:/a`; backend IDs unchanged.</summary>
    private static string Short(string id)
        => id.StartsWith("fe:ui|src/app/", StringComparison.Ordinal) ? id["fe:ui|src/app/".Length..]
           : id.StartsWith("fe-route:ui|", StringComparison.Ordinal) ? "route:" + id["fe-route:ui|".Length..] : id;

    [SkippableFact]
    public async Task Frontend_nodes_and_edges_by_type()
    {
        var (graph, _, _) = await BuildAsync();

        // The backend's code-only graph is 169 nodes / 304 edges (Stage 4); the frontend adds 89 nodes and 132 edges.
        Assert.Equal((258, 436), (graph.Nodes.Count, graph.Edges.Count));
        Assert.Equal(
            ["Class 1", "ClientRoute 9", "ClientService 3", "Component 11", "Directive 1", "FrontendApp 1", "Interface 3", "Method 50", "NgModule 1", "Pipe 1", "Variable 8"],
            graph.Nodes.Where(n => IsFrontend(n.Id)).GroupBy(n => n.Type).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Count()}"));
        Assert.Equal(
            ["BOOTSTRAPS 1", "CALLS 9", "CALLS_API 5", "CONTAINS 88", "INJECTS 4", "NAVIGATES 6", "RENDERS 3", "ROUTES_TO 8", "USES 8"],
            graph.Edges.Where(e => IsFrontend(e.SourceId) || IsFrontend(e.TargetId)).GroupBy(e => e.Type).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Count()}"));

        // Validation found nothing to drop (no GRAPH001-003); the frontend layers' diagnostics are carried.
        Assert.Equal(
            ["CodeAnalysis CODE010", "Frontend FE134", "Frontend FE152", "FrontendLinks FE153", "FrontendLinks FE151"],
            graph.Diagnostics.Select(d => $"{d.Layer} {d.Code}"));
    }

    [SkippableFact]
    public async Task Frontend_methods_call_backend_endpoints()
    {
        var (graph, _, _) = await BuildAsync();
        Assert.Equal(
            [
                "services/order.service.ts#OrderService.getOrder -> endpoint:GET /api/orders/{id:int} [GET] medium",
                "services/order.service.ts#OrderService.placeOrder -> endpoint:POST /api/orders [POST] high",
                "services/product.service.ts#ProductService.getProduct -> endpoint:GET /api/Products/{id:int} [GET] high",
                "services/product.service.ts#ProductService.getProducts -> endpoint:GET /api/Products [GET] high",
                "services/product.service.ts#ProductService.getQuote -> endpoint:GET /api/pricing/quote [GET] high",
            ],
            graph.Edges.Where(e => e.Type == EdgeTypes.CallsApi).Select(e => $"{Short(e.SourceId)} -> {e.TargetId} [{e.Key}] {e.Confidence}"));

        // The endpoints are the backend's own nodes, exposed by controller actions: frontend -> backend is one path.
        var exposes = graph.Edges.Where(e => e.Type == EdgeTypes.Exposes).ToDictionary(e => e.TargetId, e => e.SourceId);
        Assert.Equal("member:src/SampleShop.Api/SampleShop.Api.csproj|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32)",
            exposes["endpoint:GET /api/Products/{id:int}"]);

        // Calls that are not linked stay on their method, with the reason.
        var getCategories = graph.Nodes.Single(n => n.Id == "fe:ui|src/app/services/product.service.ts#ProductService.getCategories");
        Assert.Contains("\"http\":[{\"method\":\"GET\",\"url\":\"https://localhost:5001/api/Categories\",\"status\":\"Unmatched\",\"reasons\":[\"no endpoint route matches the path\"],\"line\":28}]", getCategories.MetadataJson);
        var checkHealth = graph.Nodes.Single(n => n.Id == "fe:ui|src/app/services/health.ts#checkHealth");
        Assert.Equal((NodeTypes.Method, true), (checkHealth.Type, checkHealth.MetadataJson.Contains("\"client\":\"fetch\"", StringComparison.Ordinal)));
    }

    [SkippableFact]
    public async Task Routes_screens_and_navigation()
    {
        var (graph, _, _) = await BuildAsync();
        Assert.Equal(
            [
                "route:/ -> route:/products [redirect]",
                "route:/** -> not-found.ts#NotFound [component]",
                "route:/admin#2 -> admin/admin-dashboard.ts#AdminDashboard [component]",
                "route:/admin/orders -> admin/admin-orders.ts#AdminOrders [component]",
                "route:/admin/stock -> route:/admin/orders [redirect]",
                "route:/orders/new/:productId -> orders/place-order.ts#PlaceOrder [lazy]",
                "route:/products -> products/product-list.ts#ProductList [component]",
                "route:/products/:id -> products/product-detail.ts#ProductDetail [component]",
            ],
            graph.Edges.Where(e => e.Type == EdgeTypes.RoutesTo).Select(e => $"{Short(e.SourceId)} -> {Short(e.TargetId)} [{e.Key}]"));

        // The route tree: the app holds the root routes (and its symbols); child routes sit under their parent.
        Assert.Equal(
            ["route:/admin -> route:/admin#2", "route:/admin#2 -> route:/admin/orders", "route:/admin#2 -> route:/admin/stock"],
            graph.Edges.Where(e => e.Type == EdgeTypes.Contains && e.SourceId.StartsWith("fe-route:", StringComparison.Ordinal)).Select(e => $"{Short(e.SourceId)} -> {Short(e.TargetId)}"));
        Assert.Equal(6, graph.Edges.Count(e => e.Type == EdgeTypes.Contains && e.SourceId == "fe-app:ui|sampleshop-ui" && e.TargetId.StartsWith("fe-route:", StringComparison.Ordinal)));
        Assert.Equal(["route:/admin -> admin/admin.guard.ts#adminGuard [canActivate]"],
            graph.Edges.Where(e => e.Type == EdgeTypes.Uses && e.SourceId.StartsWith("fe-route:", StringComparison.Ordinal)).Select(e => $"{Short(e.SourceId)} -> {Short(e.TargetId)} [{e.Key}]"));

        Assert.Equal(
            [
                "admin/admin-dashboard.ts#AdminDashboard -> route:/admin/orders [routerLink]",
                "admin/admin-dashboard.ts#AdminDashboard.openOrders -> route:/admin/orders [navigateByUrl]",
                "app.ts#App -> route:/products [routerLink]",
                "orders/place-order.ts#PlaceOrder.submit -> route:/products [navigate]",
                "products/product-detail.ts#ProductDetail -> route:/orders/new/:productId [routerLink]",
                "products/product-list.ts#ProductList.open -> route:/products/:id [navigate]",
            ],
            graph.Edges.Where(e => e.Type == EdgeTypes.Navigates).Select(e => $"{Short(e.SourceId)} -> {Short(e.TargetId)} [{e.Key}]"));
        // RecentlyViewed's unresolved relative routerLink is kept on the component.
        Assert.Contains("\"navigations\":[{\"method\":\"routerLink\",\"pattern\":\"details\",\"resolution\":\"Relative\",\"line\":8}]",
            graph.Nodes.Single(n => n.Id == "fe:ui|src/app/shared/recently-viewed.ts#RecentlyViewed").MetadataJson);

        Assert.Equal(["fe-app:ui|sampleshop-ui -> app.ts#App [Standalone]"],
            graph.Edges.Where(e => e.Type == EdgeTypes.Bootstraps).Select(e => $"{e.SourceId} -> {Short(e.TargetId)} [{e.Key}]"));
    }

    [SkippableFact]
    public async Task Templates_injection_and_calls()
    {
        var (graph, _, _) = await BuildAsync();
        string Edges(string type) => string.Join(" | ", graph.Edges.Where(e => e.Type == type && IsFrontend(e.SourceId)).Select(e => $"{Short(e.SourceId)} -> {Short(e.TargetId)} [{e.Key}]"));

        Assert.Equal(
            "orders/place-order.ts#PlaceOrder -> shared/quantity-picker.ts#QuantityPicker [app-quantity-picker] | " +
            "products/product-card.ts#ProductCard -> shared/highlight.directive.ts#HighlightDirective [div] | " +
            "products/product-list.ts#ProductList -> products/product-card.ts#ProductCard [app-product-card]",
            Edges(EdgeTypes.Renders));
        Assert.Equal(
            "admin/admin.guard.ts#adminGuard -> services/auth.service.ts#AuthService [] | " +
            "orders/place-order.ts#PlaceOrder -> services/order.service.ts#OrderService [orders] | " +
            "products/product-detail.ts#ProductDetail -> services/product.service.ts#ProductService [productService] | " +
            "products/product-list.ts#ProductList -> services/product.service.ts#ProductService [products]",
            Edges(EdgeTypes.Injects));
        Assert.Equal(
            "admin/admin-dashboard.ts#AdminDashboard -> admin/admin-dashboard.ts#AdminDashboard.openOrders [template:click] | " +
            "admin/admin.guard.ts#adminGuard -> services/auth.service.ts#AuthService.isAdmin [Call] | " +
            "orders/place-order.ts#PlaceOrder -> orders/place-order.ts#PlaceOrder.submit [template:click] | " +
            "orders/place-order.ts#PlaceOrder.submit -> services/order.service.ts#OrderService.placeOrder [Call] | " +
            "products/product-card.ts#ProductCard -> products/product-card.ts#ProductCard.selected [template:click] | " +
            "products/product-detail.ts#ProductDetail.ngOnInit -> services/product.service.ts#ProductService.getProduct [Call] | " +
            "products/product-list.ts#ProductList -> products/product-list.ts#ProductList.open [template:selected] | " +
            "products/product-list.ts#ProductList.ngOnInit -> services/product.service.ts#ProductService.getProducts [Call] | " +
            "shared/quantity-picker.ts#QuantityPicker -> shared/quantity-picker.ts#QuantityPicker.change [template:click]",
            Edges(EdgeTypes.Calls));

        // Inputs bound in a template point at the child's member nodes.
        var render = graph.Edges.Single(e => e.Type == EdgeTypes.Renders && e.SourceId.EndsWith("#ProductList", StringComparison.Ordinal));
        Assert.Equal("{\"inputs\":[\"product=fe:ui|src/app/products/product-card.ts#ProductCard.product\"],\"outputs\":[\"selected\"],\"lines\":[3]}", render.MetadataJson);
        Assert.Contains(graph.Nodes, n => n.Id == "fe:ui|src/app/products/product-card.ts#ProductCard.product" && n.Type == NodeTypes.Method);
    }

    [SkippableFact]
    public async Task Ids_are_stable_and_the_graph_round_trips_through_the_store()
    {
        var (first, _, _) = await BuildAsync();
        var (second, _, _) = await BuildAsync();
        Assert.Equal(GraphTestSupport.Serialize(first), GraphTestSupport.Serialize(second));

        var path = GraphTestSupport.TempDatabase();
        try
        {
            using var store = GraphStore.Open(path);
            var scanId = store.WriteScan(first, "fixtures/SampleShop/SampleShop.sln", null, GraphTestSupport.Started, GraphTestSupport.Started,
                FixturePaths.SampleShopUiDir, "development");
            Assert.Equal(GraphTestSupport.Serialize(first), GraphTestSupport.Serialize(store.ReadScan(scanId)));
            var scan = store.Scan(scanId)!;
            Assert.Equal((2, FixturePaths.SampleShopUiDir, "development"), (scan.SchemaVersion, scan.FrontendPath, scan.FrontendConfiguration));
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }

    [SkippableFact]
    public async Task Without_links_http_calls_stay_on_their_methods()
    {
        var (graph, _, _) = await BuildAsync(withLinks: false);
        Assert.DoesNotContain(graph.Edges, e => e.Type == EdgeTypes.CallsApi);
        Assert.Contains("\"status\":\"NotLinked\"", graph.Nodes.Single(n => n.Id.EndsWith("#ProductService.getProducts", StringComparison.Ordinal)).MetadataJson);
    }

    [Fact]
    public void A_frontend_that_could_not_be_analyzed_adds_only_its_diagnostics()
    {
        var failed = new FrontendInventory("/w", "w", "Angular", null, new FrontendVersions(null, null, null, null, false), [], [], [], [], [], [], [], [], [], [], [], [], [], [], null,
            [new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.NodeUnavailable, DiagnosticSource.Frontend, "Node.js was not found.")]);
        var graph = GraphBuilder.Build(new GraphInputs(fixture.SampleShop, new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships), fixture.SampleShopApi, Frontend: failed));
        Assert.Equal((169, 304), (graph.Nodes.Count, graph.Edges.Count));
        Assert.Contains(graph.Diagnostics, d => d is { Layer: "Frontend", Severity: "Error", Code: DiagnosticCodes.NodeUnavailable });
    }
}

/// <summary>Stage 7f: schema version 2 (frontend columns on scans), and the migration of version 1 databases.</summary>
public class GraphStoreSchemaTests
{
    [Fact]
    public void A_version_1_database_is_migrated_and_keeps_its_scans()
    {
        var path = GraphTestSupport.TempDatabase();
        try
        {
            // A version 1 database as Stage 4 wrote it: no frontend columns.
            using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                connection.Open();
                using var create = connection.CreateCommand();
                create.CommandText = """
                    CREATE TABLE schema_info (version INTEGER NOT NULL);
                    INSERT INTO schema_info (version) VALUES (1);
                    CREATE TABLE scans (id INTEGER PRIMARY KEY, started_at TEXT NOT NULL, completed_at TEXT, solution_path TEXT NOT NULL,
                                        db_name TEXT, schema_version INTEGER NOT NULL, stats_json TEXT NOT NULL);
                    INSERT INTO scans VALUES (1, '2026-11-09T10:00:00Z', '2026-11-09T10:00:05Z', 'old.sln', NULL, 1, '{}');
                    """;
                create.ExecuteNonQuery();
            }

            using var store = GraphStore.Open(path);
            var old = store.Scan(1)!;
            Assert.Equal(("old.sln", 1, (string?)null, (string?)null), (old.SolutionPath, old.SchemaVersion, old.FrontendPath, old.FrontendConfiguration));

            var empty = new CodeGraph([], [], []);
            var id = store.WriteScan(empty, "new.sln", null, GraphTestSupport.Started, GraphTestSupport.Started, "/ui", "production");
            Assert.Equal((2, "/ui", "production"), (store.Scan(id)!.SchemaVersion, store.Scan(id)!.FrontendPath, store.Scan(id)!.FrontendConfiguration));
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }

    [Fact]
    public void A_newer_schema_is_rejected()
    {
        var path = GraphTestSupport.TempDatabase();
        try
        {
            using (GraphStore.Open(path)) { }
            using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                connection.Open();
                using var update = connection.CreateCommand();
                update.CommandText = "UPDATE schema_info SET version = 3";
                update.ExecuteNonQuery();
            }
            var error = Assert.Throws<InvalidOperationException>(() => GraphStore.Open(path));
            Assert.Equal("Graph database has schema version 3; this AppGraph reads versions 1 and 2.", error.Message);
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }

    [Fact]
    public void Reopening_a_migrated_database_is_a_no_op()
    {
        var path = GraphTestSupport.TempDatabase();
        try
        {
            using (var store = GraphStore.Open(path))
                store.WriteScan(new CodeGraph([], [], []), "a.sln", null, GraphTestSupport.Started, GraphTestSupport.Started, "/ui", "development");
            using (var store = GraphStore.Open(path))
                Assert.Equal(("/ui", "development"), (store.LatestScan()!.FrontendPath, store.LatestScan()!.FrontendConfiguration));
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }
}
