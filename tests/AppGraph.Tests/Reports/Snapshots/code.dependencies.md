# Dependency Report

| Scan | Started | Completed | Solution | Database | Schema | Nodes | Edges |
|---|---|---|---|---|---|---|---|
| 1 | 2026-11-09T10:00:00.0000000Z | 2026-11-09T10:00:05.0000000Z | fixtures/SampleShop/SampleShop.sln | (none) | 2 | 169 | 304 |

## Project dependencies (3)

| From | To | Target frameworks |
|---|---|---|
| SampleShop.Api | SampleShop.Services | net9.0 |
| SampleShop.Services | SampleShop.Data | net9.0 |
| SampleShop.Tests | SampleShop.Services | net9.0 |

## Package references (7)

| Project | Package | Version |
|---|---|---|
| SampleShop.Api | Microsoft.AspNetCore.OpenApi | 9.0.10 |
| SampleShop.Data | Dapper | 2.1.66 |
| SampleShop.Data | Microsoft.Data.SqlClient | 6.0.2 |
| SampleShop.Data | Microsoft.EntityFrameworkCore.SqlServer | 9.0.22 |
| SampleShop.Tests | Microsoft.NET.Test.Sdk | 17.14.1 |
| SampleShop.Tests | xunit | 2.9.3 |
| SampleShop.Tests | xunit.runner.visualstudio | 3.1.4 |

## Class dependencies (56)

Dependencies between solution types. External types (framework, packages) are not listed.

| From | Kind | To | Usage |
|---|---|---|---|
| CatalogRepository | USES | Category | ReturnType, ObjectCreation, TypeArgument |
| CatalogRepository | USES | Customer | ReturnType, TypeArgument |
| CatalogRepository | USES | OrderAuditEntry | ReturnType, TypeArgument |
| CatalogRepository | USES | SampleShopDbContext | Field, ConstructorInjection |
| IOrderRepository | INHERITS | IRepository&lt;TEntity, TKey&gt; |  |
| IOrderRepository | USES | Order | TypeArgument |
| IOrderService | USES | Order | ReturnType |
| IProductRepository | INHERITS | IRepository&lt;TEntity, TKey&gt; |  |
| IProductRepository | USES | Product | ReturnType, TypeArgument |
| IProductService | USES | Product | ReturnType |
| Order | USES | OrderStatus | Property, StaticMemberAccess |
| OrderRepository | USES | IDbConnectionFactory | ConstructorInjection |
| OrderRepository | IMPLEMENTS | IOrderRepository |  |
| OrderRepository | USES | Order | ReturnType, TypeArgument |
| OrderRepository | INHERITS | RepositoryBase |  |
| OrderService | USES | IOrderRepository | Field, ConstructorInjection |
| OrderService | IMPLEMENTS | IOrderService |  |
| OrderService | USES | IPricingService | Field, ConstructorInjection |
| OrderService | USES | IProductRepository | Field, ConstructorInjection |
| OrderService | USES | Order | ReturnType |
| OrderService | USES | Product | Local |
| OrderService | USES | ProductNotFoundException | ObjectCreation |
| OrdersController | USES | IOrderService | Field, ConstructorInjection |
| OrdersController | USES | Order | ReturnType, Local |
| OrdersController | USES | PlaceOrderRequest | Parameter |
| PricingService | IMPLEMENTS | IPricingService |  |
| PricingService | USES | PricingService.PriceBreak | Field, ObjectCreation, TypeArgument |
| PricingService | USES | Product | Parameter |
| PricingServiceTests | USES | PricingService | Field, ObjectCreation |
| ProductRepository | USES | IDbConnectionFactory | ConstructorInjection |
| ProductRepository | IMPLEMENTS | IProductRepository |  |
| ProductRepository | USES | Product | ReturnType, Local, TypeArgument |
| ProductRepository | INHERITS | RepositoryBase |  |
| ProductService | USES | IProductRepository | Field, ConstructorInjection |
| ProductService | IMPLEMENTS | IProductService |  |
| ProductService | USES | Product | ReturnType |
| ProductsController | USES | IProductService | Field, ConstructorInjection |
| ProductsController | USES | Product | ReturnType, Local |
| Program | USES | HealthEndpoints | StaticMemberAccess |
| Program | USES | IDbConnectionFactory | TypeArgument |
| Program | USES | IOrderRepository | TypeArgument |
| Program | USES | IOrderService | TypeArgument |
| Program | USES | IPricingService | TypeArgument |
| Program | USES | IProductRepository | TypeArgument |
| Program | USES | IProductService | TypeArgument |
| Program | USES | OrderRepository | TypeArgument |
| Program | USES | OrderService | TypeArgument |
| Program | USES | PricingService | TypeArgument |
| Program | USES | ProductRepository | TypeArgument |
| Program | USES | ProductService | TypeArgument |
| Program | USES | SqlConnectionFactory | ObjectCreation |
| RepositoryBase | USES | IDbConnectionFactory | Property, ConstructorParameter |
| SampleShopDbContext | USES | Category | Property |
| SampleShopDbContext | USES | Customer | Property |
| SampleShopDbContext | USES | OrderAuditEntry | Property, TypeArgument |
| SqlConnectionFactory | IMPLEMENTS | IDbConnectionFactory |  |

