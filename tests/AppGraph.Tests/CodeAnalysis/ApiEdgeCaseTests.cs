using AppGraph.Core.Api;
using AppGraph.Core.Diagnostics;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>Stage 2d paths that SampleShop does not exercise, on in-memory projects compiled against real ASP.NET Core.</summary>
public class ApiEdgeCaseTests
{
    private const string P = "A/A.csproj|";

    private static async Task<ApiSurface> Analyze(params (string Path, string Code)[] files)
    {
        using var sln = new AdhocSolution();
        sln.AddProject("A", files.ToDictionary(f => f.Path, f => f.Code), extraReferences: AdhocSolution.AspNetCoreReferences);
        return await sln.AnalyzeApiAsync();
    }

    private static List<string> Endpoints(ApiSurface api, string fromSuffix)
        => api.Exposes.Where(e => e.FromId.EndsWith(fromSuffix)).Select(e => e.EndpointId).ToList();

    [Fact]
    public async Task Attribute_route_combination_tokens_and_overrides()
    {
        var api = await Analyze(("C.cs", """
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Mvc;
            namespace N;
            [ApiController]
            [Route("api/[controller]")]
            [Route("v2/[controller]")]
            public class WidgetsController : ControllerBase
            {
                [HttpGet("[action]/{id}")] public IActionResult Details(int id) => Ok();
                [HttpGet] public Task<IActionResult> ListAsync() => Task.FromResult<IActionResult>(Ok());
                [HttpPost("~/absolute")] public IActionResult Absolute() => Ok();
                [HttpPut("/rooted/{id}")] public IActionResult Rooted(int id) => Ok();
                [HttpGet("named"), ActionName("Renamed")] public IActionResult Original() => Ok();
                [Route("both")] [HttpGet] [HttpPost] public IActionResult Both() => Ok();
                [HttpGet("one")] [HttpDelete("two")] public IActionResult TwoVerbs() => Ok();
                [AcceptVerbs("GET", "HEAD", Route = "accept")] public IActionResult Accept() => Ok();
                [Route("any")] public IActionResult AnyVerb() => Ok();
                [HttpGet("[[literal]]")] public IActionResult Escaped() => Ok();
                [NonAction] public IActionResult Hidden() => Ok();
                public static IActionResult Static() => null!;
                protected IActionResult NotPublic() => null!;
            }
            """));

        Assert.Equal(["GET /api/Widgets/Details/{id}", "GET /v2/Widgets/Details/{id}"], Endpoints(api, "Details(System.Int32)"));
        Assert.Equal(["GET /api/Widgets", "GET /v2/Widgets"], Endpoints(api, "ListAsync"));
        Assert.Equal(["POST /absolute"], Endpoints(api, "Absolute")); // ~/ ignores the controller route (deduped across both)
        Assert.Equal(["PUT /rooted/{id}"], Endpoints(api, "Rooted(System.Int32)"));
        Assert.Equal(["GET /api/Widgets/named", "GET /v2/Widgets/named"], Endpoints(api, "Original"));
        Assert.Equal(["GET /api/Widgets/both", "GET /v2/Widgets/both", "POST /api/Widgets/both", "POST /v2/Widgets/both"], Endpoints(api, "Both"));
        Assert.Equal(["DELETE /api/Widgets/two", "DELETE /v2/Widgets/two", "GET /api/Widgets/one", "GET /v2/Widgets/one"], Endpoints(api, "TwoVerbs"));
        Assert.Equal(["GET /api/Widgets/accept", "GET /v2/Widgets/accept", "HEAD /api/Widgets/accept", "HEAD /v2/Widgets/accept"], Endpoints(api, "Accept"));
        Assert.Equal(["ANY /api/Widgets/any", "ANY /v2/Widgets/any"], Endpoints(api, "AnyVerb"));
        Assert.Equal(["GET /api/Widgets/[literal]", "GET /v2/Widgets/[literal]"], Endpoints(api, "Escaped"));
        Assert.DoesNotContain(api.Exposes, e => e.FromId.EndsWith("Hidden") || e.FromId.EndsWith("Static") || e.FromId.EndsWith("NotPublic"));
        Assert.Empty(api.Diagnostics);
    }

    [Fact]
    public async Task Inherited_routes_and_actions_from_base_controllers()
    {
        var api = await Analyze(("C.cs", """
            using Microsoft.AspNetCore.Mvc;
            namespace N;
            [Route("api/[controller]")]
            public abstract class BaseApiController : ControllerBase
            {
                [HttpGet("ping")] public IActionResult Ping() => Ok();
                [HttpGet("virtual")] public virtual IActionResult Virt() => Ok();
            }
            public class OrdersController : BaseApiController
            {
                [HttpGet("{id}")] public IActionResult Get(int id) => Ok();
                public override IActionResult Virt() => Ok();
                public override string ToString() => "";
            }
            """));

        Assert.Equal(["N.OrdersController"], api.Controllers.Select(c => c.TypeId[P.Length..])); // abstract base is not a controller
        Assert.Equal(
            [
                "GET /api/Orders/ping <- M:N.BaseApiController.Ping",
                "GET /api/Orders/virtual <- M:N.OrdersController.Virt", // override inherits [HttpGet("virtual")]
                "GET /api/Orders/{id} <- M:N.OrdersController.Get(System.Int32)",
            ],
            api.Exposes.Select(e => $"{e.EndpointId} <- {e.FromId[P.Length..]}"));
    }

