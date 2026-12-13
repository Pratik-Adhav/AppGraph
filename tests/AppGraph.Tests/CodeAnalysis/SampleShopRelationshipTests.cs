using AppGraph.Core.Relationships;
using AppGraph.Tests.Discovery;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>Stage 2c: SampleShop relationships must match fixtures/SampleShop/EXPECTED.md exactly.</summary>
[Collection(DiscoveryCollection.Name)]
public class SampleShopRelationshipTests(DiscoveryFixture fixture)
{
    private readonly RelationshipInventory _r = fixture.SampleShopRelationships;

    private static readonly Dictionary<string, string> Abbreviations = new()
    {
        ["src/SampleShop.Api/SampleShop.Api.csproj"] = "Api",
        ["src/SampleShop.Data/SampleShop.Data.csproj"] = "Data",
        ["src/SampleShop.Services/SampleShop.Services.csproj"] = "Services",
        ["src/SampleShop.Shared/SampleShop.Shared.csproj"] = "Shared",
        ["tests/SampleShop.Tests/SampleShop.Tests.csproj"] = "Tests",
    };

    [Fact]
    public void Project_dependencies() => Assert.Equal(
    [
        "Api -> Services",
        "Services -> Data",
        "Tests -> Services",
    ], _r.ProjectDependencies.Select(p => $"{A(p.FromProjectId)} -> {A(p.ToProjectId)}"));

    [Fact]
    public void Inherits_and_implements() => Assert.Equal(
    [
        "Data|SampleShop.Data.IOrderRepository Inherits Data|SampleShop.Data.IRepository`2",
        "Data|SampleShop.Data.IProductRepository Inherits Data|SampleShop.Data.IRepository`2",
        "Data|SampleShop.Data.OrderRepository Implements Data|SampleShop.Data.IOrderRepository",
        "Data|SampleShop.Data.OrderRepository Inherits Data|SampleShop.Data.RepositoryBase",
        "Data|SampleShop.Data.ProductRepository Implements Data|SampleShop.Data.IProductRepository",
        "Data|SampleShop.Data.ProductRepository Inherits Data|SampleShop.Data.RepositoryBase",
        "Data|SampleShop.Data.SqlConnectionFactory Implements Data|SampleShop.Data.IDbConnectionFactory",
        "Services|SampleShop.Services.OrderService Implements Services|SampleShop.Services.IOrderService",
        "Services|SampleShop.Services.PricingService Implements Services|SampleShop.Services.IPricingService",
        "Services|SampleShop.Services.ProductService Implements Services|SampleShop.Services.IProductService",
    ], _r.TypeRelationships.Select(r => $"{A(r.FromTypeId)} {r.Kind} {A(r.ToTypeId)}"));