### Coupling

Depends on = distinct solution types this type uses, inherits or implements; depended on by = the reverse.

| Type | Role | Depends on | Depended on by |
|---|---|---|---|
| Program | Class | 13 | 0 |
| OrderService | Service | 7 | 1 |
| Product | Class | 0 | 7 |
| IProductRepository | Repository | 2 | 4 |
| Order | Class | 1 | 5 |
| IDbConnectionFactory | Service | 0 | 5 |
| IOrderRepository | Repository | 2 | 3 |
| OrderRepository | Repository | 4 | 1 |
| PricingService | Service | 3 | 2 |
| ProductRepository | Repository | 4 | 1 |
| CatalogRepository | Repository | 4 | 0 |
| IOrderService | Service | 1 | 3 |
| IProductService | Service | 1 | 3 |
| ProductService | Service | 3 | 1 |
| SampleShopDbContext | Repository | 3 | 1 |
| IPricingService | Service | 0 | 3 |
| OrdersController | Controller | 3 | 0 |
| RepositoryBase | Class | 1 | 2 |
| Category | Class | 0 | 2 |
| Customer | Class | 0 | 2 |
| IRepository&lt;TEntity, TKey&gt; | Repository | 0 | 2 |
| OrderAuditEntry | Class | 0 | 2 |
| ProductsController | Controller | 2 | 0 |
| SqlConnectionFactory | Service | 1 | 1 |
| HealthEndpoints | Class | 0 | 1 |
| OrderStatus | Enum | 0 | 1 |
| PlaceOrderRequest | Record | 0 | 1 |
| PricingService.PriceBreak | RecordStruct | 0 | 1 |
| PricingServiceTests | Class | 1 | 0 |
| ProductNotFoundException | Class | 0 | 1 |
| Money | RecordStruct | 0 | 0 |
| OrderAdminCommands | Repository | 0 | 0 |
| PagedResult&lt;T&gt; | Record | 0 | 0 |
| StatusController | Controller | 0 | 0 |
| TextNormalizer | Class | 0 | 0 |

### DI bindings (6)

| Service | Implementation | Lifetime | Registered at |
|---|---|---|---|
| IDbConnectionFactory | SqlConnectionFactory | Singleton | src/SampleShop.Api/Program.cs:10 |
| IOrderRepository | OrderRepository | Scoped | src/SampleShop.Api/Program.cs:12 |
| IOrderService | OrderService | Scoped | src/SampleShop.Api/Program.cs:15 |
| IPricingService | PricingService | Singleton | src/SampleShop.Api/Program.cs:13 |
| IProductRepository | ProductRepository | Scoped | src/SampleShop.Api/Program.cs:11 |
| IProductService | ProductService | Scoped | src/SampleShop.Api/Program.cs:14 |

## Method dependencies (65)

Calls between solution members. Possible targets: implementations/overrides the call may dispatch to, narrowed by receiver type.

