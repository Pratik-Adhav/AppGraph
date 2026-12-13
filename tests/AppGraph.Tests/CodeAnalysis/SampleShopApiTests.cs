using AppGraph.Core.Api;
using AppGraph.Tests.Discovery;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>Stage 2d: SampleShop API surface must match fixtures/SampleShop/EXPECTED.md exactly.</summary>
[Collection(DiscoveryCollection.Name)]
public class SampleShopApiTests(DiscoveryFixture fixture)
{
    private readonly ApiSurface _api = fixture.SampleShopApi;

    private const string Api = "src/SampleShop.Api/SampleShop.Api.csproj|";

    [Fact]
    public void Endpoints_exactly()
        => Assert.Equal(
            [
                "ANY /Status/Index/{id?}",
                "GET /Status/Version/{id?}",
                "GET /api/Products",
                "GET /api/Products/{id:int}",
                "GET /api/health",
                "GET /api/orders/{id:int}",
                "GET /api/pricing/quote",
                "POST /api/orders",
            ],
            _api.Endpoints.Select(e => e.Id));

    [Fact]
    public void Endpoint_nodes_split_verb_and_route()
    {
        var endpoint = Assert.Single(_api.Endpoints, e => e.Id == "GET /api/Products/{id:int}");
        Assert.Equal(("GET", "/api/Products/{id:int}"), (endpoint.HttpMethod, endpoint.Route));
    }

    /// <summary>endpoint | source | handler kind | from | controller | conventional route | location.</summary>
    [Fact]
    public void Exposes_edges_exactly()
        => Assert.Equal(
            [
                "ANY /Status/Index/{id?} | ConventionalRoute | Method | M:SampleShop.Api.Controllers.StatusController.Index | StatusController | default | Controllers/StatusController.cs:8",
                "GET /Status/Version/{id?} | ConventionalRoute | Method | M:SampleShop.Api.Controllers.StatusController.Version | StatusController | default | Controllers/StatusController.cs:10",
                "GET /api/Products | AttributeRoute | Method | M:SampleShop.Api.Controllers.ProductsController.GetAll | ProductsController | - | Controllers/ProductsController.cs:15",
                "GET /api/Products/{id:int} | AttributeRoute | Method | M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32) | ProductsController | - | Controllers/ProductsController.cs:19",
                "GET /api/health | MinimalApi | Method | M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth | - | - | Program.cs:32",
                "GET /api/orders/{id:int} | AttributeRoute | Method | M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32) | OrdersController | - | Controllers/OrdersController.cs:15",
                "GET /api/pricing/quote | MinimalApi | Lambda | M:Program.{Main}$(System.String[]) | - | - | Program.cs:33",
                "POST /api/orders | AttributeRoute | Method | M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | OrdersController | - | Controllers/OrdersController.cs:22",
            ],
            _api.Exposes.Select(e =>
                $"{e.EndpointId} | {e.Source} | {e.HandlerKind} | {e.FromId.Replace(Api, "")} | " +
                $"{(e.ControllerTypeId is null ? "-" : e.ControllerTypeId[(e.ControllerTypeId.LastIndexOf('.') + 1)..])} | {e.ConventionalRouteName ?? "-"} | " +
                $"{e.Location.Path.Replace("src/SampleShop.Api/", "")}:{e.Location.StartLine}"));

    [Fact]
    public void Controllers_exactly()
        => Assert.Equal(
            [
                "SampleShop.Api.Controllers.OrdersController Orders api=True routes=[api/orders] BaseType High",
                "SampleShop.Api.Controllers.ProductsController Products api=True routes=[api/[controller]] BaseType High",
                "SampleShop.Api.Controllers.StatusController Status api=False routes=[] BaseType High",
            ],
            _api.Controllers.Select(c =>
                $"{c.TypeId.Replace(Api, "")} {c.Name} api={c.IsApiController} routes=[{string.Join(",", c.RouteTemplates)}] {c.DetectedBy} {c.Confidence}"));

