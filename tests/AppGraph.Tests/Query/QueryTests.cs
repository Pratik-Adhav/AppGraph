using AppGraph.Core.Code;
using AppGraph.Core.Graph;
using AppGraph.Graph;
using AppGraph.Query;
using AppGraph.Tests.Discovery;
using AppGraph.Tests.Links;

namespace AppGraph.Tests.Query;

internal static class Q
{
    public static string Id(QueryEngine e, string name, params string[] types)
    {
        var lookup = e.Lookup.Resolve(name, types);
        Assert.True(lookup.IsUnique, $"'{name}' is not unique: {string.Join(", ", lookup.Candidates.Select(c => c.NodeId))}");
        return lookup.NodeId!;
    }

    public static List<string> Hits(QueryResult r)
        => r.Hits.Select(h => $"{h.Depth} {h.Label}{(h.Flags == ResultFlags.None ? "" : $" <{h.Flags}>")}").ToList();

    public static string Path(QueryEngine e, IReadOnlyList<PathStep> steps)
        => string.Join(" ", steps.Select(s => s.Direction == StepDirection.Forward ? $"-{s.EdgeType}-> {e.Index.Label(s.ToId)}" : $"<-{s.EdgeType}- {e.Index.Label(s.ToId)}"));
}

/// <summary>Stage 5 on the code-only SampleShop graph (always runs).</summary>
[Collection(DiscoveryCollection.Name)]
public class CodeQueryTests(DiscoveryFixture fixture)
{
    private QueryEngine Engine() => new(GraphBuilder.Build(new GraphInputs(
        fixture.SampleShop, new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships), fixture.SampleShopApi)));

    [Fact]
    public void Mutual_recursion_is_reported_as_a_cycle_from_both_directions()
    {
        var e = Engine();
        var normalize = Q.Id(e, "TextNormalizer.Normalize");

        foreach (var result in new[] { e.Callers(normalize), e.Callees(normalize) })
        {
            Assert.Equal(["1 TextNormalizer.Collapse(string)"], Q.Hits(result)); // each node once, no infinite loop
            var cycle = Assert.Single(result.Cycles);
            Assert.Equal(["TextNormalizer.Collapse(string)", "TextNormalizer.Normalize(string)", "TextNormalizer.Collapse(string)"],
                cycle.NodeIds.Select(e.Index.Label));
            Assert.False(result.Truncated);
        }
    }

    [Fact]
    public void Callers_through_interfaces_are_narrowed_by_receiver_type()
    {
        var e = Engine();
        Assert.Equal(
            ["1 OrderService.PlaceOrderAsync(int, int, int) <ViaInterface>", "2 OrdersController.Place(PlaceOrderRequest) <ViaInterface>"],
            Q.Hits(e.Callers(Q.Id(e, "OrderRepository.CreateAsync"))));

        // IRepository<,>.GetByIdAsync is called through IOrderRepository and through IProductRepository; only the
        // IProductRepository calls can reach ProductRepository.
        var callers = e.Callers(Q.Id(e, "ProductRepository.GetByIdAsync"), maxDepth: 1);
        Assert.Equal(["1 OrderService.PlaceOrderAsync(int, int, int) <ViaInterface>", "1 ProductService.GetProductAsync(int) <ViaInterface>"], Q.Hits(callers));
        Assert.Equal("-IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int)",
            Q.Path(e, callers.Hits[1].Path));
        Assert.True(callers.Truncated);
    }

    [Fact]
    public void Callees_include_possible_implementations_flagged()
    {
        var e = Engine();
        Assert.Equal(
            [
                "1 PlaceOrderRequest.CustomerId", "1 PlaceOrderRequest.ProductId", "1 PlaceOrderRequest.Quantity",
                "1 IOrderService.PlaceOrderAsync(int, int, int)",
                "1 OrderService.PlaceOrderAsync(int, int, int) <ViaImplementation>",
            ],
            Q.Hits(e.Callees(Q.Id(e, "OrdersController.Place"), maxDepth: 1)));

        var depth2 = e.Callees(Q.Id(e, "OrdersController.Place"), maxDepth: 2);
        Assert.Contains("2 ProductRepository.GetByIdAsync(int) <ViaImplementation>", Q.Hits(depth2));
        Assert.DoesNotContain(depth2.Hits, h => h.Label == "OrderRepository.GetByIdAsync(int)"); // receiver is IProductRepository
    }

    [Fact]
    public void Types_depending_on_a_type_and_interfaces_of_a_type()
    {
        var e = Engine();
        var dependents = e.DependentTypes(Q.Id(e, "IOrderService"));
        Assert.Equal(["1 OrderService", "1 OrdersController", "1 Program"], Q.Hits(dependents).Order(StringComparer.Ordinal)); // ordinal: 'S' < 's'
        Assert.Equal(["IMPLEMENTS"], Assert.Single(dependents.Hits, h => h.Label == "OrderService").Details);

        Assert.Equal(["1 IOrderRepository", "2 IRepository<TEntity, TKey> <Inherited>"], Q.Hits(e.InterfacesOf(Q.Id(e, "OrderRepository"))));
        Assert.Equal(["1 IDbConnectionFactory"], Q.Hits(e.InterfacesOf(Q.Id(e, "SqlConnectionFactory"))));
    }

    [Fact]
    public void Controllers_exposing_endpoints_and_services_used_by_controllers()
    {
        var e = Engine();
        Assert.Equal(["1 ProductsController"], Q.Hits(e.ControllersExposing(Q.Id(e, "GET /api/Products"))));
        Assert.Equal(["1 StatusController"], Q.Hits(e.ControllersExposing(Q.Id(e, "ANY /Status/Index/{id?}"))));
        var health = Assert.Single(e.ControllersExposing(Q.Id(e, "GET /api/health")).Hits);
        Assert.Equal(("HealthEndpoints", NodeTypes.Class), (health.Label, health.NodeType));
        Assert.Contains("not a controller", health.Details.Single());

        Assert.Equal(["1 IOrderService", "1 OrderService <ViaDiBinding>"], Q.Hits(e.ServicesUsedBy(Q.Id(e, "OrdersController"))));
        Assert.Empty(e.ServicesUsedBy(Q.Id(e, "StatusController")).Hits);
    }

    [Fact]
    public void Impact_of_a_method_change_follows_dispatch_and_reaches_endpoints()
    {
        var e = Engine();
        var impact = e.Impact(Q.Id(e, "ProductRepository.GetByIdAsync"));

        Assert.Equal(
            [
                "Endpoint: GET /api/Products/{id:int}, POST /api/orders",
                "Controller: OrdersController, ProductsController",
                "Service: OrderService, ProductService",
                "Repository: ProductRepository",
                "Method: OrderService.PlaceOrderAsync(int, int, int), ProductService.GetProductAsync(int), OrdersController.Place(PlaceOrderRequest), ProductsController.GetById(int)",
            ],
            impact.Groups.Select(g => $"{g.NodeType}: {string.Join(", ", g.Hits.Select(h => h.Label))}"));
        Assert.Empty(impact.Unanalyzable); // a code change: database analyzability is not relevant

        var endpoint = impact.Groups[0].Hits[0];
        Assert.Equal(
            "-IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) -IMPLEMENTS-> IProductService.GetProductAsync(int) <-CALLS- ProductsController.GetById(int) -EXPOSES-> GET /api/Products/{id:int}",
            Q.Path(e, endpoint.Path));
    }

    [Fact]
    public void Impact_of_a_type_change_includes_its_members_dependents_and_di_consumers()
    {
        var e = Engine();
        var impact = e.Impact(Q.Id(e, "PricingService"), maxDepth: 1);

        Assert.Equal(["Service: OrderService", "Class: Program, PricingServiceTests"], impact.Groups.Where(g => g.NodeType is NodeTypes.Class or NodeTypes.Service)
            .Select(g => $"{g.NodeType}: {string.Join(", ", g.Hits.Select(h => h.Label))}"));
        // OrderService uses IPricingService; it is affected because DI binds IPricingService to PricingService.
        var orderService = Assert.Single(impact.Traversal.Hits, h => h.Label == "OrderService");
        Assert.True(orderService.Flags.HasFlag(ResultFlags.ViaDiBinding));
    }

    [Fact]
    public void Name_lookup_ranks_matches_and_reports_ambiguity()
    {
        var e = Engine();
        var ambiguous = e.Lookup.Resolve("GetByIdAsync");
        Assert.False(ambiguous.IsUnique);
        Assert.Equal(MatchKind.ExactName, ambiguous.Candidates[0].Match);
        Assert.Equal( // only the best-ranked group (exact names); controllers' GetById are not exact matches
            ["IRepository<TEntity, TKey>.GetByIdAsync(TKey)", "OrderRepository.GetByIdAsync(int)", "ProductRepository.GetByIdAsync(int)"],
            ambiguous.Candidates.Select(c => c.Label));

        Assert.True(e.Lookup.Resolve("ProductRepository.GetByIdAsync").IsUnique);                     // Type.Member
        Assert.True(e.Lookup.Resolve("productrepository").IsUnique);                                 // case-insensitive
        Assert.Equal(MatchKind.Prefix, e.Lookup.Resolve("PricingServ", [NodeTypes.Service]).Candidates.Single().Match);
        Assert.Equal(MatchKind.Fuzzy, e.Lookup.Resolve("PrdRepo", [NodeTypes.Repository]).Candidates.Single().Match);
        Assert.Empty(e.Lookup.Resolve("NoSuchThingAnywhere").Candidates);
    }
}