| Caller | Kind | Callee | Receiver | Sites | Possible targets |
|---|---|---|---|---|---|
| CatalogRepository.AddCategoryAsync(string) | ObjectCreation | Category.Category() (implicit) |  | 1 |  |
| CatalogRepository.AddCategoryAsync(string) | PropertySet | Category.Name | Category | 1 |  |
| CatalogRepository.AddCategoryAsync(string) | PropertyGet | SampleShopDbContext.Categories | SampleShopDbContext | 1 |  |
| CatalogRepository.GetAuditTrailAsync(int) | PropertyGet | SampleShopDbContext.AuditEntries | SampleShopDbContext | 1 |  |
| CatalogRepository.GetCategoriesAsync() | PropertyGet | Category.Name | Category | 1 |  |
| CatalogRepository.GetCategoriesAsync() | PropertyGet | SampleShopDbContext.Categories | SampleShopDbContext | 1 |  |
| CatalogRepository.RenameCustomerAsync(int, string) | PropertyGet | Customer.CustomerId | Customer | 1 |  |
| CatalogRepository.RenameCustomerAsync(int, string) | PropertyGet | Customer.FullName | Customer | 1 |  |
| CatalogRepository.RenameCustomerAsync(int, string) | PropertyGet | SampleShopDbContext.People | SampleShopDbContext | 1 |  |
| CatalogRepository.SearchCustomersAsync(string) | PropertyGet | SampleShopDbContext.People | SampleShopDbContext | 1 |  |
| Money.Add(Money) | PropertyGet | Money.Amount | Money | 1 |  |
| Money.Add(Money) | PropertySet | Money.Amount | Money | 1 |  |
| Money.Add(Money) | PropertyGet | Money.Currency | Money | 2 |  |
| Money.ToString() | PropertyGet | Money.Amount | Money | 1 |  |
| Money.ToString() | PropertyGet | Money.Currency | Money | 1 |  |
| Money.Zero(string) | ObjectCreation | Money.Money(decimal, string) |  | 1 |  |
| Order.CanBeCancelled() | PropertyGet | Order.Status | Order | 1 |  |
| OrderRepository.CreateAsync(int, int, int, decimal) | Invocation | IDbConnectionFactory.Create() | IDbConnectionFactory | 1 | SqlConnectionFactory.Create() |
| OrderRepository.CreateAsync(int, int, int, decimal) | PropertyGet | RepositoryBase.Connections | OrderRepository | 1 |  |
| OrderRepository.GetByIdAsync(int) | Invocation | IDbConnectionFactory.Create() | IDbConnectionFactory | 1 | SqlConnectionFactory.Create() |
| OrderRepository.GetByIdAsync(int) | PropertyGet | RepositoryBase.Connections | OrderRepository | 1 |  |
| OrderRepository.OrderRepository(IDbConnectionFactory) | ConstructorInitializer | RepositoryBase.RepositoryBase(IDbConnectionFactory) | RepositoryBase | 1 |  |
| OrderService.GetOrderAsync(int) | Invocation | IRepository&lt;TEntity, TKey&gt;.GetByIdAsync(TKey) | IOrderRepository | 1 | OrderRepository.GetByIdAsync(int) |
| OrderService.PlaceOrderAsync(int, int, int) | Invocation | IOrderRepository.CreateAsync(int, int, int, decimal) | IOrderRepository | 1 | OrderRepository.CreateAsync(int, int, int, decimal) |
| OrderService.PlaceOrderAsync(int, int, int) | Invocation | IPricingService.CalculateTotal(decimal, int) | IPricingService | 1 | PricingService.CalculateTotal(decimal, int) |
| OrderService.PlaceOrderAsync(int, int, int) | Invocation | IRepository&lt;TEntity, TKey&gt;.GetByIdAsync(TKey) | IProductRepository | 1 | ProductRepository.GetByIdAsync(int) |
| OrderService.PlaceOrderAsync(int, int, int) | PropertyGet | Product.StockQuantity | Product | 1 |  |
| OrderService.PlaceOrderAsync(int, int, int) | PropertyGet | Product.UnitPrice | Product | 1 |  |
| OrderService.PlaceOrderAsync(int, int, int) | ObjectCreation | ProductNotFoundException.ProductNotFoundException(int) |  | 1 |  |
| OrdersController.GetById(int) | Invocation | IOrderService.GetOrderAsync(int) | IOrderService | 1 | OrderService.GetOrderAsync(int) |
| OrdersController.Place(PlaceOrderRequest) | Invocation | IOrderService.PlaceOrderAsync(int, int, int) | IOrderService | 1 | OrderService.PlaceOrderAsync(int, int, int) |
| OrdersController.Place(PlaceOrderRequest) | PropertyGet | PlaceOrderRequest.CustomerId | PlaceOrderRequest | 1 |  |
| OrdersController.Place(PlaceOrderRequest) | PropertyGet | PlaceOrderRequest.ProductId | PlaceOrderRequest | 1 |  |
| OrdersController.Place(PlaceOrderRequest) | PropertyGet | PlaceOrderRequest.Quantity | PlaceOrderRequest | 1 |  |
| PricingService (initializer) | ObjectCreation | PricingService.PriceBreak.PriceBreak(int, decimal) |  | 1 |  |
| PricingService.CalculateTotal(Product, int) | Invocation | PricingService.CalculateTotal(decimal, int) | PricingService | 1 |  |
| PricingService.CalculateTotal(Product, int) | PropertyGet | Product.UnitPrice | Product | 1 |  |
| PricingService.CalculateTotal(decimal, int) | Invocation | PricingService.ApplyDiscount(decimal, decimal) |  | 1 |  |
| PricingService.CalculateTotal(decimal, int) | PropertyGet | PricingService.PriceBreak.Discount | PricingService.PriceBreak | 1 |  |
| PricingService.CalculateTotal(decimal, int) | PropertyGet | PricingService.PriceBreak.MinQuantity | PricingService.PriceBreak | 1 |  |
| PricingServiceTests (initializer) | ObjectCreation | PricingService.PricingService() (implicit) |  | 1 |  |
| PricingServiceTests.At_bulk_threshold_applies_discount() | Invocation | PricingService.CalculateTotal(decimal, int) | PricingService | 1 |  |
| PricingServiceTests.Below_bulk_threshold_charges_full_price() | Invocation | PricingService.CalculateTotal(decimal, int) | PricingService | 1 |  |
| PricingServiceTests.Non_positive_quantity_throws() | Invocation | PricingService.CalculateTotal(decimal, int) | PricingService | 1 |  |
| ProductNotFoundException.ProductNotFoundException(int) | PropertySet | ProductNotFoundException.ProductId | ProductNotFoundException | 1 |  |
| ProductRepository.AdjustStockAsync(int, int) | Invocation | IDbConnectionFactory.Create() | IDbConnectionFactory | 1 | SqlConnectionFactory.Create() |
| ProductRepository.AdjustStockAsync(int, int) | PropertyGet | RepositoryBase.Connections | ProductRepository | 1 |  |
| ProductRepository.GetAllAsync() | Invocation | IDbConnectionFactory.Create() | IDbConnectionFactory | 1 | SqlConnectionFactory.Create() |
| ProductRepository.GetAllAsync() | PropertyGet | RepositoryBase.Connections | ProductRepository | 1 |  |
| ProductRepository.GetByIdAsync(int) | Invocation | IDbConnectionFactory.Create() | IDbConnectionFactory | 1 | SqlConnectionFactory.Create() |
| ProductRepository.GetByIdAsync(int) | PropertyGet | RepositoryBase.Connections | ProductRepository | 1 |  |
| ProductRepository.ProductRepository(IDbConnectionFactory) | ConstructorInitializer | RepositoryBase.RepositoryBase(IDbConnectionFactory) | RepositoryBase | 1 |  |
| ProductRepository.SearchAsync(string, bool) | Invocation | IDbConnectionFactory.Create() | IDbConnectionFactory | 1 | SqlConnectionFactory.Create() |
| ProductRepository.SearchAsync(string, bool) | PropertyGet | RepositoryBase.Connections | ProductRepository | 1 |  |
| ProductService.GetProductAsync(int) | Invocation | IRepository&lt;TEntity, TKey&gt;.GetByIdAsync(TKey) | IProductRepository | 1 | ProductRepository.GetByIdAsync(int) |
| ProductService.GetProductsAsync() | Invocation | IProductRepository.GetAllAsync() | IProductRepository | 1 | ProductRepository.GetAllAsync() |
| ProductsController.GetAll() | Invocation | IProductService.GetProductsAsync() | IProductService | 1 | ProductService.GetProductsAsync() |
| ProductsController.GetById(int) | Invocation | IProductService.GetProductAsync(int) | IProductService | 1 | ProductService.GetProductAsync(int) |
| Program.&lt;Main&gt;$(string[]) | MethodReference | HealthEndpoints.GetHealth() |  | 1 |  |
| Program.&lt;Main&gt;$(string[]) | Invocation | IPricingService.CalculateTotal(decimal, int) | IPricingService | 1 | PricingService.CalculateTotal(decimal, int) |
| Program.&lt;Main&gt;$(string[]) | ObjectCreation | SqlConnectionFactory.SqlConnectionFactory(string) |  | 1 |  |
| RepositoryBase.RepositoryBase(IDbConnectionFactory) | PropertySet | RepositoryBase.Connections | RepositoryBase | 1 |  |
| SampleShopDbContext.OnModelCreating(ModelBuilder) | PropertyGet | OrderAuditEntry.AuditId | OrderAuditEntry | 1 |  |
| TextNormalizer.Collapse(string) | Invocation | TextNormalizer.Normalize(string) |  | 1 |  |
| TextNormalizer.Normalize(string) | Invocation | TextNormalizer.Collapse(string) |  | 1 |  |

## Cycles (1)

| Level | Members |
|---|---|
| Method | TextNormalizer.Collapse(string) &lt;-&gt; TextNormalizer.Normalize(string) |

## Coverage and diagnostics

Layers covered: Discovery, CodeAnalysis, Relationships.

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
