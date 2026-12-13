# Impact Analysis: dbo.Products.StockQuantity

| Scan | Started | Completed | Solution | Database | Schema | Nodes | Edges |
|---|---|---|---|---|---|---|---|
| 1 | 2026-11-09T10:00:00.0000000Z | 2026-11-09T10:00:05.0000000Z | fixtures/SampleShop/SampleShop.sln | SampleShopDb | 2 | 231 | 481 |

Target: **dbo.Products.StockQuantity** (Column) `column:dbo.Products.StockQuantity`. Depth limit: 10.

Everything that may be affected if the target changes, with the shortest path that explains each result. `-EDGE->` follows an edge forwards and `<-EDGE-` walks it backwards (from the dependency to the dependent).

## Counts

| Type | Affected |
|---|---|
| Controller | 2 |
| Service | 2 |
| Repository | 2 |
| StoredProcedure | 3 |
| Table | 0 |
| Endpoint | 3 |
| Method | 10 |
| View | 1 |

## Endpoint (3)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| GET /api/Products | 4 | ViaInterface | exposed by an affected member |
| GET /api/Products/{id:int} | 4 | ViaInterface | exposed by an affected member |
| POST /api/orders | 4 | ViaInterface | exposed by an affected member |

Paths:

- `dbo.Products.StockQuantity <-READS- ProductRepository.GetAllAsync() -IMPLEMENTS-> IProductRepository.GetAllAsync() <-CALLS- ProductService.GetProductsAsync() -IMPLEMENTS-> IProductService.GetProductsAsync() <-CALLS- ProductsController.GetAll() -EXPOSES-> GET /api/Products`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) -IMPLEMENTS-> IProductService.GetProductAsync(int) <-CALLS- ProductsController.GetById(int) -EXPOSES-> GET /api/Products/{id:int}`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) -IMPLEMENTS-> IOrderService.PlaceOrderAsync(int, int, int) <-CALLS- OrdersController.Place(PlaceOrderRequest) -EXPOSES-> POST /api/orders`

## Controller (2)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| OrdersController | 3 | ViaInterface, Container | contains an affected member |
| ProductsController | 3 | ViaInterface, Container | contains an affected member |

Paths:

- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) -IMPLEMENTS-> IOrderService.PlaceOrderAsync(int, int, int) <-CALLS- OrdersController.Place(PlaceOrderRequest) <-CONTAINS- OrdersController`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetAllAsync() -IMPLEMENTS-> IProductRepository.GetAllAsync() <-CALLS- ProductService.GetProductsAsync() -IMPLEMENTS-> IProductService.GetProductsAsync() <-CALLS- ProductsController.GetAll() <-CONTAINS- ProductsController`

## Service (2)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| OrderService | 2 | ViaInterface, Container | contains an affected member |
| ProductService | 2 | ViaInterface, Container | contains an affected member |

Paths:

- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) <-CONTAINS- OrderService`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetAllAsync() -IMPLEMENTS-> IProductRepository.GetAllAsync() <-CALLS- ProductService.GetProductsAsync() <-CONTAINS- ProductService`

## Repository (2)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| ProductRepository | 1 | Container | contains an affected member |
| OrderRepository | 2 | Container | contains an affected member |

Paths:

- `dbo.Products.StockQuantity <-READS- ProductRepository.AdjustStockAsync(int, int) <-CONTAINS- ProductRepository`
- `dbo.Products.StockQuantity <-READS- dbo.usp_CreateOrder <-EXECUTES- OrderRepository.CreateAsync(int, int, int, decimal) <-CONTAINS- OrderRepository`

## Method (10)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| ProductRepository.AdjustStockAsync(int, int) | 1 |  | READS, WRITES Update |
| ProductRepository.GetAllAsync() | 1 |  | READS |
| ProductRepository.GetByIdAsync(int) | 1 |  | READS |
| OrderRepository.CreateAsync(int, int, int, decimal) | 2 |  | EXECUTES |
| OrderService.PlaceOrderAsync(int, int, int) | 2 | ViaInterface | CALLS Invocation via IOrderRepository.CreateAsync(int, int, int, decimal), CALLS Invocation via IRepository&lt;TEntity, TKey&gt;.GetByIdAsync(TKey) |
| ProductService.GetProductAsync(int) | 2 | ViaInterface | CALLS Invocation via IRepository&lt;TEntity, TKey&gt;.GetByIdAsync(TKey) |
| ProductService.GetProductsAsync() | 2 | ViaInterface | CALLS Invocation via IProductRepository.GetAllAsync() |
| OrdersController.Place(PlaceOrderRequest) | 3 | ViaInterface | CALLS Invocation via IOrderService.PlaceOrderAsync(int, int, int) |
| ProductsController.GetAll() | 3 | ViaInterface | CALLS Invocation via IProductService.GetProductsAsync() |
| ProductsController.GetById(int) | 3 | ViaInterface | CALLS Invocation via IProductService.GetProductAsync(int) |

