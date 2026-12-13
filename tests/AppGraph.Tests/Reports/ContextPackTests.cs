using AppGraph.Core.Code;
using AppGraph.Core.Graph;
using AppGraph.FrontendAnalysis;
using AppGraph.Graph;
using AppGraph.Reports;
using AppGraph.Tests.Discovery;
using AppGraph.Tests.Frontend;

namespace AppGraph.Tests.Reports;

/// <summary>Stage 7h: the context pack for AI coding agents, on the SampleShop backend (code only) plus the SampleShop UI.</summary>
[Collection(DiscoveryCollection.Name)]
public class ContextPackTests(DiscoveryFixture fixture)
{
    private async Task<CodeGraph> StackAsync()
    {
        var ui = await FrontendRuns.SampleShopUi.Value;
        var unavailable = FrontendRuns.Unavailable(ui);
        Skip.If(unavailable is not null, unavailable);
        return GraphBuilder.Build(new GraphInputs(fixture.SampleShop, new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships),
            fixture.SampleShopApi, Frontend: ui, FrontendLinks: FrontendApiLinker.Link(ui, fixture.SampleShopApi, "development")));
    }

    private static ContextPackResult Pack(ReportGenerator g, int budget = ContextPack.DefaultFeatureBudget) => new ContextPack(g, budget).Build();

    [SkippableFact]
    public async Task Pack_snapshot()
    {
        var graph = await StackAsync();
        ReportSupport.FromStore(graph, null, g =>
        {
            var pack = Pack(g);
            Assert.Equal(
                ["index.md", "features/admin.md", "features/orders.md", "features/products.md", "features/root.md", "features/api-healthendpoints.md",
                 "features/api-orders.md", "features/api-program.md", "features/api-status.md"],
                pack.Files.Select(f => f.Path));
            var failures = pack.Files.Select(f => Snapshot.Check("pack." + f.Path.Replace('/', '.'), f.Content)).OfType<string>().ToList();
            Assert.True(failures.Count == 0, string.Join("\n", failures));
        }, frontendPath: "fixtures/SampleShop/ui", frontendConfiguration: "development");
    }

    [SkippableFact]
    public async Task Flows_are_one_line_per_screen_and_endpoint()
    {
        var graph = await StackAsync();
        ReportSupport.FromStore(graph, null, g =>
        {
            var products = Pack(g).Files.Single(f => f.Path == "features/products.md").Content;
            Assert.Contains("/products/:id > ProductDetail.ngOnInit -> ui.ProductService.getProduct => GET /api/Products/{id:int}\n", products);
            Assert.Contains("GET /api/Products/{id:int} > ProductsController.GetById ~> ProductRepository, SqlConnectionFactory, ProductService\n", products);
            Assert.Contains("ProductCard <app-product-card>; in: product; out: selected; renders HighlightDirective\n", products);
            // Locations: once per symbol, frontend ones marked ui:.
            Assert.Contains("ProductDetail ui:src/app/products/product-detail.ts:7\n", products);
            Assert.Contains("ProductsController.GetById src/SampleShop.Api/Controllers/ProductsController.cs:19\n", products);

            // A medium-confidence link is marked =>?.
            var orders = Pack(g).Files.Single(f => f.Path == "features/orders.md").Content;
            Assert.Contains("/orders/new/:productId > PlaceOrder.submit -> ui.OrderService.placeOrder => POST /api/orders\n", orders);
            Assert.Contains("W FE151 src/app/services/product.service.ts:28", Pack(g).Files.Single(f => f.Path == "features/products.md").Content);
        }, frontendPath: "fixtures/SampleShop/ui", frontendConfiguration: "development");
    }

    [SkippableFact]
    public async Task Pack_is_small_deterministic_and_within_budget()
    {
        var graph = await StackAsync();
        ReportSupport.FromStore(graph, null, g =>
        {
            var first = Pack(g);
            var second = Pack(g);
            Assert.Equal(first.Files.Select(f => f.Content), second.Files.Select(f => f.Content));
            Assert.All(first.Files, f => Assert.Equal(TokenEstimate.Of(f.Content), f.EstimatedTokens));
            Assert.All(first.Files.Skip(1), f => Assert.True(f.EstimatedTokens <= ContextPack.DefaultFeatureBudget, f.Path));

            // The whole stack (258 nodes, 436 edges) in a few thousand tokens, against the full reports.
            var reports = ReportWriter.RenderStandard(g).Sum(r => TokenEstimate.Of(r.Markdown));
            Assert.True(first.TotalTokens * 4 < reports, $"pack ~{first.TotalTokens} vs reports ~{reports}");

            // The budget is soft: a tight one cuts nothing (same feature files) and only flags the large files in the index.
            var tight = Pack(g, budget: 250);
            Assert.Equal(first.Files.Skip(1).Select(f => f.Content), tight.Files.Skip(1).Select(f => f.Content));
            var products = first.Files.Single(f => f.Path == "features/products.md");
            Assert.True(products.EstimatedTokens > 250);
            Assert.Contains($"features/products.md ~{products.EstimatedTokens} (over 250: large, complete): ", tight.Files[0].Content);
            Assert.DoesNotContain("(over ", first.Files[0].Content);
            Assert.DoesNotContain("omitted", string.Concat(tight.Files.Select(f => f.Content)));
        }, frontendPath: "fixtures/SampleShop/ui", frontendConfiguration: "development");
    }

    [Fact]
    public void Token_estimate()
    {
        Assert.Equal((0, 1, 1, 2, 34), (TokenEstimate.Of(""), TokenEstimate.Of("a"), TokenEstimate.Of("abc"), TokenEstimate.Of("abcd"), TokenEstimate.Of(new string('x', 100))));
    }
}