/// <summary>Stage 5 on the full SampleShop graph (code + SampleShopDb). Skipped without APPGRAPH_SQL_PASSWORD.</summary>
[Collection(LinkCollection.Name)]
public class DatabaseQueryTests(LinkFixture fixture)
{
    private QueryEngine Engine()
    {
        Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
        return new QueryEngine(GraphBuilder.Build(fixture.GraphInputs));
    }

    [SkippableFact]
    public void Full_paths_from_endpoint_to_tables()
    {
        var e = Engine();
        var paths = e.FlowPaths(Q.Id(e, "POST /api/orders"));

        Assert.Equal(
            [
                "audit.OrderAudit WRITES Insert: Place > IOrderService.PlaceOrderAsync > OrderService.PlaceOrderAsync > IOrderRepository.CreateAsync > OrderRepository.CreateAsync > dbo.usp_CreateOrder > audit.usp_LogOrderAction",
                "dbo.OrderLines WRITES Insert: Place > IOrderService.PlaceOrderAsync > OrderService.PlaceOrderAsync > IOrderRepository.CreateAsync > OrderRepository.CreateAsync > dbo.usp_CreateOrder",
                "dbo.Orders WRITES Insert: Place > IOrderService.PlaceOrderAsync > OrderService.PlaceOrderAsync > IOrderRepository.CreateAsync > OrderRepository.CreateAsync > dbo.usp_CreateOrder",
                "dbo.Products READS: Place > IOrderService.PlaceOrderAsync > OrderService.PlaceOrderAsync > IRepository.GetByIdAsync > ProductRepository.GetByIdAsync",
                "dbo.Products READS: Place > IOrderService.PlaceOrderAsync > OrderService.PlaceOrderAsync > IOrderRepository.CreateAsync > OrderRepository.CreateAsync > dbo.usp_CreateOrder",
                "dbo.Products WRITES Update: Place > IOrderService.PlaceOrderAsync > OrderService.PlaceOrderAsync > IOrderRepository.CreateAsync > OrderRepository.CreateAsync > dbo.usp_CreateOrder",
            ],
            paths.Paths.Select(p => $"{e.Index.Label(p.TableId)} {p.Access}: {string.Join(" > ", p.Steps.SkipLast(1).Select(s => Short(e, s.ToId)))}"));
        Assert.All(paths.Paths, p => Assert.True(p.Flags.HasFlag(ResultFlags.ViaImplementation)));
        Assert.Empty(paths.Cycles);

        // Role of each hop, as the stage asks: Endpoint -> Controller -> Service -> Repository -> Procedure -> Table.
        var first = paths.Paths[1];
        Assert.Equal(
            [NodeTypes.Controller, NodeTypes.Interface, NodeTypes.Service, NodeTypes.Interface, NodeTypes.Repository, NodeTypes.StoredProcedure, NodeTypes.Table],
            first.Steps.Select(s => Role(e, s.ToId)));
    }

