using AppGraph.Core.Code;
using AppGraph.Tests.Discovery;
using Microsoft.CodeAnalysis;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>Stage 2a: SampleShop type inventory must match fixtures/SampleShop/EXPECTED.md exactly.</summary>
[Collection(DiscoveryCollection.Name)]
public class SampleShopTypeTests(DiscoveryFixture fixture)
{
    private readonly CodeInventory _types = fixture.SampleShopTypes;

    private const string Api = "src/SampleShop.Api/SampleShop.Api.csproj";
    private const string Data = "src/SampleShop.Data/SampleShop.Data.csproj";
    private const string Services = "src/SampleShop.Services/SampleShop.Services.csproj";
    private const string Shared = "src/SampleShop.Shared/SampleShop.Shared.csproj";
    private const string Tests = "tests/SampleShop.Tests/SampleShop.Tests.csproj";

    /// <summary>
    /// One line per type: metadata name | kind | accessibility | flags | type parameters | TFMs | locations.
    /// Flags: P=partial A=abstract S=sealed T=static I=implicitly declared; "-" = none.
    /// </summary>
    private static readonly string[] ExpectedTypes =
    [
        $"{Api}|Program | Class | Internal | I | - | net9.0 | src/SampleShop.Api/Program.cs:1-36",
        $"{Api}|SampleShop.Api.Controllers.OrdersController | Class | Public | S | - | net9.0 | src/SampleShop.Api/Controllers/OrdersController.cs:7-28",
        $"{Api}|SampleShop.Api.Controllers.PlaceOrderRequest | Record | Public | S | - | net9.0 | src/SampleShop.Api/Controllers/OrdersController.cs:30-30",
        $"{Api}|SampleShop.Api.Controllers.ProductsController | Class | Public | S | - | net9.0 | src/SampleShop.Api/Controllers/ProductsController.cs:7-25",
        $"{Api}|SampleShop.Api.Controllers.StatusController | Class | Public | S | - | net9.0 | src/SampleShop.Api/Controllers/StatusController.cs:6-12",
        $"{Api}|SampleShop.Api.Endpoints.HealthEndpoints | Class | Public | T | - | net9.0 | src/SampleShop.Api/Endpoints/HealthEndpoints.cs:3-6",
        $"{Data}|SampleShop.Data.Ado.OrderAdminCommands | Class | Public | S | - | net9.0 | src/SampleShop.Data/Ado/OrderAdminCommands.cs:6-41",
        $"{Data}|SampleShop.Data.Ef.CatalogRepository | Class | Public | S | - | net9.0 | src/SampleShop.Data/Ef/CatalogRepository.cs:5-36",
        $"{Data}|SampleShop.Data.Ef.Category | Class | Public | S | - | net9.0 | src/SampleShop.Data/Ef/Category.cs:4-8",
        $"{Data}|SampleShop.Data.Ef.Customer | Class | Public | S | - | net9.0 | src/SampleShop.Data/Ef/Customer.cs:6-14",
        $"{Data}|SampleShop.Data.Ef.OrderAuditEntry | Class | Public | S | - | net9.0 | src/SampleShop.Data/Ef/OrderAuditEntry.cs:4-10",
        $"{Data}|SampleShop.Data.Ef.SampleShopDbContext | Class | Public | S | - | net9.0 | src/SampleShop.Data/Ef/SampleShopDbContext.cs:5-25",
        $"{Data}|SampleShop.Data.Entities.Order | Class | Public | PS | - | net9.0 | src/SampleShop.Data/Entities/Order.Rules.cs:3-6, src/SampleShop.Data/Entities/Order.cs:3-10",
        $"{Data}|SampleShop.Data.Entities.OrderStatus | Enum | Public | - | - | net9.0 | src/SampleShop.Data/Entities/OrderStatus.cs:3-9",
        $"{Data}|SampleShop.Data.Entities.Product | Class | Public | S | - | net9.0 | src/SampleShop.Data/Entities/Product.cs:3-9",
        $"{Data}|SampleShop.Data.IDbConnectionFactory | Interface | Public | - | - | net9.0 | src/SampleShop.Data/IDbConnectionFactory.cs:5-8",
        $"{Data}|SampleShop.Data.IOrderRepository | Interface | Public | - | - | net9.0 | src/SampleShop.Data/IOrderRepository.cs:5-8",
        $"{Data}|SampleShop.Data.IProductRepository | Interface | Public | - | - | net9.0 | src/SampleShop.Data/IProductRepository.cs:5-8",
        $"{Data}|SampleShop.Data.IRepository`2 | Interface | Public | - | TEntity,TKey | net9.0 | src/SampleShop.Data/IRepository.cs:3-7",
        $"{Data}|SampleShop.Data.OrderRepository | Class | Public | S | - | net9.0 | src/SampleShop.Data/OrderRepository.cs:7-29",
        $"{Data}|SampleShop.Data.ProductRepository | Class | Public | S | - | net9.0 | src/SampleShop.Data/ProductRepository.cs:7-48",
        $"{Data}|SampleShop.Data.RepositoryBase | Class | Public | A | - | net9.0 | src/SampleShop.Data/RepositoryBase.cs:3-8",
        $"{Data}|SampleShop.Data.SqlConnectionFactory | Class | Public | S | - | net9.0 | src/SampleShop.Data/SqlConnectionFactory.cs:6-13",
        $"{Services}|SampleShop.Services.IOrderService | Interface | Public | - | - | net9.0 | src/SampleShop.Services/IOrderService.cs:5-9",
        $"{Services}|SampleShop.Services.IPricingService | Interface | Public | - | - | net9.0 | src/SampleShop.Services/IPricingService.cs:3-6",
        $"{Services}|SampleShop.Services.IProductService | Interface | Public | - | - | net9.0 | src/SampleShop.Services/IProductService.cs:5-9",
        $"{Services}|SampleShop.Services.OrderService | Class | Public | S | - | net9.0 | src/SampleShop.Services/OrderService.cs:6-32",
        $"{Services}|SampleShop.Services.PricingService | Class | Public | S | - | net9.0 | src/SampleShop.Services/PricingService.cs:5-27",
        $"{Services}|SampleShop.Services.PricingService+PriceBreak | RecordStruct | Private | - | - | net9.0 | src/SampleShop.Services/PricingService.cs:26-26",
        $"{Services}|SampleShop.Services.ProductNotFoundException | Class | Public | S | - | net9.0 | src/SampleShop.Services/ProductNotFoundException.cs:3-10",
        $"{Services}|SampleShop.Services.ProductService | Class | Public | S | - | net9.0 | src/SampleShop.Services/ProductService.cs:6-15",
        $"{Shared}|SampleShop.Shared.Money | RecordStruct | Public | - | - | net8.0;net9.0 | src/SampleShop.Shared/Money.cs:3-15",
        $"{Shared}|SampleShop.Shared.PagedResult`1 | Record | Public | S | T | net8.0;net9.0 | src/SampleShop.Shared/PagedResult.cs:3-3",
        $"{Shared}|SampleShop.Shared.TextNormalizer | Class | Public | T | - | net8.0;net9.0 | src/SampleShop.Shared/TextNormalizer.cs:4-11",
        $"{Tests}|SampleShop.Tests.PricingServiceTests | Class | Public | - | - | net9.0 | tests/SampleShop.Tests/PricingServiceTests.cs:6-21",
    ];

