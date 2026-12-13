using AppGraph.Core.Code;
using AppGraph.Tests.Discovery;
using Microsoft.CodeAnalysis;

namespace AppGraph.Tests.CodeAnalysis;

/// <summary>Stage 2b: SampleShop members must match fixtures/SampleShop/EXPECTED.md exactly.</summary>
[Collection(DiscoveryCollection.Name)]
public class SampleShopMemberTests(DiscoveryFixture fixture)
{
    private readonly CodeInventory _code = fixture.SampleShopTypes;

    private static readonly Dictionary<string, string> Abbreviations = new()
    {
        ["src/SampleShop.Api/SampleShop.Api.csproj|"] = "Api|",
        ["src/SampleShop.Data/SampleShop.Data.csproj|"] = "Data|",
        ["src/SampleShop.Services/SampleShop.Services.csproj|"] = "Services|",
        ["src/SampleShop.Shared/SampleShop.Shared.csproj|"] = "Shared|",
        ["tests/SampleShop.Tests/SampleShop.Tests.csproj|"] = "Tests|",
    };

    /// <summary>
    /// ID (project abbreviated) | kind | accessibility | flags | return type | accessors | implemented interface members |
    /// overridden member | locations (relative to the project folder).
    /// Flags: S=static A=async a=abstract v=virtual o=override s=sealed x=extension p=partial I=implicitly declared.
    /// </summary>
    private static readonly string[] ExpectedMembers =
    [
        "Api|M:Program.{Main}$(System.String[]) | Method | Private | SI | void | - | impl=- | ovr=- | Program.cs:1-36",
        "Api|M:SampleShop.Api.Controllers.OrdersController.#ctor(SampleShop.Services.IOrderService) | Constructor | Public | - | - | - | impl=- | ovr=- | Controllers/OrdersController.cs:13-13",
        "Api|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32) | Method | Public | A | System.Threading.Tasks.Task<Microsoft.AspNetCore.Mvc.ActionResult<SampleShop.Data.Entities.Order>> | - | impl=- | ovr=- | Controllers/OrdersController.cs:15-20",
        "Api|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest) | Method | Public | A | System.Threading.Tasks.Task<Microsoft.AspNetCore.Mvc.ActionResult<int>> | - | impl=- | ovr=- | Controllers/OrdersController.cs:22-27",
        "Api|M:SampleShop.Api.Controllers.PlaceOrderRequest.#ctor(System.Int32,System.Int32,System.Int32) | Constructor | Public | - | - | - | impl=- | ovr=- | Controllers/OrdersController.cs:30-30",
        "Api|M:SampleShop.Api.Controllers.ProductsController.#ctor(SampleShop.Services.IProductService) | Constructor | Public | - | - | - | impl=- | ovr=- | Controllers/ProductsController.cs:13-13",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetAll | Method | Public | A | System.Threading.Tasks.Task<Microsoft.AspNetCore.Mvc.ActionResult<System.Collections.Generic.IReadOnlyList<SampleShop.Data.Entities.Product>>> | - | impl=- | ovr=- | Controllers/ProductsController.cs:15-17",
        "Api|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32) | Method | Public | A | System.Threading.Tasks.Task<Microsoft.AspNetCore.Mvc.ActionResult<SampleShop.Data.Entities.Product>> | - | impl=- | ovr=- | Controllers/ProductsController.cs:19-24",
        "Api|M:SampleShop.Api.Controllers.StatusController.Index | Method | Public | - | Microsoft.AspNetCore.Mvc.IActionResult | - | impl=- | ovr=- | Controllers/StatusController.cs:8-8",
        "Api|M:SampleShop.Api.Controllers.StatusController.Version | Method | Public | - | Microsoft.AspNetCore.Mvc.IActionResult | - | impl=- | ovr=- | Controllers/StatusController.cs:10-11",
        "Api|M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth | Method | Public | S | Microsoft.AspNetCore.Http.IResult | - | impl=- | ovr=- | Endpoints/HealthEndpoints.cs:5-5",
        "Api|P:SampleShop.Api.Controllers.PlaceOrderRequest.CustomerId | Property | Public | - | int | get:Public init:Public | impl=- | ovr=- | Controllers/OrdersController.cs:30-30",
        "Api|P:SampleShop.Api.Controllers.PlaceOrderRequest.ProductId | Property | Public | - | int | get:Public init:Public | impl=- | ovr=- | Controllers/OrdersController.cs:30-30",
        "Api|P:SampleShop.Api.Controllers.PlaceOrderRequest.Quantity | Property | Public | - | int | get:Public init:Public | impl=- | ovr=- | Controllers/OrdersController.cs:30-30",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.#ctor(System.String) | Constructor | Public | - | - | - | impl=- | ovr=- | Ado/OrderAdminCommands.cs:12-12",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) | Method | Public | A | System.Threading.Tasks.Task | - | impl=- | ovr=- | Ado/OrderAdminCommands.cs:14-21",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) | Method | Public | A | System.Threading.Tasks.Task<int> | - | impl=- | ovr=- | Ado/OrderAdminCommands.cs:23-31",
        "Data|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String) | Method | Public | A | System.Threading.Tasks.Task<int> | - | impl=- | ovr=- | Ado/OrderAdminCommands.cs:34-40",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.#ctor(SampleShop.Data.Ef.SampleShopDbContext) | Constructor | Public | - | - | - | impl=- | ovr=- | Ef/CatalogRepository.cs:9-9",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String) | Method | Public | A | System.Threading.Tasks.Task | - | impl=- | ovr=- | Ef/CatalogRepository.cs:14-18",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.DeleteCustomerAsync(System.Int32) | Method | Public | - | System.Threading.Tasks.Task<int> | - | impl=- | ovr=- | Ef/CatalogRepository.cs:30-31",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32) | Method | Public | - | System.Threading.Tasks.Task<System.Collections.Generic.List<SampleShop.Data.Ef.OrderAuditEntry>> | - | impl=- | ovr=- | Ef/CatalogRepository.cs:25-28",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync | Method | Public | - | System.Threading.Tasks.Task<System.Collections.Generic.List<SampleShop.Data.Ef.Category>> | - | impl=- | ovr=- | Ef/CatalogRepository.cs:11-12",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) | Method | Public | - | System.Threading.Tasks.Task<int> | - | impl=- | ovr=- | Ef/CatalogRepository.cs:20-23",
        "Data|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String) | Method | Public | - | System.Threading.Tasks.Task<System.Collections.Generic.List<SampleShop.Data.Ef.Customer>> | - | impl=- | ovr=- | Ef/CatalogRepository.cs:34-35",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions{SampleShop.Data.Ef.SampleShopDbContext}) | Constructor | Public | - | - | - | impl=- | ovr=- | Ef/SampleShopDbContext.cs:7-9",
        "Data|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) | Method | Protected | o | void | - | impl=- | ovr=ext:M:Microsoft.EntityFrameworkCore.DbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)@Microsoft.EntityFrameworkCore | Ef/SampleShopDbContext.cs:17-24",
        "Data|M:SampleShop.Data.Entities.Order.CanBeCancelled | Method | Public | - | bool | - | impl=- | ovr=- | Entities/Order.Rules.cs:5-5",
        "Data|M:SampleShop.Data.IDbConnectionFactory.Create | Method | Public | a | System.Data.IDbConnection | - | impl=- | ovr=- | IDbConnectionFactory.cs:7-7",
        "Data|M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | Method | Public | a | System.Threading.Tasks.Task<int> | - | impl=- | ovr=- | IOrderRepository.cs:7-7",
        "Data|M:SampleShop.Data.IProductRepository.GetAllAsync | Method | Public | a | System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<SampleShop.Data.Entities.Product>> | - | impl=- | ovr=- | IProductRepository.cs:7-7",
        "Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | Method | Public | a | System.Threading.Tasks.Task<TEntity?> | - | impl=- | ovr=- | IRepository.cs:6-6",
        "Data|M:SampleShop.Data.OrderRepository.#ctor(SampleShop.Data.IDbConnectionFactory) | Constructor | Public | - | - | - | impl=- | ovr=- | OrderRepository.cs:9-11",
        "Data|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | Method | Public | A | System.Threading.Tasks.Task<int> | - | impl=Data|M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | ovr=- | OrderRepository.cs:21-28",
        "Data|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32) | Method | Public | A | System.Threading.Tasks.Task<SampleShop.Data.Entities.Order?> | - | impl=Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | ovr=- | OrderRepository.cs:13-19",
        "Data|M:SampleShop.Data.ProductRepository.#ctor(SampleShop.Data.IDbConnectionFactory) | Constructor | Public | - | - | - | impl=- | ovr=- | ProductRepository.cs:13-15",
        "Data|M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32) | Method | Public | A | System.Threading.Tasks.Task<int> | - | impl=- | ovr=- | ProductRepository.cs:33-37",
        "Data|M:SampleShop.Data.ProductRepository.GetAllAsync | Method | Public | A | System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<SampleShop.Data.Entities.Product>> | - | impl=Data|M:SampleShop.Data.IProductRepository.GetAllAsync | ovr=- | ProductRepository.cs:17-23",
        "Data|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32) | Method | Public | A | System.Threading.Tasks.Task<SampleShop.Data.Entities.Product?> | - | impl=Data|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | ovr=- | ProductRepository.cs:25-31",
        "Data|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean) | Method | Public | A | System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<SampleShop.Data.Entities.Product>> | - | impl=- | ovr=- | ProductRepository.cs:39-47",
        "Data|M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory) | Constructor | Protected | - | - | - | impl=- | ovr=- | RepositoryBase.cs:5-5",
        "Data|M:SampleShop.Data.SqlConnectionFactory.#ctor(System.String) | Constructor | Public | - | - | - | impl=- | ovr=- | SqlConnectionFactory.cs:10-10",
        "Data|M:SampleShop.Data.SqlConnectionFactory.Create | Method | Public | - | System.Data.IDbConnection | - | impl=Data|M:SampleShop.Data.IDbConnectionFactory.Create | ovr=- | SqlConnectionFactory.cs:12-12",
        "Data|P:SampleShop.Data.Ef.Category.CategoryId | Property | Public | - | int | get:Public set:Public | impl=- | ovr=- | Ef/Category.cs:6-6",
        "Data|P:SampleShop.Data.Ef.Category.Name | Property | Public | - | string | get:Public set:Public | impl=- | ovr=- | Ef/Category.cs:7-7",
        "Data|P:SampleShop.Data.Ef.Customer.CreatedAtUtc | Property | Public | - | System.DateTime | get:Public set:Public | impl=- | ovr=- | Ef/Customer.cs:13-13",
        "Data|P:SampleShop.Data.Ef.Customer.CustomerId | Property | Public | - | int | get:Public set:Public | impl=- | ovr=- | Ef/Customer.cs:9-9",
        "Data|P:SampleShop.Data.Ef.Customer.Email | Property | Public | - | string | get:Public set:Public | impl=- | ovr=- | Ef/Customer.cs:10-10",
        "Data|P:SampleShop.Data.Ef.Customer.FullName | Property | Public | - | string | get:Public set:Public | impl=- | ovr=- | Ef/Customer.cs:11-11",
        "Data|P:SampleShop.Data.Ef.Customer.Phone | Property | Public | - | string? | get:Public set:Public | impl=- | ovr=- | Ef/Customer.cs:12-12",
        "Data|P:SampleShop.Data.Ef.OrderAuditEntry.Action | Property | Public | - | string | get:Public set:Public | impl=- | ovr=- | Ef/OrderAuditEntry.cs:8-8",
        "Data|P:SampleShop.Data.Ef.OrderAuditEntry.AuditId | Property | Public | - | long | get:Public set:Public | impl=- | ovr=- | Ef/OrderAuditEntry.cs:6-6",
        "Data|P:SampleShop.Data.Ef.OrderAuditEntry.ChangedAtUtc | Property | Public | - | System.DateTime | get:Public set:Public | impl=- | ovr=- | Ef/OrderAuditEntry.cs:9-9",
        "Data|P:SampleShop.Data.Ef.OrderAuditEntry.OrderId | Property | Public | - | int | get:Public set:Public | impl=- | ovr=- | Ef/OrderAuditEntry.cs:7-7",
        "Data|P:SampleShop.Data.Ef.SampleShopDbContext.AuditEntries | Property | Public | - | Microsoft.EntityFrameworkCore.DbSet<SampleShop.Data.Ef.OrderAuditEntry> | get:Public set:Public | impl=- | ovr=- | Ef/SampleShopDbContext.cs:15-15",
        "Data|P:SampleShop.Data.Ef.SampleShopDbContext.Categories | Property | Public | - | Microsoft.EntityFrameworkCore.DbSet<SampleShop.Data.Ef.Category> | get:Public set:Public | impl=- | ovr=- | Ef/SampleShopDbContext.cs:11-11",
        "Data|P:SampleShop.Data.Ef.SampleShopDbContext.People | Property | Public | - | Microsoft.EntityFrameworkCore.DbSet<SampleShop.Data.Ef.Customer> | get:Public set:Public | impl=- | ovr=- | Ef/SampleShopDbContext.cs:13-13",
        "Data|P:SampleShop.Data.Entities.Order.CreatedAtUtc | Property | Public | - | System.DateTime | get:Public set:Public | impl=- | ovr=- | Entities/Order.cs:7-7",
        "Data|P:SampleShop.Data.Entities.Order.CustomerId | Property | Public | - | int | get:Public set:Public | impl=- | ovr=- | Entities/Order.cs:6-6",
        "Data|P:SampleShop.Data.Entities.Order.OrderId | Property | Public | - | int | get:Public set:Public | impl=- | ovr=- | Entities/Order.cs:5-5",
        "Data|P:SampleShop.Data.Entities.Order.Status | Property | Public | - | SampleShop.Data.Entities.OrderStatus | get:Public set:Public | impl=- | ovr=- | Entities/Order.cs:9-9",
        "Data|P:SampleShop.Data.Entities.Order.Total | Property | Public | - | decimal | get:Public set:Public | impl=- | ovr=- | Entities/Order.cs:8-8",
        "Data|P:SampleShop.Data.Entities.Product.Name | Property | Public | - | string | get:Public set:Public | impl=- | ovr=- | Entities/Product.cs:6-6",
        "Data|P:SampleShop.Data.Entities.Product.ProductId | Property | Public | - | int | get:Public set:Public | impl=- | ovr=- | Entities/Product.cs:5-5",
        "Data|P:SampleShop.Data.Entities.Product.StockQuantity | Property | Public | - | int | get:Public set:Public | impl=- | ovr=- | Entities/Product.cs:8-8",
        "Data|P:SampleShop.Data.Entities.Product.UnitPrice | Property | Public | - | decimal | get:Public set:Public | impl=- | ovr=- | Entities/Product.cs:7-7",
        "Data|P:SampleShop.Data.RepositoryBase.Connections | Property | Protected | - | SampleShop.Data.IDbConnectionFactory | get:Protected | impl=- | ovr=- | RepositoryBase.cs:7-7",
        "Services|M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32) | Method | Public | a | System.Threading.Tasks.Task<SampleShop.Data.Entities.Order?> | - | impl=- | ovr=- | IOrderService.cs:7-7",
        "Services|M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Method | Public | a | System.Threading.Tasks.Task<int> | - | impl=- | ovr=- | IOrderService.cs:8-8",
        "Services|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32) | Method | Public | a | decimal | - | impl=- | ovr=- | IPricingService.cs:5-5",
        "Services|M:SampleShop.Services.IProductService.GetProductAsync(System.Int32) | Method | Public | a | System.Threading.Tasks.Task<SampleShop.Data.Entities.Product?> | - | impl=- | ovr=- | IProductService.cs:8-8",
        "Services|M:SampleShop.Services.IProductService.GetProductsAsync | Method | Public | a | System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<SampleShop.Data.Entities.Product>> | - | impl=- | ovr=- | IProductService.cs:7-7",
        "Services|M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService) | Constructor | Public | - | - | - | impl=- | ovr=- | OrderService.cs:12-17",
        "Services|M:SampleShop.Services.OrderService.GetOrderAsync(System.Int32) | Method | Public | - | System.Threading.Tasks.Task<SampleShop.Data.Entities.Order?> | - | impl=Services|M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32) | ovr=- | OrderService.cs:19-19",
        "Services|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | Method | Public | A | System.Threading.Tasks.Task<int> | - | impl=Services|M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | ovr=- | OrderService.cs:21-31",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(SampleShop.Data.Entities.Product,System.Int32) | Method | Public | - | decimal | - | impl=- | ovr=- | PricingService.cs:24-24",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32) | Method | Public | - | decimal | - | impl=Services|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32) | ovr=- | PricingService.cs:12-22",
        "Services|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)::ApplyDiscount(decimal,decimal) | LocalFunction | NotApplicable | S | decimal | - | impl=- | ovr=- | PricingService.cs:21-21",
        "Services|M:SampleShop.Services.PricingService.PriceBreak.#ctor(System.Int32,System.Decimal) | Constructor | Public | - | - | - | impl=- | ovr=- | PricingService.cs:26-26",
        "Services|M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32) | Constructor | Public | - | - | - | impl=- | ovr=- | ProductNotFoundException.cs:5-7",
        "Services|M:SampleShop.Services.ProductService.#ctor(SampleShop.Data.IProductRepository) | Constructor | Public | - | - | - | impl=- | ovr=- | ProductService.cs:10-10",
        "Services|M:SampleShop.Services.ProductService.GetProductAsync(System.Int32) | Method | Public | - | System.Threading.Tasks.Task<SampleShop.Data.Entities.Product?> | - | impl=Services|M:SampleShop.Services.IProductService.GetProductAsync(System.Int32) | ovr=- | ProductService.cs:14-14",
        "Services|M:SampleShop.Services.ProductService.GetProductsAsync | Method | Public | - | System.Threading.Tasks.Task<System.Collections.Generic.IReadOnlyList<SampleShop.Data.Entities.Product>> | - | impl=Services|M:SampleShop.Services.IProductService.GetProductsAsync | ovr=- | ProductService.cs:12-12",
        "Services|P:SampleShop.Services.PricingService.PriceBreak.Discount | Property | Public | - | decimal | get:Public init:Public | impl=- | ovr=- | PricingService.cs:26-26",
        "Services|P:SampleShop.Services.PricingService.PriceBreak.MinQuantity | Property | Public | - | int | get:Public init:Public | impl=- | ovr=- | PricingService.cs:26-26",
        "Services|P:SampleShop.Services.ProductNotFoundException.ProductId | Property | Public | - | int | get:Public | impl=- | ovr=- | ProductNotFoundException.cs:9-9",
        "Shared|M:SampleShop.Shared.Money.#ctor(System.Decimal,System.String) | Constructor | Public | - | - | - | impl=- | ovr=- | Money.cs:3-3",
        "Shared|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money) | Method | Public | - | SampleShop.Shared.Money | - | impl=- | ovr=- | Money.cs:7-12",
        "Shared|M:SampleShop.Shared.Money.ToString | Method | Public | o | string | - | impl=- | ovr=ext:M:System.ValueType.ToString@System.Runtime | Money.cs:14-14",
        "Shared|M:SampleShop.Shared.Money.Zero(System.String) | Method | Public | S | SampleShop.Shared.Money | - | impl=- | ovr=- | Money.cs:5-5",
        "Shared|M:SampleShop.Shared.PagedResult`1.#ctor(System.Collections.Generic.IReadOnlyList{`0},System.Int32,System.Int32,System.Int32) | Constructor | Public | - | - | - | impl=- | ovr=- | PagedResult.cs:3-3",
        "Shared|M:SampleShop.Shared.TextNormalizer.Collapse(System.String) | Method | Private | S | string | - | impl=- | ovr=- | TextNormalizer.cs:9-10",
        "Shared|M:SampleShop.Shared.TextNormalizer.Normalize(System.String) | Method | Public | S | string | - | impl=- | ovr=- | TextNormalizer.cs:6-7",
        "Shared|P:SampleShop.Shared.Money.Amount | Property | Public | - | decimal | get:Public init:Public | impl=- | ovr=- | Money.cs:3-3",
        "Shared|P:SampleShop.Shared.Money.Currency | Property | Public | - | string | get:Public init:Public | impl=- | ovr=- | Money.cs:3-3",
        "Shared|P:SampleShop.Shared.PagedResult`1.Items | Property | Public | - | System.Collections.Generic.IReadOnlyList<T> | get:Public init:Public | impl=- | ovr=- | PagedResult.cs:3-3",
        "Shared|P:SampleShop.Shared.PagedResult`1.Page | Property | Public | - | int | get:Public init:Public | impl=- | ovr=- | PagedResult.cs:3-3",
        "Shared|P:SampleShop.Shared.PagedResult`1.PageSize | Property | Public | - | int | get:Public init:Public | impl=- | ovr=- | PagedResult.cs:3-3",
        "Shared|P:SampleShop.Shared.PagedResult`1.TotalCount | Property | Public | - | int | get:Public init:Public | impl=- | ovr=- | PagedResult.cs:3-3",
        "Tests|M:SampleShop.Tests.PricingServiceTests.At_bulk_threshold_applies_discount | Method | Public | - | void | - | impl=- | ovr=- | PricingServiceTests.cs:14-16",
        "Tests|M:SampleShop.Tests.PricingServiceTests.Below_bulk_threshold_charges_full_price | Method | Public | - | void | - | impl=- | ovr=- | PricingServiceTests.cs:10-12",
        "Tests|M:SampleShop.Tests.PricingServiceTests.Non_positive_quantity_throws | Method | Public | - | void | - | impl=- | ovr=- | PricingServiceTests.cs:18-20",
    ];

    [Fact]
    public void Members_match_exactly() => Assert.Equal(ExpectedMembers, _code.Members.Select(Describe));

    [Fact]
    public void Member_counts_by_project()
        => Assert.Equal(
            ["Api 14", "Data 53", "Services 19", "Shared 13", "Tests 3"],
            _code.Members.GroupBy(m => Abbreviate(m.ProjectId + "|").TrimEnd('|')).Select(g => $"{g.Key} {g.Count()}"));

    [Fact]
    public void Overloads_get_distinct_ids()
    {
        var overloads = _code.Members.Where(m => m.ContainingTypeId.EndsWith("SampleShop.Services.PricingService") && m.Name == "CalculateTotal").ToList();
        Assert.Equal(
            [
                "src/SampleShop.Services/SampleShop.Services.csproj|M:SampleShop.Services.PricingService.CalculateTotal(SampleShop.Data.Entities.Product,System.Int32)",
                "src/SampleShop.Services/SampleShop.Services.csproj|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)",
            ],
            overloads.Select(m => m.Id));
        Assert.Equal(["CalculateTotal(Product, int)", "CalculateTotal(decimal, int)"], overloads.Select(m => m.DisplaySignature));
    }

    [Fact]
    public void All_member_ids_are_unique() => Assert.Equal(_code.Members.Count, _code.Members.Select(m => m.Id).Distinct().Count());

    [Fact]
    public void Member_ids_are_stable_across_runs()
        => Assert.Equal(_code.Members.Select(m => m.Id), fixture.SampleShopTypesSecondRun.Members.Select(m => m.Id));

    [Fact]
    public void Parameters_carry_names_types_and_nullability()
    {
        var getById = Assert.Single(_code.Members, m => m.Id.EndsWith("M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)"));
        Assert.Equal("System.Threading.Tasks.Task<SampleShop.Data.Entities.Product?>", getById.ReturnType);
        Assert.Equal(new ParameterInfo("productId", "int", "", false, false, false), Assert.Single(getById.Parameters));

        var ctor = Assert.Single(_code.Members, m => m.Id.EndsWith("M:SampleShop.Shared.PagedResult`1.#ctor(System.Collections.Generic.IReadOnlyList{`0},System.Int32,System.Int32,System.Int32)"));
        Assert.Equal(["Items:System.Collections.Generic.IReadOnlyList<T>", "Page:int", "PageSize:int", "TotalCount:int"],
            ctor.Parameters.Select(p => $"{p.Name}:{p.Type}"));
    }

    [Fact]
    public void Local_function_hangs_off_its_containing_method()
    {
        var local = Assert.Single(_code.Members, m => m.Kind == MemberKind.LocalFunction);
        Assert.Equal("src/SampleShop.Services/SampleShop.Services.csproj|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)", local.ContainingMemberId);
        Assert.Equal(local.ContainingMemberId + "::ApplyDiscount(decimal,decimal)", local.Id);
        Assert.Null(local.DocumentationId);
    }

    [Fact]
    public async Task Every_documentation_id_resolves_back_to_its_symbol()
    {
        foreach (var member in _code.Members.Where(m => m.DocumentationId is not null))
        {
            var project = Assert.Single(fixture.SampleShopLoaded.Projects, p => p.ProjectId == member.ProjectId);
            foreach (var target in project.Targets)
            {
                var compilation = (await target.Project.GetCompilationAsync())!;
                // Roslyn cannot parse back its own ID for the top-level-statements entry point ("{Main}$").
                var symbol = member.Name == "<Main>$"
                    ? compilation.GetEntryPoint(CancellationToken.None)
                    : DocumentationCommentId.GetFirstSymbolForDeclarationId(member.DocumentationId!, compilation);
                Assert.True(symbol is not null, $"{member.DocumentationId} not resolvable in {target.TargetFramework}");
                Assert.Equal(member.Name, symbol.Name);
            }
        }
    }

    private static string Abbreviate(string value)
    {
        foreach (var (full, abbreviation) in Abbreviations)
            value = value.Replace(full, abbreviation);
        return value;
    }

    private static string Describe(MemberNode m)
    {
        var flags = (m.IsStatic ? "S" : "") + (m.IsAsync ? "A" : "") + (m.IsAbstract ? "a" : "") + (m.IsVirtual ? "v" : "")
                    + (m.IsOverride ? "o" : "") + (m.IsSealed ? "s" : "") + (m.IsExtensionMethod ? "x" : "")
                    + (m.IsPartial ? "p" : "") + (m.IsImplicitlyDeclared ? "I" : "");
        var accessors = string.Join(" ", new[]
        {
            m.Getter is null ? null : $"get:{m.Getter.Accessibility}",
            m.Setter is null ? null : $"{(m.Setter.IsInitOnly ? "init" : "set")}:{m.Setter.Accessibility}",
        }.Where(a => a is not null));
        static string Ref(MemberReference r) => r.MemberId is { } id ? Abbreviate(id) : $"ext:{r.DocumentationId}@{r.AssemblyName}";
        var implemented = string.Join(",", m.ImplementedInterfaceMembers.Select(Ref));
        var overridden = m.OverriddenMember is null ? "-" : Ref(m.OverriddenMember);
        var projectDir = m.ProjectId[..(m.ProjectId.LastIndexOf('/') + 1)];
        var locations = string.Join(", ", m.Locations.Select(l => $"{l.Path.Replace(projectDir, "")}:{l.StartLine}-{l.EndLine}"));
        return $"{Abbreviate(m.Id)} | {m.Kind} | {m.Accessibility} | {(flags.Length == 0 ? "-" : flags)} | {m.ReturnType ?? "-"} | " +
               $"{(accessors.Length == 0 ? "-" : accessors)} | impl={(implemented.Length == 0 ? "-" : implemented)} | ovr={overridden} | {locations}";
    }
}