    [SkippableFact]
    public void Paths_for_minimal_api_and_conventional_endpoints()
    {
        var e = Engine();
        Assert.Empty(e.FlowPaths(Q.Id(e, "GET /api/health")).Paths);       // no data access
        Assert.Empty(e.FlowPaths(Q.Id(e, "GET /Status/Version/{id?}")).Paths);
        Assert.Equal(["dbo.Products READS"], e.FlowPaths(Q.Id(e, "GET /api/Products")).Paths.Select(p => $"{e.Index.Label(p.TableId)} {p.Access}"));
    }

    [SkippableFact]
    public void Tables_touched_by_repositories()
    {
        var e = Engine();
        Assert.Equal(
            ["1 dbo.Orders", "2 dbo.OrderLines <ViaProcedure>", "2 dbo.Products <ViaProcedure>", "3 audit.OrderAudit <ViaProcedure, Indirect>"],
            Q.Hits(e.TablesTouchedBy(Q.Id(e, "OrderRepository"))));
        var catalog = e.TablesTouchedBy(Q.Id(e, "CatalogRepository"));
        Assert.Equal(["1 audit.OrderAudit", "1 dbo.Categories", "1 dbo.Customers", "2 dbo.Orders <ViaProcedure>"], Q.Hits(catalog));
        Assert.Equal(["READS via dbo.usp_DeleteCustomer", "WRITES Delete via dbo.usp_DeleteCustomer", "WRITES Update (EfCore EfEntity)"],
            Assert.Single(catalog.Hits, h => h.Label == "dbo.Customers").Details);
    }