Paths:

- `dbo.Products.StockQuantity <-READS- ProductRepository.AdjustStockAsync(int, int)`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetAllAsync()`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int)`
- `dbo.Products.StockQuantity <-READS- dbo.usp_CreateOrder <-EXECUTES- OrderRepository.CreateAsync(int, int, int, decimal)`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int)`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int)`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetAllAsync() -IMPLEMENTS-> IProductRepository.GetAllAsync() <-CALLS- ProductService.GetProductsAsync()`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) -IMPLEMENTS-> IOrderService.PlaceOrderAsync(int, int, int) <-CALLS- OrdersController.Place(PlaceOrderRequest)`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetAllAsync() -IMPLEMENTS-> IProductRepository.GetAllAsync() <-CALLS- ProductService.GetProductsAsync() -IMPLEMENTS-> IProductService.GetProductsAsync() <-CALLS- ProductsController.GetAll()`
- `dbo.Products.StockQuantity <-READS- ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) -IMPLEMENTS-> IProductService.GetProductAsync(int) <-CALLS- ProductsController.GetById(int)`

## StoredProcedure (3)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| dbo.usp_CreateOrder | 1 |  | READS, WRITES Update |
| dbo.usp_GetProductById | 1 |  | READS |
| dbo.usp_UpsertProduct | 1 |  | WRITES Merge |

Paths:

- `dbo.Products.StockQuantity <-READS- dbo.usp_CreateOrder`
- `dbo.Products.StockQuantity <-READS- dbo.usp_GetProductById`
- `dbo.Products.StockQuantity <-WRITES- dbo.usp_UpsertProduct`

## View (1)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| dbo.vw_ProductCatalog | 1 |  | READS |

Paths:

- `dbo.Products.StockQuantity <-READS- dbo.vw_ProductCatalog`

## Unknown (1)

Not fully analyzable (e.g. dynamic SQL): neither claimed nor ruled out; review by hand.

- dbo.usp_SearchProducts

## Coverage and diagnostics

Layers covered: Discovery, CodeAnalysis, Relationships, ApiSurface, Database, SqlModules, Links, Frontend, FrontendLinks.

### Not analyzed, or analyzed only partly (2)

| Area | Subject | Why |
|---|---|---|
| Dynamic SQL | dbo.usp_SearchProducts | StoredProcedure is only partly analyzed (analyzability Partial); whether it is affected is unknown |
| Interface dispatch | 13 result(s) flagged ViaInterface/ViaImplementation | reached through interface or virtual dispatch: affected if the run-time implementation is the in-solution one (narrowed by receiver type) |

### Diagnostics (4)

| Layer | Severity | Code | Message | Location |
|---|---|---|---|---|
| CodeAnalysis | Info | CODE010 | Generated type 'tests/SampleShop.Tests/SampleShop.Tests.csproj\|AutoGeneratedProgram' excluded (NonSourceRoot: Microsoft.NET.Test.Sdk.Program.cs (outside the solution directory)). |  |
| SqlModules | Warning | SQL002 | 'dbo.usp_SearchProducts' line 12: sp_executesql runs dynamic SQL; its reads, writes and calls are not analyzed. | dbo.usp_SearchProducts:12 |
| Links | Warning | LINK001 | CommandText of 'command' is built at run time ('"DELETE FROM dbo.Orders_" + tableSuffix + " WHERE Status = 3"'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)') | src/SampleShop.Data/Ado/OrderAdminCommands.cs:39 |
| Links | Warning | LINK001 | EF Core FromSqlRaw SQL is built at run time ('"SELECT * FROM dbo.Customers ORDER BY " + orderBy'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)') | src/SampleShop.Data/Ef/CatalogRepository.cs:35 |