    [Fact]
    public async Task Areas_with_attribute_and_conventional_routes()
    {
        var api = await Analyze(
            ("Program.cs", """
                var app = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(args).Build();
                Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions.MapControllerRoute(app, "areas", "{area:exists}/{controller=Home}/{action=Index}/{id?}");
                Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions.MapAreaControllerRoute(app, "billing", "Billing", "pay/{controller}/{action}");
                Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions.MapDefaultControllerRoute(app);
                app.Run();
                """),
            ("C.cs", """
                using Microsoft.AspNetCore.Mvc;
                namespace N;
                [Area("Admin")] [Route("[area]/[controller]")]
                public class UsersController : ControllerBase { [HttpGet] public IActionResult List() => Ok(); }
                [Area("Admin")]
                public class ReportsController : Controller { public IActionResult Daily() => Ok(); }
                [Area("Billing")]
                public class InvoicesController : Controller { [HttpPost] public IActionResult Create() => Ok(); }
                public class HomeController : Controller { public IActionResult Index() => Ok(); }
                """));

        Assert.Equal(
            [
                "ANY /Admin/Reports/Daily/{id?} areas",
                "ANY /Home/Index/{id?} default",
                "GET /Admin/Users -",
                "POST /Billing/Invoices/Create/{id?} areas",
                "POST /pay/Invoices/Create billing",
            ],
            api.Exposes.Select(e => $"{e.EndpointId} {e.ConventionalRouteName ?? "-"}").Order(StringComparer.Ordinal));
        Assert.Equal([null, "Billing", "Admin", "Admin"], api.Controllers.Select(c => c.Area)); // Home, Invoices, Reports, Users
        Assert.Equal(["areas", "billing", "default"], api.ConventionalRoutes.Select(r => r.Name));
        Assert.Equal("Billing", Assert.Single(api.ConventionalRoutes, r => r.Name == "billing").Area);
    }

    [Fact]
    public async Task Minimal_apis_groups_methods_and_handlers()
    {
        var api = await Analyze(
            ("Program.cs", """
                using Microsoft.AspNetCore.Builder;
                using Microsoft.AspNetCore.Http;
                using Microsoft.AspNetCore.Routing;
                var app = WebApplication.CreateBuilder(args).Build();
                var v1 = app.MapGroup("/api").MapGroup("v1/");
                v1.MapGet("/items", Handlers.List);
                v1.MapPost("items", () => Results.Ok());
                app.MapGroup("/direct").MapDelete("/{id}", (int id) => Results.Ok());
                app.MapMethods("/multi", ["PUT", "patch"], Handlers.List);
                app.Map("/any", Handlers.List);
                app.MapPatch("patched", Handlers.List);
                Handlers.Register(app.MapGroup("/unknown"));
                System.Delegate d = Handlers.List;
                app.MapGet("/delegate", d);
                var path = args[0];
                app.MapGet(path, Handlers.List);
                app.Run();

                static class Handlers
                {
                    public static IResult List() => Results.Ok();
                    public static void Register(RouteGroupBuilder group) => group.MapGet("/inside", List);
                }
                """));

        Assert.Equal(
            [
                "ANY /any Method Handlers.List",
                "DELETE /direct/{id} Lambda <Main>",
                "GET /api/v1/items Method Handlers.List",
                "GET /delegate Unresolved <Main>",
                "GET /inside Method Handlers.List",
                "PATCH /multi Method Handlers.List",
                "PATCH /patched Method Handlers.List",
                "POST /api/v1/items Lambda <Main>",
                "PUT /multi Method Handlers.List",
            ],
            api.Exposes.Select(e => $"{e.EndpointId} {e.HandlerKind} {(e.FromId.Contains("{Main}$") ? "<Main>" : "Handlers.List")}"));
        Assert.All(api.Exposes, e => Assert.Equal(EndpointSource.MinimalApi, e.Source));

        Assert.Equal(
            [(DiagnosticCodes.RouteNotConstant, 16), (DiagnosticCodes.RouteGroupPrefixUnresolved, 22)],
            api.Diagnostics.Select(d => (d.Code, d.Location!.StartLine)).OrderBy(d => d.Code));
    }