    /// <summary>caller | caller kind | call kind | target kind | target | call sites (file:line).</summary>
    [Fact]
    public void Calls() => Assert.Equal(
    [
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions.MapControllerRoute(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String,System.String,System.Object,System.Object,System.Object)@Microsoft.AspNetCore.Mvc.Core | Program.cs:29",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions.MapControllers(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)@Microsoft.AspNetCore.Mvc.Core | Program.cs:28",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.MapGet(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String,System.Delegate)@Microsoft.AspNetCore.Routing | Program.cs:32,Program.cs:33",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.MapGroup(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String)@Microsoft.AspNetCore.Routing | Program.cs:31",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.HttpsPolicyBuilderExtensions.UseHttpsRedirection(Microsoft.AspNetCore.Builder.IApplicationBuilder)@Microsoft.AspNetCore.HttpsPolicy | Program.cs:27",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.OpenApiEndpointRouteBuilderExtensions.MapOpenApi(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String)@Microsoft.AspNetCore.OpenApi | Program.cs:24",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(System.String[])@Microsoft.AspNetCore | Program.cs:5",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.WebApplication.Run(System.String)@Microsoft.AspNetCore | Program.cs:35",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Builder.WebApplicationBuilder.Build@Microsoft.AspNetCore | Program.cs:20",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.Extensions.Configuration.ConfigurationExtensions.GetConnectionString(Microsoft.Extensions.Configuration.IConfiguration,System.String)@Microsoft.Extensions.Configuration.Abstractions | Program.cs:7",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.Extensions.DependencyInjection.MvcServiceCollectionExtensions.AddControllers(Microsoft.Extensions.DependencyInjection.IServiceCollection)@Microsoft.AspNetCore.Mvc | Program.cs:17",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.Extensions.DependencyInjection.OpenApiServiceCollectionExtensions.AddOpenApi(Microsoft.Extensions.DependencyInjection.IServiceCollection)@Microsoft.AspNetCore.OpenApi | Program.cs:18",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddScoped``2(Microsoft.Extensions.DependencyInjection.IServiceCollection)@Microsoft.Extensions.DependencyInjection.Abstractions | Program.cs:11,Program.cs:12,Program.cs:14,Program.cs:15",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton``1(Microsoft.Extensions.DependencyInjection.IServiceCollection,``0)@Microsoft.Extensions.DependencyInjection.Abstractions | Program.cs:10",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton``2(Microsoft.Extensions.DependencyInjection.IServiceCollection)@Microsoft.Extensions.DependencyInjection.Abstractions | Program.cs:13",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | External | ext:M:Microsoft.Extensions.Hosting.HostEnvironmentEnvExtensions.IsDevelopment(Microsoft.Extensions.Hosting.IHostEnvironment)@Microsoft.Extensions.Hosting.Abstractions | Program.cs:22",
        "Api|M:Program.{Main}$(System.String[]) | Member | MethodReference | SolutionMember | Api|M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth | Program.cs:32",
        "Api|M:Program.{Main}$(System.String[]) | Member | ObjectCreation | SolutionMember | Data|M:SampleShop.Data.SqlConnectionFactory.#ctor(System.String) | Program.cs:10",
        "Api|M:Program.{Main}$(System.String[]) | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32) | Program.cs:33",
        "Api|M:Program.{Main}$(System.String[]) | Member | ObjectCreation | External | ext:M:System.InvalidOperationException.#ctor(System.String)@System.Runtime | Program.cs:8",
        "Api|M:Program.{Main}$(System.String[]) | Member | PropertyGet | External | ext:P:Microsoft.AspNetCore.Builder.WebApplication.Environment@Microsoft.AspNetCore | Program.cs:22",
        "Api|M:Program.{Main}$(System.String[]) | Member | PropertyGet | External | ext:P:Microsoft.AspNetCore.Builder.WebApplicationBuilder.Configuration@Microsoft.AspNetCore | Program.cs:7",
        "Api|M:Program.{Main}$(System.String[]) | Member | PropertyGet | External | ext:P:Microsoft.AspNetCore.Builder.WebApplicationBuilder.Services@Microsoft.AspNetCore | Program.cs:10,Program.cs:11,Program.cs:12,Program.cs:13,Program.cs:14,Program.cs:15,Program.cs:17,Program.cs:18",
        "Api|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32) | Member | Conversion | External | ext:M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0}@Microsoft.AspNetCore.Mvc.Core | OrdersController.cs:19",
        "Api|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.NotFound@Microsoft.AspNetCore.Mvc.Core | OrdersController.cs:19",
        "Api|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.Ok(System.Object)@Microsoft.AspNetCore.Mvc.Core | OrdersController.cs:19",
        "Api|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32) | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32) | OrdersController.cs:18",
        "Api|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | Member | Conversion | External | ext:M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0}@Microsoft.AspNetCore.Mvc.Core | OrdersController.cs:26",
        "Api|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.CreatedAtAction(System.String,System.Object,System.Object)@Microsoft.AspNetCore.Mvc.Core | OrdersController.cs:26",
        "Api|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | OrdersController.cs:25",
        "Api|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | Member | PropertyGet | SolutionMember | Api|P:SampleShop.Api.Controllers.PlaceOrderRequest.CustomerId | OrdersController.cs:25",
        "Api|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | Member | PropertyGet | SolutionMember | Api|P:SampleShop.Api.Controllers.PlaceOrderRequest.ProductId | OrdersController.cs:25",
        "Api|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | Member | PropertyGet | SolutionMember | Api|P:SampleShop.Api.Controllers.PlaceOrderRequest.Quantity | OrdersController.cs:25",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetAll | Member | Conversion | External | ext:M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0}@Microsoft.AspNetCore.Mvc.Core | ProductsController.cs:17",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetAll | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.Ok(System.Object)@Microsoft.AspNetCore.Mvc.Core | ProductsController.cs:17",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetAll | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.IProductService.GetProductsAsync | ProductsController.cs:17",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32) | Member | Conversion | External | ext:M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0}@Microsoft.AspNetCore.Mvc.Core | ProductsController.cs:23",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.NotFound@Microsoft.AspNetCore.Mvc.Core | ProductsController.cs:23",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32) | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.Ok(System.Object)@Microsoft.AspNetCore.Mvc.Core | ProductsController.cs:23",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32) | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.IProductService.GetProductAsync(System.Int32) | ProductsController.cs:22",
        "Api|M:SampleShop.Api.Controllers.StatusController.Index | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.Content(System.String)@Microsoft.AspNetCore.Mvc.Core | StatusController.cs:8",
        "Api|M:SampleShop.Api.Controllers.StatusController.Version | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Mvc.ControllerBase.Content(System.String)@Microsoft.AspNetCore.Mvc.Core | StatusController.cs:11",
        "Api|M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth | Member | Invocation | External | ext:M:Microsoft.AspNetCore.Http.Results.Ok``1(``0)@Microsoft.AspNetCore.Http.Results | HealthEndpoints.cs:5",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Member | ObjectCreation | External | ext:M:Microsoft.Data.SqlClient.SqlCommand.#ctor(System.String,Microsoft.Data.SqlClient.SqlConnection)@Microsoft.Data.SqlClient | OrderAdminCommands.cs:17",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Member | ObjectCreation | External | ext:M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String)@Microsoft.Data.SqlClient | OrderAdminCommands.cs:16",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Member | Invocation | External | ext:M:Microsoft.Data.SqlClient.SqlParameterCollection.AddWithValue(System.String,System.Object)@Microsoft.Data.SqlClient | OrderAdminCommands.cs:18",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Member | Invocation | External | ext:M:System.Data.Common.DbCommand.ExecuteNonQueryAsync@System.Data.Common | OrderAdminCommands.cs:20",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Member | Invocation | External | ext:M:System.Data.Common.DbConnection.OpenAsync@System.Data.Common | OrderAdminCommands.cs:19",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Member | PropertySet | External | ext:P:Microsoft.Data.SqlClient.SqlCommand.CommandType@Microsoft.Data.SqlClient | OrderAdminCommands.cs:17",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Member | PropertyGet | External | ext:P:Microsoft.Data.SqlClient.SqlCommand.Parameters@Microsoft.Data.SqlClient | OrderAdminCommands.cs:18",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Member | ObjectCreation | External | ext:M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String)@Microsoft.Data.SqlClient | OrderAdminCommands.cs:25",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Member | Invocation | External | ext:M:Microsoft.Data.SqlClient.SqlConnection.CreateCommand@Microsoft.Data.SqlClient | OrderAdminCommands.cs:26",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Member | Invocation | External | ext:M:Microsoft.Data.SqlClient.SqlParameterCollection.AddWithValue(System.String,System.Object)@Microsoft.Data.SqlClient | OrderAdminCommands.cs:28",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Member | Invocation | External | ext:M:System.Data.Common.DbCommand.ExecuteScalarAsync@System.Data.Common | OrderAdminCommands.cs:30",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Member | Invocation | External | ext:M:System.Data.Common.DbConnection.OpenAsync@System.Data.Common | OrderAdminCommands.cs:29",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Member | PropertySet | External | ext:P:Microsoft.Data.SqlClient.SqlCommand.CommandText@Microsoft.Data.SqlClient | OrderAdminCommands.cs:27",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Member | PropertyGet | External | ext:P:Microsoft.Data.SqlClient.SqlCommand.Parameters@Microsoft.Data.SqlClient | OrderAdminCommands.cs:28",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String) | Member | ObjectCreation | External | ext:M:Microsoft.Data.SqlClient.SqlCommand.#ctor(System.String,Microsoft.Data.SqlClient.SqlConnection)@Microsoft.Data.SqlClient | OrderAdminCommands.cs:37",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String) | Member | ObjectCreation | External | ext:M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String)@Microsoft.Data.SqlClient | OrderAdminCommands.cs:36",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String) | Member | Invocation | External | ext:M:System.Data.Common.DbCommand.ExecuteNonQueryAsync@System.Data.Common | OrderAdminCommands.cs:39",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String) | Member | Invocation | External | ext:M:System.Data.Common.DbConnection.OpenAsync@System.Data.Common | OrderAdminCommands.cs:38",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync(System.Threading.CancellationToken)@Microsoft.EntityFrameworkCore | CatalogRepository.cs:17",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.DbSet`1.Add(`0)@Microsoft.EntityFrameworkCore | CatalogRepository.cs:16",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String) | Member | ObjectCreation | SynthesizedMember | Data|M:SampleShop.Data.Ef.Category.#ctor | CatalogRepository.cs:16",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String) | Member | PropertySet | SolutionMember | Data|P:SampleShop.Data.Ef.Category.Name | CatalogRepository.cs:16",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.SampleShopDbContext.Categories | CatalogRepository.cs:16",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.DeleteCustomerAsync(System.Int32) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlAsync(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade,System.FormattableString,System.Threading.CancellationToken)@Microsoft.EntityFrameworkCore.Relational | CatalogRepository.cs:31",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.DeleteCustomerAsync(System.Int32) | Member | PropertyGet | External | ext:P:Microsoft.EntityFrameworkCore.DbContext.Database@Microsoft.EntityFrameworkCore | CatalogRepository.cs:31",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync``1(System.Linq.IQueryable{``0},System.Threading.CancellationToken)@Microsoft.EntityFrameworkCore | CatalogRepository.cs:26",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.FromSql``1(Microsoft.EntityFrameworkCore.DbSet{``0},System.FormattableString)@Microsoft.EntityFrameworkCore.Relational | CatalogRepository.cs:26",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.SampleShopDbContext.AuditEntries | CatalogRepository.cs:26",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync``1(System.Linq.IQueryable{``0},System.Threading.CancellationToken)@Microsoft.EntityFrameworkCore | CatalogRepository.cs:12",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync | Member | Invocation | External | ext:M:System.Linq.Queryable.OrderBy``2(System.Linq.IQueryable{``0},System.Linq.Expressions.Expression{System.Func{``0,``1}})@System.Linq.Queryable | CatalogRepository.cs:12",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.Category.Name | CatalogRepository.cs:12",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.SampleShopDbContext.Categories | CatalogRepository.cs:12",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ExecuteUpdateAsync``1(System.Linq.IQueryable{``0},System.Linq.Expressions.Expression{System.Func{Microsoft.EntityFrameworkCore.Query.SetPropertyCalls{``0},Microsoft.EntityFrameworkCore.Query.SetPropertyCalls{``0}}},System.Threading.CancellationToken)@Microsoft.EntityFrameworkCore | CatalogRepository.cs:21",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.Query.SetPropertyCalls`1.SetProperty``1(System.Func{`0,``0},``0)@Microsoft.EntityFrameworkCore | CatalogRepository.cs:23",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) | Member | Invocation | External | ext:M:System.Linq.Queryable.Where``1(System.Linq.IQueryable{``0},System.Linq.Expressions.Expression{System.Func{``0,System.Boolean}})@System.Linq.Queryable | CatalogRepository.cs:21",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.Customer.CustomerId | CatalogRepository.cs:22",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.Customer.FullName | CatalogRepository.cs:23",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.SampleShopDbContext.People | CatalogRepository.cs:21",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync``1(System.Linq.IQueryable{``0},System.Threading.CancellationToken)@Microsoft.EntityFrameworkCore | CatalogRepository.cs:35",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.FromSqlRaw``1(Microsoft.EntityFrameworkCore.DbSet{``0},System.String,System.Object[])@Microsoft.EntityFrameworkCore.Relational | CatalogRepository.cs:35",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.SampleShopDbContext.People | CatalogRepository.cs:35",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions{SampleShop.Data.Ef.SampleShopDbContext}) | Member | ConstructorInitializer | External | ext:M:Microsoft.EntityFrameworkCore.DbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions)@Microsoft.EntityFrameworkCore | SampleShopDbContext.cs:7",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder`1.HasKey(System.Linq.Expressions.Expression{System.Func{`0,System.Object}})@Microsoft.EntityFrameworkCore | SampleShopDbContext.cs:22",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.ModelBuilder.Entity``1(System.Action{Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder{``0}})@Microsoft.EntityFrameworkCore | SampleShopDbContext.cs:19",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) | Member | Invocation | External | ext:M:Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions.ToTable``1(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder{``0},System.String,System.String)@Microsoft.EntityFrameworkCore.Relational | SampleShopDbContext.cs:21",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Ef.OrderAuditEntry.AuditId | SampleShopDbContext.cs:22",
        "Data|M:SampleShop.Data.Entities.Order.CanBeCancelled | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Entities.Order.Status | Order.Rules.cs:5",
        "Data|M:SampleShop.Data.OrderRepository.#ctor(SampleShop.Data.IDbConnectionFactory) | Member | ConstructorInitializer | SolutionMember | Data|M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory) | OrderRepository.cs:9",
        "Data|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | Member | Invocation | External | ext:M:Dapper.SqlMapper.ExecuteScalarAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})@Dapper | OrderRepository.cs:24",
        "Data|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IDbConnectionFactory.Create | OrderRepository.cs:23",
        "Data|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.RepositoryBase.Connections | OrderRepository.cs:23",
        "Data|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32) | Member | Invocation | External | ext:M:Dapper.SqlMapper.QuerySingleOrDefaultAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})@Dapper | OrderRepository.cs:16",
        "Data|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IDbConnectionFactory.Create | OrderRepository.cs:15",
        "Data|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.RepositoryBase.Connections | OrderRepository.cs:15",
        "Data|M:SampleShop.Data.ProductRepository.#ctor(SampleShop.Data.IDbConnectionFactory) | Member | ConstructorInitializer | SolutionMember | Data|M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory) | ProductRepository.cs:13",
        "Data|M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32) | Member | Invocation | External | ext:M:Dapper.SqlMapper.ExecuteAsync(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})@Dapper | ProductRepository.cs:36",
        "Data|M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IDbConnectionFactory.Create | ProductRepository.cs:35",
        "Data|M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.RepositoryBase.Connections | ProductRepository.cs:35",
        "Data|M:SampleShop.Data.ProductRepository.GetAllAsync | Member | Invocation | External | ext:M:Dapper.SqlMapper.QueryAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})@Dapper | ProductRepository.cs:20",
        "Data|M:SampleShop.Data.ProductRepository.GetAllAsync | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IDbConnectionFactory.Create | ProductRepository.cs:19",
        "Data|M:SampleShop.Data.ProductRepository.GetAllAsync | Member | Invocation | External | ext:M:System.Linq.Enumerable.ToList``1(System.Collections.Generic.IEnumerable{``0})@System.Linq | ProductRepository.cs:22",
        "Data|M:SampleShop.Data.ProductRepository.GetAllAsync | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.RepositoryBase.Connections | ProductRepository.cs:19",
        "Data|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32) | Member | Invocation | External | ext:M:Dapper.SqlMapper.QuerySingleOrDefaultAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})@Dapper | ProductRepository.cs:28",
        "Data|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IDbConnectionFactory.Create | ProductRepository.cs:27",
        "Data|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.RepositoryBase.Connections | ProductRepository.cs:27",
        "Data|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean) | Member | Invocation | External | ext:M:Dapper.SqlMapper.QueryAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})@Dapper | ProductRepository.cs:42",
        "Data|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IDbConnectionFactory.Create | ProductRepository.cs:41",
        "Data|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean) | Member | Invocation | External | ext:M:System.Linq.Enumerable.ToList``1(System.Collections.Generic.IEnumerable{``0})@System.Linq | ProductRepository.cs:46",
        "Data|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.RepositoryBase.Connections | ProductRepository.cs:41",
        "Data|M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory) | Member | PropertySet | SolutionMember | Data|P:SampleShop.Data.RepositoryBase.Connections | RepositoryBase.cs:5",
        "Data|M:SampleShop.Data.SqlConnectionFactory.Create | Member | ObjectCreation | External | ext:M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String)@Microsoft.Data.SqlClient | SqlConnectionFactory.cs:12",
        "Services|M:SampleShop.Services.OrderService.GetOrderAsync(System.Int32) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | OrderService.cs:19",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | OrderService.cs:30",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | OrderService.cs:23",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32) | OrderService.cs:29",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Member | ObjectCreation | SolutionMember | Services|M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32) | OrderService.cs:24",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Member | ObjectCreation | External | ext:M:System.InvalidOperationException.#ctor(System.String)@System.Runtime | OrderService.cs:27",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Entities.Product.StockQuantity | OrderService.cs:26",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Entities.Product.UnitPrice | OrderService.cs:29",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(SampleShop.Data.Entities.Product,System.Int32) | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | PricingService.cs:24",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(SampleShop.Data.Entities.Product,System.Int32) | Member | PropertyGet | SolutionMember | Data|P:SampleShop.Data.Entities.Product.UnitPrice | PricingService.cs:24",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | ObjectCreation | External | ext:M:System.ArgumentOutOfRangeException.#ctor(System.String,System.String)@System.Runtime | PricingService.cs:15",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | Invocation | External | ext:M:System.Linq.Enumerable.DefaultIfEmpty``1(System.Collections.Generic.IEnumerable{``0},``0)@System.Linq | PricingService.cs:18",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | Invocation | External | ext:M:System.Linq.Enumerable.Max(System.Collections.Generic.IEnumerable{System.Decimal})@System.Linq | PricingService.cs:18",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | Invocation | External | ext:M:System.Linq.Enumerable.Select``2(System.Collections.Generic.IEnumerable{``0},System.Func{``0,``1})@System.Linq | PricingService.cs:18",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | Invocation | External | ext:M:System.Linq.Enumerable.Where``1(System.Collections.Generic.IEnumerable{``0},System.Func{``0,System.Boolean})@System.Linq | PricingService.cs:18",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | PropertyGet | SolutionMember | Services|P:SampleShop.Services.PricingService.PriceBreak.Discount | PricingService.cs:18",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | PropertyGet | SolutionMember | Services|P:SampleShop.Services.PricingService.PriceBreak.MinQuantity | PricingService.cs:18",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)::ApplyDiscount(decimal,decimal) | PricingService.cs:19",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)::ApplyDiscount(decimal,decimal) | Member | Invocation | External | ext:M:System.Math.Round(System.Decimal,System.Int32)@System.Runtime | PricingService.cs:21",
        "Services|M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32) | Member | ConstructorInitializer | External | ext:M:System.Exception.#ctor(System.String)@System.Runtime | ProductNotFoundException.cs:6",
        "Services|M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32) | Member | PropertySet | SolutionMember | Services|P:SampleShop.Services.ProductNotFoundException.ProductId | ProductNotFoundException.cs:7",
        "Services|M:SampleShop.Services.ProductService.GetProductAsync(System.Int32) | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | ProductService.cs:14",
        "Services|M:SampleShop.Services.ProductService.GetProductsAsync | Member | Invocation | SolutionMember | Data|M:SampleShop.Data.IProductRepository.GetAllAsync | ProductService.cs:12",
        "Services|SampleShop.Services.PricingService | TypeInitializer | ObjectCreation | SolutionMember | Services|M:SampleShop.Services.PricingService.PriceBreak.#ctor(System.Int32,System.Decimal) | PricingService.cs:10",
        "Shared|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money) | Member | ObjectCreation | External | ext:M:System.InvalidOperationException.#ctor(System.String)@System.Runtime | Money.cs:10",
        "Shared|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money) | Member | PropertyGet | SolutionMember | Shared|P:SampleShop.Shared.Money.Amount | Money.cs:11",
        "Shared|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money) | Member | PropertySet | SolutionMember | Shared|P:SampleShop.Shared.Money.Amount | Money.cs:11",
        "Shared|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money) | Member | PropertyGet | SolutionMember | Shared|P:SampleShop.Shared.Money.Currency | Money.cs:9,Money.cs:10",
        "Shared|M:SampleShop.Shared.Money.ToString | Member | PropertyGet | SolutionMember | Shared|P:SampleShop.Shared.Money.Amount | Money.cs:14",
        "Shared|M:SampleShop.Shared.Money.ToString | Member | PropertyGet | SolutionMember | Shared|P:SampleShop.Shared.Money.Currency | Money.cs:14",
        "Shared|M:SampleShop.Shared.Money.Zero(System.String) | Member | ObjectCreation | SolutionMember | Shared|M:SampleShop.Shared.Money.#ctor(System.Decimal,System.String) | Money.cs:5",
        "Shared|M:SampleShop.Shared.TextNormalizer.Collapse(System.String) | Member | Invocation | SolutionMember | Shared|M:SampleShop.Shared.TextNormalizer.Normalize(System.String) | TextNormalizer.cs:10",
        "Shared|M:SampleShop.Shared.TextNormalizer.Collapse(System.String) | Member | Invocation | External | ext:M:System.String.Replace(System.String,System.String,System.StringComparison)@System.Runtime | TextNormalizer.cs:10",
        "Shared|M:SampleShop.Shared.TextNormalizer.Normalize(System.String) | Member | Invocation | SolutionMember | Shared|M:SampleShop.Shared.TextNormalizer.Collapse(System.String) | TextNormalizer.cs:7",
        "Shared|M:SampleShop.Shared.TextNormalizer.Normalize(System.String) | Member | Invocation | External | ext:M:System.String.Contains(System.String,System.StringComparison)@System.Runtime | TextNormalizer.cs:7",
        "Shared|M:SampleShop.Shared.TextNormalizer.Normalize(System.String) | Member | Invocation | External | ext:M:System.String.Trim@System.Runtime | TextNormalizer.cs:7",
        "Tests|M:SampleShop.Tests.PricingServiceTests.At_bulk_threshold_applies_discount | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | PricingServiceTests.cs:16",
        "Tests|M:SampleShop.Tests.PricingServiceTests.At_bulk_threshold_applies_discount | Member | Invocation | External | ext:M:Xunit.Assert.Equal``1(``0,``0)@xunit.assert | PricingServiceTests.cs:16",
        "Tests|M:SampleShop.Tests.PricingServiceTests.Below_bulk_threshold_charges_full_price | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | PricingServiceTests.cs:12",
        "Tests|M:SampleShop.Tests.PricingServiceTests.Below_bulk_threshold_charges_full_price | Member | Invocation | External | ext:M:Xunit.Assert.Equal``1(``0,``0)@xunit.assert | PricingServiceTests.cs:12",
        "Tests|M:SampleShop.Tests.PricingServiceTests.Non_positive_quantity_throws | Member | Invocation | SolutionMember | Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | PricingServiceTests.cs:20",
        "Tests|M:SampleShop.Tests.PricingServiceTests.Non_positive_quantity_throws | Member | Invocation | External | ext:M:Xunit.Assert.Throws``1(System.Func{System.Object})@xunit.assert | PricingServiceTests.cs:20",
        "Tests|SampleShop.Tests.PricingServiceTests | TypeInitializer | ObjectCreation | SynthesizedMember | Services|M:SampleShop.Services.PricingService.#ctor | PricingServiceTests.cs:8",
    ], _r.Calls.Select(c =>
    {
        var target = c.TargetKind == CallTargetKind.External ? $"ext:{c.TargetDocumentationId}@{c.TargetAssembly}" : A(c.TargetMemberId!);
        var sites = string.Join(",", c.Locations.Select(l => $"{Path.GetFileName(l.Path)}:{l.StartLine}"));
        return $"{A(c.CallerId)} | {c.CallerKind} | {c.Kind} | {c.TargetKind} | {target} | {sites}";
    }));

    [Fact]
    public void Interface_implementation_and_override_links() => Assert.Equal(
    [
        "ext:M:Microsoft.EntityFrameworkCore.DbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)@Microsoft.EntityFrameworkCore <- Data|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) | Override",
        "Data|M:SampleShop.Data.IDbConnectionFactory.Create <- Data|M:SampleShop.Data.SqlConnectionFactory.Create | InterfaceImplementation",
        "Data|M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) <- Data|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | InterfaceImplementation",
        "Data|M:SampleShop.Data.IProductRepository.GetAllAsync <- Data|M:SampleShop.Data.ProductRepository.GetAllAsync | InterfaceImplementation",
        "Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) <- Data|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32) | InterfaceImplementation",
        "Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) <- Data|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32) | InterfaceImplementation",
        "Services|M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32) <- Services|M:SampleShop.Services.OrderService.GetOrderAsync(System.Int32) | InterfaceImplementation",
        "Services|M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) <- Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | InterfaceImplementation",
        "Services|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32) <- Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | InterfaceImplementation",
        "Services|M:SampleShop.Services.IProductService.GetProductAsync(System.Int32) <- Services|M:SampleShop.Services.ProductService.GetProductAsync(System.Int32) | InterfaceImplementation",
        "Services|M:SampleShop.Services.IProductService.GetProductsAsync <- Services|M:SampleShop.Services.ProductService.GetProductsAsync | InterfaceImplementation",
        "ext:M:System.ValueType.ToString@System.Runtime <- Shared|M:SampleShop.Shared.Money.ToString | Override",
    ], _r.MemberImplementations.Select(i =>
        $"{(i.BaseMemberId is { } b ? A(b) : $"ext:{i.BaseDocumentationId}@{i.BaseAssembly}")} <- {A(i.ImplementationMemberId)} | {i.Kind}"));

    [Fact]
    public void Uses_solution_types() => Assert.Equal(
    [
        "Api|Program -> Api|SampleShop.Api.Endpoints.HealthEndpoints | StaticMemberAccess",
        "Api|Program -> Data|SampleShop.Data.IDbConnectionFactory | TypeArgument",
        "Api|Program -> Data|SampleShop.Data.IOrderRepository | TypeArgument",
        "Api|Program -> Data|SampleShop.Data.IProductRepository | TypeArgument",
        "Api|Program -> Data|SampleShop.Data.OrderRepository | TypeArgument",
        "Api|Program -> Data|SampleShop.Data.ProductRepository | TypeArgument",
        "Api|Program -> Data|SampleShop.Data.SqlConnectionFactory | ObjectCreation",
        "Api|Program -> Services|SampleShop.Services.IOrderService | TypeArgument",
        "Api|Program -> Services|SampleShop.Services.IPricingService | TypeArgument",
        "Api|Program -> Services|SampleShop.Services.IProductService | TypeArgument",
        "Api|Program -> Services|SampleShop.Services.OrderService | TypeArgument",
        "Api|Program -> Services|SampleShop.Services.PricingService | TypeArgument",
        "Api|Program -> Services|SampleShop.Services.ProductService | TypeArgument",
        "Api|SampleShop.Api.Controllers.OrdersController -> Api|SampleShop.Api.Controllers.PlaceOrderRequest | Parameter",
        "Api|SampleShop.Api.Controllers.OrdersController -> Data|SampleShop.Data.Entities.Order | ReturnType,Local",
        "Api|SampleShop.Api.Controllers.OrdersController -> Services|SampleShop.Services.IOrderService | Field,ConstructorInjection",
        "Api|SampleShop.Api.Controllers.ProductsController -> Data|SampleShop.Data.Entities.Product | ReturnType,Local",
        "Api|SampleShop.Api.Controllers.ProductsController -> Services|SampleShop.Services.IProductService | Field,ConstructorInjection",
        "Data|SampleShop.Data.Ef.CatalogRepository -> Data|SampleShop.Data.Ef.Category | ReturnType,ObjectCreation,TypeArgument",
        "Data|SampleShop.Data.Ef.CatalogRepository -> Data|SampleShop.Data.Ef.Customer | ReturnType,TypeArgument",
        "Data|SampleShop.Data.Ef.CatalogRepository -> Data|SampleShop.Data.Ef.OrderAuditEntry | ReturnType,TypeArgument",
        "Data|SampleShop.Data.Ef.CatalogRepository -> Data|SampleShop.Data.Ef.SampleShopDbContext | Field,ConstructorInjection",
        "Data|SampleShop.Data.Ef.SampleShopDbContext -> Data|SampleShop.Data.Ef.Category | Property",
        "Data|SampleShop.Data.Ef.SampleShopDbContext -> Data|SampleShop.Data.Ef.Customer | Property",
        "Data|SampleShop.Data.Ef.SampleShopDbContext -> Data|SampleShop.Data.Ef.OrderAuditEntry | Property,TypeArgument",
        "Data|SampleShop.Data.Entities.Order -> Data|SampleShop.Data.Entities.OrderStatus | Property,StaticMemberAccess",
        "Data|SampleShop.Data.IOrderRepository -> Data|SampleShop.Data.Entities.Order | TypeArgument",
        "Data|SampleShop.Data.IProductRepository -> Data|SampleShop.Data.Entities.Product | ReturnType,TypeArgument",
        "Data|SampleShop.Data.OrderRepository -> Data|SampleShop.Data.Entities.Order | ReturnType,TypeArgument",
        "Data|SampleShop.Data.OrderRepository -> Data|SampleShop.Data.IDbConnectionFactory | ConstructorInjection",
        "Data|SampleShop.Data.ProductRepository -> Data|SampleShop.Data.Entities.Product | ReturnType,Local,TypeArgument",
        "Data|SampleShop.Data.ProductRepository -> Data|SampleShop.Data.IDbConnectionFactory | ConstructorInjection",
        "Data|SampleShop.Data.RepositoryBase -> Data|SampleShop.Data.IDbConnectionFactory | Property,ConstructorParameter",
        "Services|SampleShop.Services.IOrderService -> Data|SampleShop.Data.Entities.Order | ReturnType",
        "Services|SampleShop.Services.IProductService -> Data|SampleShop.Data.Entities.Product | ReturnType",
        "Services|SampleShop.Services.OrderService -> Data|SampleShop.Data.Entities.Order | ReturnType",
        "Services|SampleShop.Services.OrderService -> Data|SampleShop.Data.Entities.Product | Local",
        "Services|SampleShop.Services.OrderService -> Data|SampleShop.Data.IOrderRepository | Field,ConstructorInjection",
        "Services|SampleShop.Services.OrderService -> Data|SampleShop.Data.IProductRepository | Field,ConstructorInjection",
        "Services|SampleShop.Services.OrderService -> Services|SampleShop.Services.IPricingService | Field,ConstructorInjection",
        "Services|SampleShop.Services.OrderService -> Services|SampleShop.Services.ProductNotFoundException | ObjectCreation",
        "Services|SampleShop.Services.PricingService -> Data|SampleShop.Data.Entities.Product | Parameter",
        "Services|SampleShop.Services.PricingService -> Services|SampleShop.Services.PricingService+PriceBreak | Field,ObjectCreation,TypeArgument",
        "Services|SampleShop.Services.ProductService -> Data|SampleShop.Data.Entities.Product | ReturnType",
        "Services|SampleShop.Services.ProductService -> Data|SampleShop.Data.IProductRepository | Field,ConstructorInjection",
        "Tests|SampleShop.Tests.PricingServiceTests -> Services|SampleShop.Services.PricingService | Field,ObjectCreation",
    ], _r.TypeUsages.Select(Usage));

    [Fact]
    public void Uses_external_types() => Assert.Equal(
    [
        "Api|Program -> ext:Microsoft.AspNetCore.Builder.WebApplication@Microsoft.AspNetCore | Local,StaticMemberAccess",
        "Api|Program -> ext:Microsoft.AspNetCore.Builder.WebApplicationBuilder@Microsoft.AspNetCore | Local",
        "Api|Program -> ext:Microsoft.AspNetCore.Routing.RouteGroupBuilder@Microsoft.AspNetCore.Routing | Local",
        "Api|Program -> ext:System.InvalidOperationException@System.Runtime | ObjectCreation",
        "Api|SampleShop.Api.Controllers.OrdersController -> ext:Microsoft.AspNetCore.Mvc.ActionResult`1@Microsoft.AspNetCore.Mvc.Core | ReturnType",
        "Api|SampleShop.Api.Controllers.OrdersController -> ext:Microsoft.AspNetCore.Mvc.ApiControllerAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.OrdersController -> ext:Microsoft.AspNetCore.Mvc.FromBodyAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.OrdersController -> ext:Microsoft.AspNetCore.Mvc.HttpGetAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.OrdersController -> ext:Microsoft.AspNetCore.Mvc.HttpPostAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.OrdersController -> ext:Microsoft.AspNetCore.Mvc.RouteAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.OrdersController -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Api|SampleShop.Api.Controllers.ProductsController -> ext:Microsoft.AspNetCore.Mvc.ActionResult`1@Microsoft.AspNetCore.Mvc.Core | ReturnType",
        "Api|SampleShop.Api.Controllers.ProductsController -> ext:Microsoft.AspNetCore.Mvc.ApiControllerAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.ProductsController -> ext:Microsoft.AspNetCore.Mvc.HttpGetAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.ProductsController -> ext:Microsoft.AspNetCore.Mvc.RouteAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.ProductsController -> ext:System.Collections.Generic.IReadOnlyList`1@System.Runtime | ReturnType",
        "Api|SampleShop.Api.Controllers.ProductsController -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Api|SampleShop.Api.Controllers.StatusController -> ext:Microsoft.AspNetCore.Mvc.HttpGetAttribute@Microsoft.AspNetCore.Mvc.Core | Attribute",
        "Api|SampleShop.Api.Controllers.StatusController -> ext:Microsoft.AspNetCore.Mvc.IActionResult@Microsoft.AspNetCore.Mvc.Abstractions | ReturnType",
        "Api|SampleShop.Api.Endpoints.HealthEndpoints -> ext:Microsoft.AspNetCore.Http.IResult@Microsoft.AspNetCore.Http.Abstractions | ReturnType",
        "Api|SampleShop.Api.Endpoints.HealthEndpoints -> ext:Microsoft.AspNetCore.Http.Results@Microsoft.AspNetCore.Http.Results | StaticMemberAccess",
        "Data|SampleShop.Data.Ado.OrderAdminCommands -> ext:Microsoft.Data.SqlClient.SqlCommand@Microsoft.Data.SqlClient | Local,ObjectCreation",
        "Data|SampleShop.Data.Ado.OrderAdminCommands -> ext:Microsoft.Data.SqlClient.SqlConnection@Microsoft.Data.SqlClient | Local,ObjectCreation",
        "Data|SampleShop.Data.Ado.OrderAdminCommands -> ext:System.Data.CommandType@System.Data.Common | StaticMemberAccess",
        "Data|SampleShop.Data.Ado.OrderAdminCommands -> ext:System.Threading.Tasks.Task@System.Runtime | ReturnType",
        "Data|SampleShop.Data.Ado.OrderAdminCommands -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.Ef.CatalogRepository -> ext:System.Collections.Generic.List`1@System.Collections | ReturnType",
        "Data|SampleShop.Data.Ef.CatalogRepository -> ext:System.Threading.Tasks.Task@System.Runtime | ReturnType",
        "Data|SampleShop.Data.Ef.CatalogRepository -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.Ef.Customer -> ext:System.ComponentModel.DataAnnotations.Schema.TableAttribute@System.ComponentModel.Annotations | Attribute",
        "Data|SampleShop.Data.Ef.Customer -> ext:System.DateTime@System.Runtime | Property",
        "Data|SampleShop.Data.Ef.OrderAuditEntry -> ext:System.DateTime@System.Runtime | Property",
        "Data|SampleShop.Data.Ef.SampleShopDbContext -> ext:Microsoft.EntityFrameworkCore.DbContextOptions`1@Microsoft.EntityFrameworkCore | ConstructorInjection",
        "Data|SampleShop.Data.Ef.SampleShopDbContext -> ext:Microsoft.EntityFrameworkCore.DbSet`1@Microsoft.EntityFrameworkCore | Property",
        "Data|SampleShop.Data.Ef.SampleShopDbContext -> ext:Microsoft.EntityFrameworkCore.ModelBuilder@Microsoft.EntityFrameworkCore | Parameter",
        "Data|SampleShop.Data.Entities.Order -> ext:System.DateTime@System.Runtime | Property",
        "Data|SampleShop.Data.IDbConnectionFactory -> ext:System.Data.IDbConnection@System.Data.Common | ReturnType",
        "Data|SampleShop.Data.IOrderRepository -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.IProductRepository -> ext:System.Collections.Generic.IReadOnlyList`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.IProductRepository -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.IRepository`2 -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.OrderRepository -> ext:System.Data.CommandType@System.Data.Common | StaticMemberAccess",
        "Data|SampleShop.Data.OrderRepository -> ext:System.Data.IDbConnection@System.Data.Common | Local",
        "Data|SampleShop.Data.OrderRepository -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.ProductRepository -> ext:System.Collections.Generic.IEnumerable`1@System.Runtime | Local",
        "Data|SampleShop.Data.ProductRepository -> ext:System.Collections.Generic.IReadOnlyList`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.ProductRepository -> ext:System.Data.CommandType@System.Data.Common | StaticMemberAccess",
        "Data|SampleShop.Data.ProductRepository -> ext:System.Data.IDbConnection@System.Data.Common | Local",
        "Data|SampleShop.Data.ProductRepository -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Data|SampleShop.Data.SqlConnectionFactory -> ext:Microsoft.Data.SqlClient.SqlConnection@Microsoft.Data.SqlClient | ObjectCreation",
        "Data|SampleShop.Data.SqlConnectionFactory -> ext:System.Data.IDbConnection@System.Data.Common | ReturnType",
        "Services|SampleShop.Services.IOrderService -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Services|SampleShop.Services.IProductService -> ext:System.Collections.Generic.IReadOnlyList`1@System.Runtime | ReturnType",
        "Services|SampleShop.Services.IProductService -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Services|SampleShop.Services.OrderService -> ext:System.InvalidOperationException@System.Runtime | ObjectCreation",
        "Services|SampleShop.Services.OrderService -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Services|SampleShop.Services.PricingService -> ext:System.ArgumentOutOfRangeException@System.Runtime | ObjectCreation",
        "Services|SampleShop.Services.PricingService -> ext:System.Math@System.Runtime | StaticMemberAccess",
        "Services|SampleShop.Services.ProductService -> ext:System.Collections.Generic.IReadOnlyList`1@System.Runtime | ReturnType",
        "Services|SampleShop.Services.ProductService -> ext:System.Threading.Tasks.Task`1@System.Runtime | ReturnType",
        "Shared|SampleShop.Shared.Money -> ext:System.InvalidOperationException@System.Runtime | ObjectCreation",
        "Shared|SampleShop.Shared.PagedResult`1 -> ext:System.Collections.Generic.IReadOnlyList`1@System.Runtime | Property,ConstructorParameter",
        "Shared|SampleShop.Shared.TextNormalizer -> ext:System.StringComparison@System.Runtime | StaticMemberAccess",
        "Tests|SampleShop.Tests.PricingServiceTests -> ext:System.ArgumentOutOfRangeException@System.Runtime | TypeArgument",
        "Tests|SampleShop.Tests.PricingServiceTests -> ext:Xunit.Assert@xunit.assert | StaticMemberAccess",
        "Tests|SampleShop.Tests.PricingServiceTests -> ext:Xunit.FactAttribute@xunit.core | Attribute",
    ], _r.ExternalTypeUsages.Select(Usage));

    [Fact]
    public void Constructor_injections() => Assert.Equal(
    [
        "Api|M:SampleShop.Api.Controllers.OrdersController.#ctor(SampleShop.Services.IOrderService) | orders | Services|SampleShop.Services.IOrderService",
        "Api|M:SampleShop.Api.Controllers.ProductsController.#ctor(SampleShop.Services.IProductService) | products | Services|SampleShop.Services.IProductService",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.#ctor(SampleShop.Data.Ef.SampleShopDbContext) | db | Data|SampleShop.Data.Ef.SampleShopDbContext",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions{SampleShop.Data.Ef.SampleShopDbContext}) | options | ext:Microsoft.EntityFrameworkCore.DbContextOptions`1@Microsoft.EntityFrameworkCore",
        "Data|M:SampleShop.Data.OrderRepository.#ctor(SampleShop.Data.IDbConnectionFactory) | connections | Data|SampleShop.Data.IDbConnectionFactory",
        "Data|M:SampleShop.Data.ProductRepository.#ctor(SampleShop.Data.IDbConnectionFactory) | connections | Data|SampleShop.Data.IDbConnectionFactory",
        "Services|M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService) | orders | Data|SampleShop.Data.IOrderRepository",
        "Services|M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService) | pricing | Services|SampleShop.Services.IPricingService",
        "Services|M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService) | products | Data|SampleShop.Data.IProductRepository",
        "Services|M:SampleShop.Services.ProductService.#ctor(SampleShop.Data.IProductRepository) | products | Data|SampleShop.Data.IProductRepository",
    ], _r.ConstructorInjections.Select(i => $"{A(i.ConstructorId)} | {i.ParameterName} | {Ref(i.ParameterType)}"));

    [Fact]
    public void Di_bindings() => Assert.Equal(
    [
        "Singleton | Data|SampleShop.Data.IDbConnectionFactory -> Data|SampleShop.Data.SqlConnectionFactory | Instance | AddSingleton``1(Microsoft.Extensions.DependencyInjection.IServiceCollection,``0) | in Api|M:Program.{Main}$(System.String[]) | src/SampleShop.Api/Program.cs:10",
        "Scoped | Data|SampleShop.Data.IProductRepository -> Data|SampleShop.Data.ProductRepository | Type | AddScoped``2(Microsoft.Extensions.DependencyInjection.IServiceCollection) | in Api|M:Program.{Main}$(System.String[]) | src/SampleShop.Api/Program.cs:11",
        "Scoped | Data|SampleShop.Data.IOrderRepository -> Data|SampleShop.Data.OrderRepository | Type | AddScoped``2(Microsoft.Extensions.DependencyInjection.IServiceCollection) | in Api|M:Program.{Main}$(System.String[]) | src/SampleShop.Api/Program.cs:12",
        "Singleton | Services|SampleShop.Services.IPricingService -> Services|SampleShop.Services.PricingService | Type | AddSingleton``2(Microsoft.Extensions.DependencyInjection.IServiceCollection) | in Api|M:Program.{Main}$(System.String[]) | src/SampleShop.Api/Program.cs:13",
        "Scoped | Services|SampleShop.Services.IProductService -> Services|SampleShop.Services.ProductService | Type | AddScoped``2(Microsoft.Extensions.DependencyInjection.IServiceCollection) | in Api|M:Program.{Main}$(System.String[]) | src/SampleShop.Api/Program.cs:14",
        "Scoped | Services|SampleShop.Services.IOrderService -> Services|SampleShop.Services.OrderService | Type | AddScoped``2(Microsoft.Extensions.DependencyInjection.IServiceCollection) | in Api|M:Program.{Main}$(System.String[]) | src/SampleShop.Api/Program.cs:15",
    ], _r.DiBindings.Select(b =>
        $"{b.Lifetime} | {Ref(b.Service)} -> {(b.Implementation is null ? "-" : Ref(b.Implementation))} | {b.ImplementationKind} | " +
        $"{b.RegistrationMethod.Split("ServiceCollectionServiceExtensions.")[1]} | in {A(b.RegisteredInId)} | {b.Location.Path}:{b.Location.StartLine}"));

    [Fact]
    public void Calls_through_interfaces_target_the_interface_member()
    {
        // OrderService holds IOrderRepository; GetByIdAsync is inherited from IRepository<Order, int>.
        var call = Assert.Single(_r.Calls, c => c.CallerId.EndsWith("OrderService.GetOrderAsync(System.Int32)"));
        Assert.Equal("src/SampleShop.Data/SampleShop.Data.csproj|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1)", call.TargetMemberId);

        // ...and the implementations are reachable through the separate links, not guessed on the call.
        Assert.Equal(
            ["src/SampleShop.Data/SampleShop.Data.csproj|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32)",
             "src/SampleShop.Data/SampleShop.Data.csproj|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)"],
            _r.MemberImplementations.Where(i => i.BaseMemberId == call.TargetMemberId).Select(i => i.ImplementationMemberId));
    }

    [Fact]
    public void Constructor_injection_is_marked_on_uses()
        => Assert.Equal(
            ["Api|SampleShop.Api.Controllers.OrdersController -> Services|SampleShop.Services.IOrderService",
             "Api|SampleShop.Api.Controllers.ProductsController -> Services|SampleShop.Services.IProductService",
             "Data|SampleShop.Data.Ef.CatalogRepository -> Data|SampleShop.Data.Ef.SampleShopDbContext",
             "Data|SampleShop.Data.OrderRepository -> Data|SampleShop.Data.IDbConnectionFactory",
             "Data|SampleShop.Data.ProductRepository -> Data|SampleShop.Data.IDbConnectionFactory",
             "Services|SampleShop.Services.OrderService -> Data|SampleShop.Data.IOrderRepository",
             "Services|SampleShop.Services.OrderService -> Data|SampleShop.Data.IProductRepository",
             "Services|SampleShop.Services.OrderService -> Services|SampleShop.Services.IPricingService",
             "Services|SampleShop.Services.ProductService -> Data|SampleShop.Data.IProductRepository"],
            _r.TypeUsages.Where(u => u.IsConstructorInjection).Select(u => $"{A(u.FromTypeId)} -> {A(u.Target.TypeId!)}"));

    [Fact]
    public void No_diagnostics() => Assert.Empty(_r.Diagnostics);

    [Fact]
    public void Two_runs_produce_identical_relationships()
        => Assert.Equal(
            System.Text.Json.JsonSerializer.Serialize(fixture.SampleShopRelationships),
            System.Text.Json.JsonSerializer.Serialize(fixture.SampleShopRelationshipsSecondRun));

    private static string Usage(TypeUsage u) => $"{A(u.FromTypeId)} -> {Ref(u.Target)} | {string.Join(",", u.Kinds)}";

    private static string Ref(TypeRef t) => t.TypeId is { } id ? A(id) : $"ext:{t.MetadataName}@{t.AssemblyName}";

    private static string A(string value)
    {
        foreach (var (full, abbreviation) in Abbreviations)
            value = value.Replace(full, abbreviation);
        return value;
    }
}