    [Fact]
    public void Types_match_exactly()
        => Assert.Equal(ExpectedTypes, _types.Types.Select(Describe));

    [Fact]
    public void Namespaces_and_containment()
    {
        Assert.Equal(
            [
                $"{Api}|<global> 1",
                $"{Api}|SampleShop.Api.Controllers 4",
                $"{Api}|SampleShop.Api.Endpoints 1",
                $"{Data}|SampleShop.Data 8",
                $"{Data}|SampleShop.Data.Ado 1",
                $"{Data}|SampleShop.Data.Ef 5",
                $"{Data}|SampleShop.Data.Entities 3",
                $"{Services}|SampleShop.Services 7",
                $"{Shared}|SampleShop.Shared 3",
                $"{Tests}|SampleShop.Tests 1",
            ],
            _types.Namespaces.Select(n => $"{n.Id} {n.TypeCount}"));

        var priceBreak = Assert.Single(_types.Types, t => t.Name == "PriceBreak");
        Assert.Equal($"{Services}|SampleShop.Services.PricingService", priceBreak.ContainingTypeId);
        Assert.Equal("PricingService.PriceBreak", priceBreak.DisplayName);
        Assert.Equal($"{Services}|SampleShop.Services", priceBreak.NamespaceId);

        var program = Assert.Single(_types.Types, t => t.Name == "Program");
        Assert.Equal("", program.Namespace);
        Assert.Equal($"{Api}|<global>", program.NamespaceId);

        Assert.Equal("IRepository<TEntity, TKey>", Assert.Single(_types.Types, t => t.Name == "IRepository").DisplayName);
    }

