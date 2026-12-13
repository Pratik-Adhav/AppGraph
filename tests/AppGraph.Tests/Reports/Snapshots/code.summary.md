# Solution Summary

| Scan | Started | Completed | Solution | Database | Schema | Nodes | Edges |
|---|---|---|---|---|---|---|---|
| 1 | 2026-11-09T10:00:00.0000000Z | 2026-11-09T10:00:05.0000000Z | fixtures/SampleShop/SampleShop.sln | (none) | 2 | 169 | 304 |

## Totals

| Item | Count |
|---|---|
| Projects analyzed | 5 |
| Projects skipped | 0 |
| Namespaces | 10 |
| Types | 35 |
| · Class | 23 |
| · Enum | 1 |
| · Interface | 7 |
| · Record | 2 |
| · RecordStruct | 2 |
| Members (methods, constructors, properties, ...) | 104 |
| · Constructor | 16 |
| · LocalFunction | 1 |
| · Method | 49 |
| · Property | 36 |
| · Synthesized | 2 |
| Endpoints | 8 |
| Packages | 7 |

## Projects (5)

| Project | Kind | Target frameworks | Documents | Namespaces | Classes | Interfaces | Members | Skipped |
|---|---|---|---|---|---|---|---|---|
| SampleShop.Api | WebApi | net9.0 | 5 | 3 | 6 | 0 | 14 |  |
| SampleShop.Data | ClassLibrary | net9.0 | 18 | 4 | 13 | 4 | 54 |  |
| SampleShop.Services | ClassLibrary | net9.0 | 7 | 1 | 5 | 3 | 20 |  |
| SampleShop.Shared | ClassLibrary | net8.0, net9.0 | 3 | 1 | 3 | 0 | 13 |  |
| SampleShop.Tests | Test | net9.0 | 1 | 1 | 1 | 0 | 3 |  |

## Classes (28)

Every non-interface type: classes, records, structs and enums (see Kind).

| Type | Kind | Role | Namespace | Project | Access | Modifiers | Members | Location |
|---|---|---|---|---|---|---|---|---|
| Program | Class |  |  | SampleShop.Api | Internal | implicit | 1 | src/SampleShop.Api/Program.cs:1 |
| OrdersController | Class | Controller | SampleShop.Api.Controllers | SampleShop.Api | Public | sealed | 3 | src/SampleShop.Api/Controllers/OrdersController.cs:7 |
| PlaceOrderRequest | Record |  | SampleShop.Api.Controllers | SampleShop.Api | Public | sealed | 4 | src/SampleShop.Api/Controllers/OrdersController.cs:30 |
| ProductsController | Class | Controller | SampleShop.Api.Controllers | SampleShop.Api | Public | sealed | 3 | src/SampleShop.Api/Controllers/ProductsController.cs:7 |
| StatusController | Class | Controller | SampleShop.Api.Controllers | SampleShop.Api | Public | sealed | 2 | src/SampleShop.Api/Controllers/StatusController.cs:6 |
| HealthEndpoints | Class |  | SampleShop.Api.Endpoints | SampleShop.Api | Public | static | 1 | src/SampleShop.Api/Endpoints/HealthEndpoints.cs:3 |
| OrderRepository | Class | Repository | SampleShop.Data | SampleShop.Data | Public | sealed | 3 | src/SampleShop.Data/OrderRepository.cs:7 |
| ProductRepository | Class | Repository | SampleShop.Data | SampleShop.Data | Public | sealed | 5 | src/SampleShop.Data/ProductRepository.cs:7 |
| RepositoryBase | Class |  | SampleShop.Data | SampleShop.Data | Public | abstract | 2 | src/SampleShop.Data/RepositoryBase.cs:3 |
| SqlConnectionFactory | Class | Service | SampleShop.Data | SampleShop.Data | Public | sealed | 2 | src/SampleShop.Data/SqlConnectionFactory.cs:6 |
| OrderAdminCommands | Class | Repository | SampleShop.Data.Ado | SampleShop.Data | Public | sealed | 4 | src/SampleShop.Data/Ado/OrderAdminCommands.cs:6 |
| CatalogRepository | Class | Repository | SampleShop.Data.Ef | SampleShop.Data | Public | sealed | 7 | src/SampleShop.Data/Ef/CatalogRepository.cs:5 |
| Category | Class |  | SampleShop.Data.Ef | SampleShop.Data | Public | sealed | 3 | src/SampleShop.Data/Ef/Category.cs:4 |
| Customer | Class |  | SampleShop.Data.Ef | SampleShop.Data | Public | sealed | 5 | src/SampleShop.Data/Ef/Customer.cs:6 |
| OrderAuditEntry | Class |  | SampleShop.Data.Ef | SampleShop.Data | Public | sealed | 4 | src/SampleShop.Data/Ef/OrderAuditEntry.cs:4 |
| SampleShopDbContext | Class | Repository | SampleShop.Data.Ef | SampleShop.Data | Public | sealed | 5 | src/SampleShop.Data/Ef/SampleShopDbContext.cs:5 |
| Order | Class |  | SampleShop.Data.Entities | SampleShop.Data | Public | sealed, partial | 6 | src/SampleShop.Data/Entities/Order.Rules.cs:3 |
| OrderStatus | Enum |  | SampleShop.Data.Entities | SampleShop.Data | Public |  | 0 | src/SampleShop.Data/Entities/OrderStatus.cs:3 |
| Product | Class |  | SampleShop.Data.Entities | SampleShop.Data | Public | sealed | 4 | src/SampleShop.Data/Entities/Product.cs:3 |
| OrderService | Class | Service | SampleShop.Services | SampleShop.Services | Public | sealed | 3 | src/SampleShop.Services/OrderService.cs:6 |
| PricingService | Class | Service | SampleShop.Services | SampleShop.Services | Public | sealed | 3 | src/SampleShop.Services/PricingService.cs:5 |
| PricingService.PriceBreak | RecordStruct |  | SampleShop.Services | SampleShop.Services | Private |  | 3 | src/SampleShop.Services/PricingService.cs:26 |
| ProductNotFoundException | Class |  | SampleShop.Services | SampleShop.Services | Public | sealed | 2 | src/SampleShop.Services/ProductNotFoundException.cs:3 |
| ProductService | Class | Service | SampleShop.Services | SampleShop.Services | Public | sealed | 3 | src/SampleShop.Services/ProductService.cs:6 |
| Money | RecordStruct |  | SampleShop.Shared | SampleShop.Shared | Public |  | 6 | src/SampleShop.Shared/Money.cs:3 |
| PagedResult&lt;T&gt; | Record |  | SampleShop.Shared | SampleShop.Shared | Public | sealed | 5 | src/SampleShop.Shared/PagedResult.cs:3 |
| TextNormalizer | Class |  | SampleShop.Shared | SampleShop.Shared | Public | static | 2 | src/SampleShop.Shared/TextNormalizer.cs:4 |
| PricingServiceTests | Class |  | SampleShop.Tests | SampleShop.Tests | Public |  | 3 | tests/SampleShop.Tests/PricingServiceTests.cs:6 |