    [SkippableFact]
    public void Procedures_executed_by_a_method_and_procedures_affecting_data()
    {
        var e = Engine();
        Assert.Equal(["3 dbo.usp_CreateOrder <ViaImplementation>", "4 audit.usp_LogOrderAction <ViaImplementation, Indirect>"],
            Q.Hits(e.ProceduresExecutedBy(Q.Id(e, "OrdersController.Place"))));
        Assert.Equal(["1 dbo.usp_SearchProducts"], Q.Hits(e.ProceduresExecutedBy(Q.Id(e, "ProductRepository.SearchAsync"))));

        Assert.Equal(["1 dbo.usp_CreateOrder", "1 dbo.usp_UpsertProduct"], Q.Hits(e.ProceduresAffecting(Q.Id(e, "dbo.Products.StockQuantity"))));
        Assert.Equal(["1 dbo.usp_CancelOrder", "1 dbo.usp_CreateOrder"], Q.Hits(e.ProceduresAffecting(Q.Id(e, "dbo.OrderLines", NodeTypes.Table))));

        // audit.OrderAudit is written by usp_LogOrderAction; usp_CreateOrder and usp_CancelOrder affect it by calling it.
        Assert.Equal(["1 audit.usp_LogOrderAction", "2 dbo.usp_CancelOrder <Indirect>", "2 dbo.usp_CreateOrder <Indirect>"],
            Q.Hits(e.ProceduresAffecting(Q.Id(e, "audit.OrderAudit", NodeTypes.Table))));

        // A DELETE affects every column without naming it.
        var lineQuantity = e.ProceduresAffecting(Q.Id(e, "dbo.OrderLines.Quantity"));
        Assert.Equal(["1 dbo.usp_CancelOrder <TableLevel>", "1 dbo.usp_CreateOrder"], Q.Hits(lineQuantity));
    }