    [Fact]
    public void In_solution_inheritance_edges()
        => Assert.Equal(
            [
                $"{Data}|SampleShop.Data.IOrderRepository Interface {Data}|SampleShop.Data.IRepository`2 <SampleShop.Data.IRepository<SampleShop.Data.Entities.Order, int>> net9.0",
                $"{Data}|SampleShop.Data.IProductRepository Interface {Data}|SampleShop.Data.IRepository`2 <SampleShop.Data.IRepository<SampleShop.Data.Entities.Product, int>> net9.0",
                $"{Data}|SampleShop.Data.OrderRepository BaseType {Data}|SampleShop.Data.RepositoryBase <SampleShop.Data.RepositoryBase> net9.0",
                $"{Data}|SampleShop.Data.OrderRepository Interface {Data}|SampleShop.Data.IOrderRepository <SampleShop.Data.IOrderRepository> net9.0",
                $"{Data}|SampleShop.Data.ProductRepository BaseType {Data}|SampleShop.Data.RepositoryBase <SampleShop.Data.RepositoryBase> net9.0",
                $"{Data}|SampleShop.Data.ProductRepository Interface {Data}|SampleShop.Data.IProductRepository <SampleShop.Data.IProductRepository> net9.0",
                $"{Data}|SampleShop.Data.SqlConnectionFactory Interface {Data}|SampleShop.Data.IDbConnectionFactory <SampleShop.Data.IDbConnectionFactory> net9.0",
                $"{Services}|SampleShop.Services.OrderService Interface {Services}|SampleShop.Services.IOrderService <SampleShop.Services.IOrderService> net9.0",
                $"{Services}|SampleShop.Services.PricingService Interface {Services}|SampleShop.Services.IPricingService <SampleShop.Services.IPricingService> net9.0",
                $"{Services}|SampleShop.Services.ProductService Interface {Services}|SampleShop.Services.IProductService <SampleShop.Services.IProductService> net9.0",
            ],
            _types.Edges.Select(e => $"{e.FromTypeId} {e.Kind} {e.ToTypeId} <{e.TargetDisplay}> {string.Join(";", e.TargetFrameworks)}"));