/// <summary>Stage 7h: the chain notation down to the database, on a small hand-made graph (no SQL Server needed).</summary>
public class ContextPackNotationTests
{
    private static GraphNode N(string id, string type, string name) => new(id, type, name, null, null, null, "{}");

    private static GraphEdge E(string s, string t, string type, string key = "") => new(s, t, type, key, Confidence.High, "{}");

    [Fact]
    public void Interface_hops_procedures_reads_and_writes()
    {
        var graph = GraphBuilder.Validate(
            [
                N("endpoint:POST /api/orders", NodeTypes.Endpoint, "POST /api/orders"),
                N("type:C", NodeTypes.Controller, "OrdersController"), N("member:C.Place", NodeTypes.Method, "Place(int)"),
                N("type:I", NodeTypes.Interface, "IOrderService"), N("member:I.Place", NodeTypes.Method, "PlaceAsync(int)"),
                N("type:S", NodeTypes.Service, "OrderService"), N("member:S.Place", NodeTypes.Method, "PlaceAsync(int)"),
                N("proc:dbo.usp_CreateOrder", NodeTypes.StoredProcedure, "dbo.usp_CreateOrder"),
                N("table:dbo.Orders", NodeTypes.Table, "dbo.Orders"), N("table:dbo.Products", NodeTypes.Table, "dbo.Products"),
            ],
            [
                E("type:C", "member:C.Place", EdgeTypes.Contains), E("type:I", "member:I.Place", EdgeTypes.Contains), E("type:S", "member:S.Place", EdgeTypes.Contains),
                E("member:C.Place", "endpoint:POST /api/orders", EdgeTypes.Exposes),
                E("member:C.Place", "member:I.Place", EdgeTypes.Calls, "Invocation:"),
                E("member:S.Place", "member:I.Place", EdgeTypes.Implements),
                E("member:S.Place", "proc:dbo.usp_CreateOrder", EdgeTypes.Executes, "Dapper:StoredProcedureCommand"),
                E("proc:dbo.usp_CreateOrder", "table:dbo.Orders", EdgeTypes.Writes, "Insert"),
                E("proc:dbo.usp_CreateOrder", "table:dbo.Products", EdgeTypes.Reads),
            ], []);
        var scan = new ScanRecord(1, "2026-11-09T10:00:00Z", null, "x.sln", "Db", 2, "{}");
        var pack = new ContextPack(new ReportGenerator(graph, scan)).Build();

        // The call names IOrderService.PlaceAsync; it reaches OrderService.PlaceAsync (~>); parameter lists are dropped.
        Assert.Equal(
            "# api-orders\napi:\n" +
            "POST /api/orders > OrdersController.Place ~> OrderService.PlaceAsync x> dbo.usp_CreateOrder W(Insert) dbo.Orders\n" +
            "POST /api/orders > OrdersController.Place ~> OrderService.PlaceAsync x> dbo.usp_CreateOrder R dbo.Products\n",
            pack.Files.Single(f => f.Path == "features/api-orders.md").Content);
        Assert.Contains("db: 2 tables, 0 views, 1 procs", pack.Files[0].Content);
    }
}