    [SkippableFact]
    public void Impact_of_a_column_change_with_unanalyzable_modules_listed()
    {
        var e = Engine();
        var impact = e.Impact(Q.Id(e, "dbo.Products.StockQuantity"));

        Assert.Equal(
            [
                "Endpoint: GET /api/Products, GET /api/Products/{id:int}, POST /api/orders",
                "Controller: OrdersController, ProductsController",
                "Service: OrderService, ProductService",
                "Repository: OrderRepository, ProductRepository",
                "Method: OrderRepository.CreateAsync(int, int, int, decimal), OrderService.PlaceOrderAsync(int, int, int), OrdersController.Place(PlaceOrderRequest), ProductRepository.AdjustStockAsync(int, int), ProductRepository.GetAllAsync(), ProductRepository.GetByIdAsync(int), ProductService.GetProductAsync(int), ProductService.GetProductsAsync(), ProductsController.GetAll(), ProductsController.GetById(int)",
                "StoredProcedure: dbo.usp_CreateOrder, dbo.usp_GetProductById, dbo.usp_UpsertProduct",
                "View: dbo.vw_ProductCatalog",
            ],
            impact.Groups.Select(g => $"{g.NodeType}: {string.Join(", ", g.Hits.Select(h => h.Label).Order(StringComparer.Ordinal))}"));

        // usp_SearchProducts reads dbo.Products only inside dynamic SQL: not claimed, not ruled out.
        Assert.Equal(["proc:dbo.usp_SearchProducts"], impact.Unanalyzable);
    }

    [SkippableFact]
    public void Impact_of_a_table_change_reaches_ef_entities_and_foreign_keys()
    {
        var e = Engine();
        var impact = e.Impact(Q.Id(e, "dbo.Customers", NodeTypes.Table), maxDepth: 1);
        var hits = impact.Traversal.Hits;

        Assert.Contains(hits, h => h.Label == "Customer" && h.Details.Contains("EF entity mapped to it"));
        Assert.Contains(hits, h => h.Label == "dbo.Orders" && h.Flags.HasFlag(ResultFlags.ForeignKey));
        Assert.Contains(hits, h => h.Label == "CatalogRepository.RenameCustomerAsync(int, string)");
        Assert.Contains(hits, h => h.Label == "dbo.vw_OrderSummary");
    }

    private static string Short(QueryEngine e, string id)
    {
        var label = e.Index.Label(id);
        var withoutParams = label.Split('(')[0];
        return withoutParams.Replace("OrdersController.", "").Replace("<TEntity, TKey>", "");
    }

    private static string Role(QueryEngine e, string id)
        => e.Index.Node(id).Type == NodeTypes.Method && e.Index.ContainingTypeOf(id) is { } t ? e.Index.Node(t).Type : e.Index.Node(id).Type;
}

/// <summary>Traversal corner cases on small synthetic graphs.</summary>
public class TraversalTests
{
    private static GraphNode M(string id, string? type = null) => new(id, NodeTypes.Method, id, null, null, null, "{}");
    private static GraphNode T(string id, string type = NodeTypes.Class) => new(id, type, id, null, null, null, "{}");
    private static GraphEdge E(string s, string t, string type, string key = "", string metadata = "{}") => new(s, t, type, key, Confidence.High, metadata);

    private static QueryEngine Engine(IEnumerable<GraphNode> nodes, IEnumerable<GraphEdge> edges)
        => new(GraphBuilder.Validate(nodes, edges, []));