## Interfaces (7)

| Interface | Role | Namespace | Project | Access | Members | Location |
|---|---|---|---|---|---|---|
| IDbConnectionFactory | Service | SampleShop.Data | SampleShop.Data | Public | 1 | src/SampleShop.Data/IDbConnectionFactory.cs:5 |
| IOrderRepository | Repository | SampleShop.Data | SampleShop.Data | Public | 1 | src/SampleShop.Data/IOrderRepository.cs:5 |
| IProductRepository | Repository | SampleShop.Data | SampleShop.Data | Public | 1 | src/SampleShop.Data/IProductRepository.cs:5 |
| IRepository&lt;TEntity, TKey&gt; | Repository | SampleShop.Data | SampleShop.Data | Public | 1 | src/SampleShop.Data/IRepository.cs:3 |
| IOrderService | Service | SampleShop.Services | SampleShop.Services | Public | 2 | src/SampleShop.Services/IOrderService.cs:5 |
| IPricingService | Service | SampleShop.Services | SampleShop.Services | Public | 1 | src/SampleShop.Services/IPricingService.cs:3 |
| IProductService | Service | SampleShop.Services | SampleShop.Services | Public | 2 | src/SampleShop.Services/IProductService.cs:5 |

## Methods (104)

All members: methods, constructors, properties, local functions, and compiler-synthesized call targets.

### CatalogRepository (7)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| AddCategoryAsync(string) | Method | Public | async | src/SampleShop.Data/Ef/CatalogRepository.cs:14 |
| CatalogRepository(SampleShopDbContext) | Constructor | Public |  | src/SampleShop.Data/Ef/CatalogRepository.cs:9 |
| DeleteCustomerAsync(int) | Method | Public |  | src/SampleShop.Data/Ef/CatalogRepository.cs:30 |
| GetAuditTrailAsync(int) | Method | Public |  | src/SampleShop.Data/Ef/CatalogRepository.cs:25 |
| GetCategoriesAsync() | Method | Public |  | src/SampleShop.Data/Ef/CatalogRepository.cs:11 |
| RenameCustomerAsync(int, string) | Method | Public |  | src/SampleShop.Data/Ef/CatalogRepository.cs:20 |
| SearchCustomersAsync(string) | Method | Public |  | src/SampleShop.Data/Ef/CatalogRepository.cs:34 |