    [Fact]
    public void Conventional_routes()
    {
        var route = Assert.Single(_api.ConventionalRoutes);
        Assert.Equal(("default", "{controller=Home}/{action=Index}/{id?}", (string?)null), (route.Name, route.Pattern, route.Area));
        Assert.Equal(("src/SampleShop.Api/Program.cs", 29), (route.Location.Path, route.Location.StartLine));
        Assert.Equal(Api + "M:Program.{Main}$(System.String[])", route.RegisteredInId);
    }

    [Fact]
    public void Type_roles_exactly()
        => Assert.Equal(
            [
                "Api|SampleShop.Api.Controllers.OrdersController Controller High ControllerBaseType",
                "Api|SampleShop.Api.Controllers.ProductsController Controller High ControllerBaseType",
                "Api|SampleShop.Api.Controllers.StatusController Controller High ControllerBaseType",
                "Data|SampleShop.Data.Ado.OrderAdminCommands Repository High DataAccessCalls",
                "Data|SampleShop.Data.Ef.CatalogRepository Repository High DataAccessCalls",
                "Data|SampleShop.Data.Ef.SampleShopDbContext Repository High DbContextBaseType",
                "Data|SampleShop.Data.IDbConnectionFactory Service High DiServiceInterface",
                "Data|SampleShop.Data.IOrderRepository Repository High DiServiceInterface",
                "Data|SampleShop.Data.IProductRepository Repository High DiServiceInterface",
                "Data|SampleShop.Data.IRepository`2 Repository High ImplementedBy",
                "Data|SampleShop.Data.OrderRepository Repository High DataAccessCalls",
                "Data|SampleShop.Data.ProductRepository Repository High DataAccessCalls",
                "Data|SampleShop.Data.SqlConnectionFactory Service High DiImplementation",
                "Services|SampleShop.Services.IOrderService Service High DiServiceInterface",
                "Services|SampleShop.Services.IPricingService Service High DiServiceInterface",
                "Services|SampleShop.Services.IProductService Service High DiServiceInterface",
                "Services|SampleShop.Services.OrderService Service High DiImplementation",
                "Services|SampleShop.Services.PricingService Service High DiImplementation",
                "Services|SampleShop.Services.ProductService Service High DiImplementation",
            ],
            _api.TypeRoles.Select(r => $"{Short(r.TypeId)} {r.Role} {r.Confidence} {r.Rule}"));

    [Fact]
    public void Role_evidence_is_specific()
    {
        Assert.StartsWith("calls Dapper (M:Dapper.SqlMapper.", Role("Data|SampleShop.Data.ProductRepository").Evidence);
        Assert.Equal(
            "registered in DI as Scoped implementation of SampleShop.Services.IProductService (src/SampleShop.Api/Program.cs:14)",
            Role("Services|SampleShop.Services.ProductService").Evidence);
        Assert.DoesNotContain(_api.TypeRoles, r => r.TypeId.EndsWith("RepositoryBase")); // no evidence: left unclassified
    }

    [Fact]
    public void No_diagnostics() => Assert.Empty(_api.Diagnostics);

    [Fact]
    public void Two_runs_produce_identical_api_surfaces()
        => Assert.Equal(
            System.Text.Json.JsonSerializer.Serialize(fixture.SampleShopApi),
            System.Text.Json.JsonSerializer.Serialize(fixture.SampleShopApiSecondRun));

    private TypeRole Role(string shortId) => Assert.Single(_api.TypeRoles, r => Short(r.TypeId) == shortId);

    private static string Short(string id) => id
        .Replace("src/SampleShop.Api/SampleShop.Api.csproj|", "Api|")
        .Replace("src/SampleShop.Data/SampleShop.Data.csproj|", "Data|")
        .Replace("src/SampleShop.Services/SampleShop.Services.csproj|", "Services|");
}