    [Fact]
    public void External_references_carry_assembly_names()
        => Assert.Equal(
            [
                $"{Api}|SampleShop.Api.Controllers.OrdersController BaseType Microsoft.AspNetCore.Mvc.ControllerBase @Microsoft.AspNetCore.Mvc.Core net9.0",
                $"{Api}|SampleShop.Api.Controllers.PlaceOrderRequest Interface System.IEquatable`1 @System.Runtime net9.0",
                $"{Api}|SampleShop.Api.Controllers.ProductsController BaseType Microsoft.AspNetCore.Mvc.ControllerBase @Microsoft.AspNetCore.Mvc.Core net9.0",
                $"{Api}|SampleShop.Api.Controllers.StatusController BaseType Microsoft.AspNetCore.Mvc.Controller @Microsoft.AspNetCore.Mvc.ViewFeatures net9.0",
                $"{Data}|SampleShop.Data.Ef.SampleShopDbContext BaseType Microsoft.EntityFrameworkCore.DbContext @Microsoft.EntityFrameworkCore net9.0",
                $"{Services}|SampleShop.Services.PricingService+PriceBreak Interface System.IEquatable`1 @System.Runtime net9.0",
                $"{Services}|SampleShop.Services.ProductNotFoundException BaseType System.Exception @System.Runtime net9.0",
                $"{Shared}|SampleShop.Shared.Money Interface System.IEquatable`1 @System.Runtime net8.0;net9.0",
                $"{Shared}|SampleShop.Shared.PagedResult`1 Interface System.IEquatable`1 @System.Runtime net8.0;net9.0",
            ],
            _types.ExternalReferences.Select(e =>
                $"{e.FromTypeId} {e.Kind} {e.MetadataName} @{e.AssemblyName} {string.Join(";", e.TargetFrameworks)}"));

    [Fact]
    public void External_display_keeps_type_arguments()
        => Assert.Equal(
            "System.IEquatable<SampleShop.Shared.PagedResult<T>>",
            Assert.Single(_types.ExternalReferences, e => e.FromTypeId.EndsWith("PagedResult`1")).TargetDisplay);

    [Fact]
    public void Generated_types_are_excluded_with_reason()
    {
        var excluded = Assert.Single(_types.ExcludedTypes);
        Assert.Equal($"{Tests}|AutoGeneratedProgram", excluded.Id);
        Assert.Equal(GeneratedCodeReason.NonSourceRoot, excluded.Reason);
        Assert.Equal("Microsoft.NET.Test.Sdk.Program.cs (outside the solution directory)", excluded.Detail);
    }

    [Fact]
    public void No_diagnostics_and_all_projects_analyzed()
    {
        Assert.Empty(_types.Diagnostics);
        Assert.Equal([Api, Data, Services, Shared, Tests], _types.AnalyzedProjectIds);
    }

    [Fact]
    public async Task Every_type_id_resolves_back_to_its_symbol()
    {
        foreach (var type in _types.Types)
        {
            var project = Assert.Single(fixture.SampleShopLoaded.Projects, p => p.ProjectId == type.ProjectId);
            foreach (var target in project.Targets)
            {
                var compilation = (await target.Project.GetCompilationAsync())!;
                var symbol = compilation.Assembly.GetTypeByMetadataName(type.MetadataName);
                Assert.True(symbol is not null, $"{type.MetadataName} not resolvable in {target.TargetFramework}");
                Assert.Equal(type.Name, symbol.Name);
            }
        }
    }

    [Fact]
    public void Two_runs_produce_identical_type_inventories()
        => Assert.Equal(
            System.Text.Json.JsonSerializer.Serialize(fixture.SampleShopTypes),
            System.Text.Json.JsonSerializer.Serialize(fixture.SampleShopTypesSecondRun));

    private static string Describe(TypeNode t)
    {
        var flags = (t.IsPartial ? "P" : "") + (t.IsAbstract ? "A" : "") + (t.IsSealed ? "S" : "")
                    + (t.IsStatic ? "T" : "") + (t.IsImplicitlyDeclared ? "I" : "");
        var locations = string.Join(", ", t.Locations.Select(l => $"{l.Path}:{l.StartLine}-{l.EndLine}"));
        var typeParameters = string.Join(",", t.TypeParameters);
        return $"{t.Id} | {t.Kind} | {t.Accessibility} | {Dash(flags)} | {Dash(typeParameters)} | " +
               $"{string.Join(";", t.TargetFrameworks)} | {locations}";

        static string Dash(string value) => value.Length == 0 ? "-" : value;
    }
}