### Category (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Category() (implicit) | Synthesized |  |  |  |
| CategoryId | Property | Public |  | src/SampleShop.Data/Ef/Category.cs:6 |
| Name | Property | Public |  | src/SampleShop.Data/Ef/Category.cs:7 |

### Customer (5)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| CreatedAtUtc | Property | Public |  | src/SampleShop.Data/Ef/Customer.cs:13 |
| CustomerId | Property | Public |  | src/SampleShop.Data/Ef/Customer.cs:9 |
| Email | Property | Public |  | src/SampleShop.Data/Ef/Customer.cs:10 |
| FullName | Property | Public |  | src/SampleShop.Data/Ef/Customer.cs:11 |
| Phone | Property | Public |  | src/SampleShop.Data/Ef/Customer.cs:12 |

### HealthEndpoints (1)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetHealth() | Method | Public | static | src/SampleShop.Api/Endpoints/HealthEndpoints.cs:5 |

### IDbConnectionFactory (1)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Create() | Method | Public | abstract | src/SampleShop.Data/IDbConnectionFactory.cs:7 |

### IOrderRepository (1)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| CreateAsync(int, int, int, decimal) | Method | Public | abstract | src/SampleShop.Data/IOrderRepository.cs:7 |

### IOrderService (2)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetOrderAsync(int) | Method | Public | abstract | src/SampleShop.Services/IOrderService.cs:7 |
| PlaceOrderAsync(int, int, int) | Method | Public | abstract | src/SampleShop.Services/IOrderService.cs:8 |

### IPricingService (1)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| CalculateTotal(decimal, int) | Method | Public | abstract | src/SampleShop.Services/IPricingService.cs:5 |

### IProductRepository (1)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetAllAsync() | Method | Public | abstract | src/SampleShop.Data/IProductRepository.cs:7 |

### IProductService (2)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetProductAsync(int) | Method | Public | abstract | src/SampleShop.Services/IProductService.cs:8 |
| GetProductsAsync() | Method | Public | abstract | src/SampleShop.Services/IProductService.cs:7 |

### IRepository&lt;TEntity, TKey&gt; (1)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetByIdAsync(TKey) | Method | Public | abstract | src/SampleShop.Data/IRepository.cs:6 |

### Money (6)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Add(Money) | Method | Public |  | src/SampleShop.Shared/Money.cs:7 |
| Amount | Property | Public |  | src/SampleShop.Shared/Money.cs:3 |
| Currency | Property | Public |  | src/SampleShop.Shared/Money.cs:3 |
| Money(decimal, string) | Constructor | Public |  | src/SampleShop.Shared/Money.cs:3 |
| ToString() | Method | Public | override | src/SampleShop.Shared/Money.cs:14 |
| Zero(string) | Method | Public | static | src/SampleShop.Shared/Money.cs:5 |

### Order (6)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| CanBeCancelled() | Method | Public |  | src/SampleShop.Data/Entities/Order.Rules.cs:5 |
| CreatedAtUtc | Property | Public |  | src/SampleShop.Data/Entities/Order.cs:7 |
| CustomerId | Property | Public |  | src/SampleShop.Data/Entities/Order.cs:6 |
| OrderId | Property | Public |  | src/SampleShop.Data/Entities/Order.cs:5 |
| Status | Property | Public |  | src/SampleShop.Data/Entities/Order.cs:9 |
| Total | Property | Public |  | src/SampleShop.Data/Entities/Order.cs:8 |

### OrderAdminCommands (4)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| CancelAsync(int) | Method | Public | async | src/SampleShop.Data/Ado/OrderAdminCommands.cs:14 |
| CountOrdersAsync(int) | Method | Public | async | src/SampleShop.Data/Ado/OrderAdminCommands.cs:23 |
| OrderAdminCommands(string) | Constructor | Public |  | src/SampleShop.Data/Ado/OrderAdminCommands.cs:12 |
| PurgeAsync(string) | Method | Public | async | src/SampleShop.Data/Ado/OrderAdminCommands.cs:34 |