    [Fact]
    public void Self_recursion_and_longer_cycles_terminate_and_are_reported_once()
    {
        var e = Engine(
            [M("a"), M("b"), M("c"), M("d")],
            [E("a", "a", EdgeTypes.Calls), E("a", "b", EdgeTypes.Calls), E("b", "c", EdgeTypes.Calls), E("c", "a", EdgeTypes.Calls), E("c", "d", EdgeTypes.Calls)]);

        var callees = e.Callees("a");
        Assert.Equal(["1 b", "2 c", "3 d"], Q.Hits(callees));
        Assert.Equal(["a > a", "a > b > c > a"], callees.Cycles.Select(c => string.Join(" > ", c.NodeIds)));

        var callers = e.Callers("d");
        Assert.Equal(["1 c", "2 b", "3 a"], Q.Hits(callers));
        Assert.Equal(["a > a", "a > c > b > a"], callers.Cycles.Select(c => string.Join(" > ", c.NodeIds)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Depth_limit_truncates_and_says_so()
    {
        var e = Engine([M("a"), M("b"), M("c")], [E("a", "b", EdgeTypes.Calls), E("b", "c", EdgeTypes.Calls)]);
        var limited = e.Callees("a", maxDepth: 1);
        Assert.Equal(["1 b"], Q.Hits(limited));
        Assert.True(limited.Truncated);
        Assert.False(e.Callees("a", maxDepth: 2).Truncated);
    }

    [Fact]
    public void Without_a_receiver_type_every_implementation_is_a_flagged_possibility()
    {
        // Interface member i.Run implemented by x.Run and y.Run; caller calls i.Run with no recorded receiver.
        var e = Engine(
            [T("I", NodeTypes.Interface), T("X"), T("Y"), M("i.Run"), M("x.Run"), M("y.Run"), M("caller")],
            [
                E("I", "i.Run", EdgeTypes.Contains), E("X", "x.Run", EdgeTypes.Contains), E("Y", "y.Run", EdgeTypes.Contains),
                E("X", "I", EdgeTypes.Implements), E("Y", "I", EdgeTypes.Implements),
                E("x.Run", "i.Run", EdgeTypes.Implements), E("y.Run", "i.Run", EdgeTypes.Implements),
                E("caller", "i.Run", EdgeTypes.Calls, "Invocation:"),
            ]);

        Assert.Equal(["1 I.i.Run", "1 X.x.Run <ViaImplementation>", "1 Y.y.Run <ViaImplementation>"], Q.Hits(e.Callees("caller"))); // labels: Type.member
        Assert.Equal(["1 caller <ViaInterface>"], Q.Hits(e.Callers("y.Run")));
    }

    [Fact]
    public void A_receiver_type_restricts_implementations_to_its_subtypes()
    {
        var e = Engine(
            [T("I", NodeTypes.Interface), T("IX", NodeTypes.Interface), T("X"), T("Y"), M("i.Run"), M("x.Run"), M("y.Run"), M("caller")],
            [
                E("I", "i.Run", EdgeTypes.Contains), E("X", "x.Run", EdgeTypes.Contains), E("Y", "y.Run", EdgeTypes.Contains),
                E("IX", "I", EdgeTypes.Inherits), E("X", "IX", EdgeTypes.Implements), E("Y", "I", EdgeTypes.Implements),
                E("x.Run", "i.Run", EdgeTypes.Implements), E("y.Run", "i.Run", EdgeTypes.Implements),
                E("caller", "i.Run", EdgeTypes.Calls, "Invocation:IX", """{"receiverTypeId":"IX"}"""),
            ]);

        Assert.Equal(["1 I.i.Run", "1 X.x.Run <ViaImplementation>"], Q.Hits(e.Callees("caller")));
        Assert.Empty(e.Callers("y.Run").Hits);                      // a call through IX cannot reach Y
        Assert.Equal(["1 caller <ViaInterface>"], Q.Hits(e.Callers("x.Run")));
    }

    [Fact]
    public void Wrong_node_type_is_rejected_with_a_clear_message()
    {
        var e = Engine([T("X"), M("m")], [E("X", "m", EdgeTypes.Contains)]);
        var error = Assert.Throws<ArgumentException>(() => e.Callers("X"));
        Assert.Contains("callers needs a Method/StoredProcedure/Function node", error.Message);
    }
}
