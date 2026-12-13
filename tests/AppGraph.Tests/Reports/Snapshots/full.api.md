# API Report

| Scan | Started | Completed | Solution | Database | Schema | Nodes | Edges |
|---|---|---|---|---|---|---|---|
| 1 | 2026-11-09T10:00:00.0000000Z | 2026-11-09T10:00:05.0000000Z | fixtures/SampleShop/SampleShop.sln | SampleShopDb | 2 | 231 | 481 |

## Controllers (3)

| Controller | Project | [ApiController] | Routes | Endpoints | Services used | Classified by |
|---|---|---|---|---|---|---|
| OrdersController | SampleShop.Api | yes | api/orders | GET /api/orders/{id:int}, POST /api/orders | IOrderService, OrderService (DI binding) | ControllerBaseType (High): derives from Microsoft.AspNetCore.Mvc.ControllerBase |
| ProductsController | SampleShop.Api | yes | api/[controller] | GET /api/Products, GET /api/Products/{id:int} | IProductService, ProductService (DI binding) | ControllerBaseType (High): derives from Microsoft.AspNetCore.Mvc.ControllerBase |
| StatusController | SampleShop.Api | no |  | ANY /Status/Index/{id?}, GET /Status/Version/{id?} |  | ControllerBaseType (High): derives from Microsoft.AspNetCore.Mvc.ControllerBase |

## Endpoints (8)

Services, repositories and tables are reached through the handler's calls (transitively, through interface dispatch).

| Method | Route | Source | Handler | Owner | Services | Repositories | Tables |
|---|---|---|---|---|---|---|---|
| ANY | /Status/Index/{id?} | ConventionalRoute | StatusController.Index() | StatusController |  |  |  |
| GET | /Status/Version/{id?} | ConventionalRoute | StatusController.Version() | StatusController |  |  |  |
| GET | /api/Products | AttributeRoute | ProductsController.GetAll() | ProductsController | ProductService, SqlConnectionFactory | ProductRepository | dbo.Products (READS) |
| GET | /api/Products/{id:int} | AttributeRoute | ProductsController.GetById(int) | ProductsController | ProductService, SqlConnectionFactory | ProductRepository | dbo.Products (READS) |
| GET | /api/health | MinimalApi | HealthEndpoints.GetHealth() | HealthEndpoints |  |  |  |
| POST | /api/orders | AttributeRoute | OrdersController.Place(PlaceOrderRequest) | OrdersController | OrderService, PricingService, SqlConnectionFactory | OrderRepository, ProductRepository | audit.OrderAudit (WRITES Insert), dbo.OrderLines (WRITES Insert), dbo.Orders (WRITES Insert), dbo.Products (READS, WRITES Update) |
| GET | /api/orders/{id:int} | AttributeRoute | OrdersController.GetById(int) | OrdersController | OrderService, SqlConnectionFactory | OrderRepository | dbo.Orders (READS) |
| GET | /api/pricing/quote | MinimalApi | lambda in Program.&lt;Main&gt;$(string[]) | Program | not traced | not traced | not traced |

## Services (8)

Bound to: for an interface, its DI implementations; for a class, the interfaces DI binds to it.

| Service | Kind | Bound to | Used by | Classified by |
|---|---|---|---|---|
| IDbConnectionFactory | Interface | SqlConnectionFactory (Singleton) | OrderRepository, ProductRepository, Program, RepositoryBase | DiServiceInterface (High): DI service type bound to SampleShop.Data.SqlConnectionFactory |
| IOrderService | Interface | OrderService (Scoped) | OrdersController, Program | DiServiceInterface (High): DI service type bound to SampleShop.Services.OrderService |
| IPricingService | Interface | PricingService (Singleton) | OrderService, Program | DiServiceInterface (High): DI service type bound to SampleShop.Services.PricingService |
| IProductService | Interface | ProductService (Scoped) | ProductsController, Program | DiServiceInterface (High): DI service type bound to SampleShop.Services.ProductService |
| OrderService | Class | IOrderService (Scoped) | Program | DiImplementation (High): registered in DI as Scoped implementation of SampleShop.Services.IOrderService (src/SampleShop.Api/Program.cs:15) |
| PricingService | Class | IPricingService (Singleton) | PricingServiceTests, Program | DiImplementation (High): registered in DI as Singleton implementation of SampleShop.Services.IPricingService (src/SampleShop.Api/Program.cs:13) |
| ProductService | Class | IProductService (Scoped) | Program | DiImplementation (High): registered in DI as Scoped implementation of SampleShop.Services.IProductService (src/SampleShop.Api/Program.cs:14) |
| SqlConnectionFactory | Class | IDbConnectionFactory (Singleton) | Program | DiImplementation (High): registered in DI as Singleton implementation of SampleShop.Data.IDbConnectionFactory (src/SampleShop.Api/Program.cs:10) |

## Coverage and diagnostics

Layers covered: Relationships, ApiSurface, Links.

### Not analyzed, or analyzed only partly (2)

| Area | Subject | Why |
|---|---|---|
| Lambda handler | GET /api/pricing/quote | the handler is a lambda in Program.&lt;Main&gt;$(string[]); its calls are not separated from the enclosing method, so services and tables are not traced |
| Interface dispatch | services, repositories and tables reached | calls through interfaces are followed to the in-solution implementations of the receiver type (DI binding is not required); other run-time implementations (mocks, decorators, reflection) are not known |

### Diagnostics (2)

| Layer | Severity | Code | Message | Location |
|---|---|---|---|---|
| Links | Warning | LINK001 | CommandText of 'command' is built at run time ('"DELETE FROM dbo.Orders_" + tableSuffix + " WHERE Status = 3"'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)') | src/SampleShop.Data/Ado/OrderAdminCommands.cs:39 |
| Links | Warning | LINK001 | EF Core FromSqlRaw SQL is built at run time ('"SELECT * FROM dbo.Customers ORDER BY " + orderBy'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)') | src/SampleShop.Data/Ef/CatalogRepository.cs:35 |