### OrderAuditEntry (4)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Action | Property | Public |  | src/SampleShop.Data/Ef/OrderAuditEntry.cs:8 |
| AuditId | Property | Public |  | src/SampleShop.Data/Ef/OrderAuditEntry.cs:6 |
| ChangedAtUtc | Property | Public |  | src/SampleShop.Data/Ef/OrderAuditEntry.cs:9 |
| OrderId | Property | Public |  | src/SampleShop.Data/Ef/OrderAuditEntry.cs:7 |

### OrderRepository (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| CreateAsync(int, int, int, decimal) | Method | Public | async | src/SampleShop.Data/OrderRepository.cs:21 |
| GetByIdAsync(int) | Method | Public | async | src/SampleShop.Data/OrderRepository.cs:13 |
| OrderRepository(IDbConnectionFactory) | Constructor | Public |  | src/SampleShop.Data/OrderRepository.cs:9 |

### OrderService (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetOrderAsync(int) | Method | Public |  | src/SampleShop.Services/OrderService.cs:19 |
| OrderService(IOrderRepository, IProductRepository, IPricingService) | Constructor | Public |  | src/SampleShop.Services/OrderService.cs:12 |
| PlaceOrderAsync(int, int, int) | Method | Public | async | src/SampleShop.Services/OrderService.cs:21 |

### OrdersController (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetById(int) | Method | Public | async | src/SampleShop.Api/Controllers/OrdersController.cs:15 |
| OrdersController(IOrderService) | Constructor | Public |  | src/SampleShop.Api/Controllers/OrdersController.cs:13 |
| Place(PlaceOrderRequest) | Method | Public | async | src/SampleShop.Api/Controllers/OrdersController.cs:22 |

### PagedResult&lt;T&gt; (5)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Items | Property | Public |  | src/SampleShop.Shared/PagedResult.cs:3 |
| Page | Property | Public |  | src/SampleShop.Shared/PagedResult.cs:3 |
| PageSize | Property | Public |  | src/SampleShop.Shared/PagedResult.cs:3 |
| PagedResult(IReadOnlyList&lt;T&gt;, int, int, int) | Constructor | Public |  | src/SampleShop.Shared/PagedResult.cs:3 |
| TotalCount | Property | Public |  | src/SampleShop.Shared/PagedResult.cs:3 |

### PlaceOrderRequest (4)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| CustomerId | Property | Public |  | src/SampleShop.Api/Controllers/OrdersController.cs:30 |
| PlaceOrderRequest(int, int, int) | Constructor | Public |  | src/SampleShop.Api/Controllers/OrdersController.cs:30 |
| ProductId | Property | Public |  | src/SampleShop.Api/Controllers/OrdersController.cs:30 |
| Quantity | Property | Public |  | src/SampleShop.Api/Controllers/OrdersController.cs:30 |

### PricingService (4)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| ApplyDiscount(decimal, decimal) | LocalFunction | NotApplicable | static | src/SampleShop.Services/PricingService.cs:21 |
| CalculateTotal(Product, int) | Method | Public |  | src/SampleShop.Services/PricingService.cs:24 |
| CalculateTotal(decimal, int) | Method | Public |  | src/SampleShop.Services/PricingService.cs:12 |
| PricingService() (implicit) | Synthesized |  |  |  |

### PricingService.PriceBreak (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Discount | Property | Public |  | src/SampleShop.Services/PricingService.cs:26 |
| MinQuantity | Property | Public |  | src/SampleShop.Services/PricingService.cs:26 |
| PriceBreak(int, decimal) | Constructor | Public |  | src/SampleShop.Services/PricingService.cs:26 |

### PricingServiceTests (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| At_bulk_threshold_applies_discount() | Method | Public |  | tests/SampleShop.Tests/PricingServiceTests.cs:14 |
| Below_bulk_threshold_charges_full_price() | Method | Public |  | tests/SampleShop.Tests/PricingServiceTests.cs:10 |
| Non_positive_quantity_throws() | Method | Public |  | tests/SampleShop.Tests/PricingServiceTests.cs:18 |

### Product (4)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Name | Property | Public |  | src/SampleShop.Data/Entities/Product.cs:6 |
| ProductId | Property | Public |  | src/SampleShop.Data/Entities/Product.cs:5 |
| StockQuantity | Property | Public |  | src/SampleShop.Data/Entities/Product.cs:8 |
| UnitPrice | Property | Public |  | src/SampleShop.Data/Entities/Product.cs:7 |

### ProductNotFoundException (2)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| ProductId | Property | Public |  | src/SampleShop.Services/ProductNotFoundException.cs:9 |
| ProductNotFoundException(int) | Constructor | Public |  | src/SampleShop.Services/ProductNotFoundException.cs:5 |