    [Fact]
    public async Task Controller_detection_and_unroutable_actions()
    {
        var api = await Analyze(("C.cs", """
            using Microsoft.AspNetCore.Mvc;
            namespace N;
            public class PocoController { public string Hello() => "hi"; }
            [Controller] public class Marked { [HttpGet("marked")] public string Get() => ""; }
            [NonController] public class NotAController : ControllerBase { }
            public class GenericController<T> : ControllerBase { }
            internal class InternalController : ControllerBase { }
            [ApiController] public class NoRouteController : ControllerBase { public IActionResult Lost() => Ok(); }
            """));

        Assert.Equal(
            ["N.Marked Attribute High", "N.NoRouteController BaseType High", "N.PocoController NameConvention Low"],
            api.Controllers.Select(c => $"{c.TypeId[P.Length..]} {c.DetectedBy} {c.Confidence}"));
        Assert.Equal(["GET /marked"], Endpoints(api, "M:N.Marked.Get"));

        // No conventional routes exist: the POCO action is unreachable; the [ApiController] action is invalid without a route.
        Assert.Equal(
            [(DiagnosticCodes.ActionNotRoutable, "M:N.PocoController.Hello"), (DiagnosticCodes.ActionNotRoutable, "M:N.NoRouteController.Lost")],
            api.Diagnostics.Select(d => (d.Code, d.Message.Split('\'')[1][P.Length..])));
        Assert.Equal(("Controller", "Low", "ControllerNameConvention"),
            api.TypeRoles.Where(r => r.TypeId.EndsWith("PocoController")).Select(r => (r.Role.ToString(), r.Confidence.ToString(), r.Rule.ToString())).Single());
    }

    [Fact]
    public async Task Duplicate_endpoints_are_reported()
    {
        var api = await Analyze(("C.cs", """
            using Microsoft.AspNetCore.Mvc;
            namespace N;
            [Route("x")] public class AController : ControllerBase { [HttpGet] public IActionResult One() => Ok(); }
            [Route("x")] public class BController : ControllerBase { [HttpGet] public IActionResult Two() => Ok(); }
            """));

        Assert.Equal(["GET /x"], api.Endpoints.Select(e => e.Id));
        Assert.Equal(2, api.Exposes.Count);
        Assert.Equal(DiagnosticCodes.DuplicateEndpoint, Assert.Single(api.Diagnostics).Code);
    }

    [Fact]
    public async Task Role_rules_in_priority_order()
    {
        var api = await Analyze(("C.cs", """
            using System.Data.Common;
            using Microsoft.Extensions.DependencyInjection;
            namespace N;
            public abstract class AdoBase { protected object? Run(DbCommand c) => c.ExecuteScalar(); }
            public class CustomerStore : AdoBase { }
            public class Derived : CustomerStore { }
            public interface IClock { }
            public class SystemClock : IClock { }
            public class AuditService { }
            public class LegacyRepository { }
            public interface IThingService { }
            public interface IStore { }
            public class ConcreteStore : IStore { void Q(DbCommand c) => c.ExecuteNonQuery(); }
            public static class Setup
            {
                public static void Add(IServiceCollection s) => s.AddSingleton<IClock, SystemClock>();
            }
            """));

        Assert.Equal(
            [
                "AdoBase Repository High DataAccessCalls",
                "AuditService Service Low NameConvention",
                "ConcreteStore Repository High DataAccessCalls",
                "CustomerStore Repository High RepositoryBaseClass",
                "Derived Repository High RepositoryBaseClass",
                "IClock Service High DiServiceInterface",
                "IStore Repository High ImplementedBy",
                "IThingService Service Low NameConvention",
                "LegacyRepository Repository Low NameConvention",
                "SystemClock Service High DiImplementation",
            ],
            api.TypeRoles.Select(r => $"{r.TypeId[(P.Length + 2)..]} {r.Role} {r.Confidence} {r.Rule}"));
    }

    [Fact]
    public async Task Configuring_ef_core_is_not_data_access()
    {
        // Found on a real application: Program.cs configured EF (UseSqlServer().EnableRetryOnFailure()) and was classified
        // as a Repository. Configuration calls live in EF's assemblies but access no data.
        using var sln = new AdhocSolution();
        sln.AddProject("A", new Dictionary<string, string>
        {
            ["Startup.cs"] = """
                using Microsoft.EntityFrameworkCore;
                using Microsoft.Extensions.DependencyInjection;
                namespace N;
                public class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options) { public DbSet<Item> Items => Set<Item>(); }
                public class Item { public int Id { get; set; } }
                public static class Startup
                {
                    public static void Configure(IServiceCollection services)
                        => services.AddDbContext<ShopContext>(o => o.EnableSensitiveDataLogging().EnableDetailedErrors());
                }
                public class ItemReader(ShopContext db)
                {
                    public Task<List<Item>> All() => db.Items.ToListAsync();
                }
                public class ItemWriter(ShopContext db)
                {
                    public int Save() => db.SaveChanges();
                }
                """,
        }, extraReferences: AdhocSolution.AspNetCoreReferences.AddRange(AdhocSolution.DataAccessReferences));
        var api = await sln.AnalyzeApiAsync();

        string? Role(string type) => api.TypeRoles.SingleOrDefault(r => r.TypeId == P + "N." + type) is { } r ? $"{r.Role} {r.Rule}" : null;
        Assert.Null(Role("Startup"));
        Assert.Equal("Repository DataAccessCalls", Role("ItemReader"));   // ToListAsync (EntityFrameworkQueryableExtensions)
        Assert.Equal("Repository DataAccessCalls", Role("ItemWriter"));   // DbContext.SaveChanges
        Assert.Equal("Repository DbContextBaseType", Role("ShopContext"));
    }
}