### ProductRepository (5)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| AdjustStockAsync(int, int) | Method | Public | async | src/SampleShop.Data/ProductRepository.cs:33 |
| GetAllAsync() | Method | Public | async | src/SampleShop.Data/ProductRepository.cs:17 |
| GetByIdAsync(int) | Method | Public | async | src/SampleShop.Data/ProductRepository.cs:25 |
| ProductRepository(IDbConnectionFactory) | Constructor | Public |  | src/SampleShop.Data/ProductRepository.cs:13 |
| SearchAsync(string, bool) | Method | Public | async | src/SampleShop.Data/ProductRepository.cs:39 |

### ProductService (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetProductAsync(int) | Method | Public |  | src/SampleShop.Services/ProductService.cs:14 |
| GetProductsAsync() | Method | Public |  | src/SampleShop.Services/ProductService.cs:12 |
| ProductService(IProductRepository) | Constructor | Public |  | src/SampleShop.Services/ProductService.cs:10 |

### ProductsController (3)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| GetAll() | Method | Public | async | src/SampleShop.Api/Controllers/ProductsController.cs:15 |
| GetById(int) | Method | Public | async | src/SampleShop.Api/Controllers/ProductsController.cs:19 |
| ProductsController(IProductService) | Constructor | Public |  | src/SampleShop.Api/Controllers/ProductsController.cs:13 |

### Program (1)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| &lt;Main&gt;$(string[]) | Method | Private | static, implicit | src/SampleShop.Api/Program.cs:1 |

### RepositoryBase (2)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Connections | Property | Protected |  | src/SampleShop.Data/RepositoryBase.cs:7 |
| RepositoryBase(IDbConnectionFactory) | Constructor | Protected |  | src/SampleShop.Data/RepositoryBase.cs:5 |

### SampleShopDbContext (5)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| AuditEntries | Property | Public |  | src/SampleShop.Data/Ef/SampleShopDbContext.cs:15 |
| Categories | Property | Public |  | src/SampleShop.Data/Ef/SampleShopDbContext.cs:11 |
| OnModelCreating(ModelBuilder) | Method | Protected | override | src/SampleShop.Data/Ef/SampleShopDbContext.cs:17 |
| People | Property | Public |  | src/SampleShop.Data/Ef/SampleShopDbContext.cs:13 |
| SampleShopDbContext(DbContextOptions&lt;SampleShopDbContext&gt;) | Constructor | Public |  | src/SampleShop.Data/Ef/SampleShopDbContext.cs:7 |

### SqlConnectionFactory (2)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Create() | Method | Public |  | src/SampleShop.Data/SqlConnectionFactory.cs:12 |
| SqlConnectionFactory(string) | Constructor | Public |  | src/SampleShop.Data/SqlConnectionFactory.cs:10 |

### StatusController (2)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Index() | Method | Public |  | src/SampleShop.Api/Controllers/StatusController.cs:8 |
| Version() | Method | Public |  | src/SampleShop.Api/Controllers/StatusController.cs:10 |

### TextNormalizer (2)

| Member | Kind | Access | Modifiers | Location |
|---|---|---|---|---|
| Collapse(string) | Method | Private | static | src/SampleShop.Shared/TextNormalizer.cs:9 |
| Normalize(string) | Method | Public | static | src/SampleShop.Shared/TextNormalizer.cs:6 |

## Coverage and diagnostics

Layers covered: Discovery, CodeAnalysis, Relationships, ApiSurface, Database, SqlModules, Links.

### Not analyzed, or analyzed only partly (4)

| Area | Subject | Why |
|---|---|---|
| Generated code | SampleShop.Tests | Generated type 'tests/SampleShop.Tests/SampleShop.Tests.csproj\|AutoGeneratedProgram' excluded (NonSourceRoot: Microsoft.NET.Test.Sdk.Program.cs (outside the solution directory)). |
| Compiler-synthesized member | Category.Category() (implicit) | no source: it is a call target only and its body is not analyzed |
| Compiler-synthesized member | PricingService.PricingService() (implicit) | no source: it is a call target only and its body is not analyzed |
| External calls | 103 call sites to 68 external members | calls into framework and package assemblies are recorded on the calling member but are not followed (external code is not analyzed) |

### Diagnostics (1)

| Layer | Severity | Code | Message | Location |
|---|---|---|---|---|
| CodeAnalysis | Info | CODE010 | Generated type 'tests/SampleShop.Tests/SampleShop.Tests.csproj\|AutoGeneratedProgram' excluded (NonSourceRoot: Microsoft.NET.Test.Sdk.Program.cs (outside the solution directory)). |  |
