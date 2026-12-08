# Impact Analysis: ProductRepository.GetByIdAsync(int)

| Scan | Started | Completed | Solution | Database | Schema | Nodes | Edges |
|---|---|---|---|---|---|---|---|
| 1 | 2026-11-09T10:00:00.0000000Z | 2026-11-09T10:00:05.0000000Z | fixtures/SampleShop/SampleShop.sln | (none) | 2 | 169 | 304 |

Target: **ProductRepository.GetByIdAsync(int)** (Method) `member:src/SampleShop.Data/SampleShop.Data.csproj|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)`. Depth limit: 10.

Everything that may be affected if the target changes, with the shortest path that explains each result. `-EDGE->` follows an edge forwards and `<-EDGE-` walks it backwards (from the dependency to the dependent).

## Counts

| Type | Affected |
|---|---|
| Controller | 2 |
| Service | 2 |
| Repository | 1 |
| StoredProcedure | 0 |
| Table | 0 |
| Endpoint | 2 |
| Method | 4 |

## Endpoint (2)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| GET /api/Products/{id:int} | 3 | ViaInterface | exposed by an affected member |
| POST /api/orders | 3 | ViaInterface | exposed by an affected member |

Paths:

- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) -IMPLEMENTS-> IProductService.GetProductAsync(int) <-CALLS- ProductsController.GetById(int) -EXPOSES-> GET /api/Products/{id:int}`
- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) -IMPLEMENTS-> IOrderService.PlaceOrderAsync(int, int, int) <-CALLS- OrdersController.Place(PlaceOrderRequest) -EXPOSES-> POST /api/orders`

## Controller (2)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| OrdersController | 2 | ViaInterface, Container | contains an affected member |
| ProductsController | 2 | ViaInterface, Container | contains an affected member |

Paths:

- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) -IMPLEMENTS-> IOrderService.PlaceOrderAsync(int, int, int) <-CALLS- OrdersController.Place(PlaceOrderRequest) <-CONTAINS- OrdersController`
- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) -IMPLEMENTS-> IProductService.GetProductAsync(int) <-CALLS- ProductsController.GetById(int) <-CONTAINS- ProductsController`

## Service (2)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| OrderService | 1 | ViaInterface, Container | contains an affected member |
| ProductService | 1 | ViaInterface, Container | contains an affected member |

Paths:

- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) <-CONTAINS- OrderService`
- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) <-CONTAINS- ProductService`

## Repository (1)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| ProductRepository | 0 | Container | contains an affected member |

Paths:

- `ProductRepository.GetByIdAsync(int) <-CONTAINS- ProductRepository`

## Method (4)

| Affected | Depth | Flags | Why |
|---|---|---|---|
| OrderService.PlaceOrderAsync(int, int, int) | 1 | ViaInterface | CALLS Invocation via IRepository&lt;TEntity, TKey&gt;.GetByIdAsync(TKey) |
| ProductService.GetProductAsync(int) | 1 | ViaInterface | CALLS Invocation via IRepository&lt;TEntity, TKey&gt;.GetByIdAsync(TKey) |
| OrdersController.Place(PlaceOrderRequest) | 2 | ViaInterface | CALLS Invocation via IOrderService.PlaceOrderAsync(int, int, int) |
| ProductsController.GetById(int) | 2 | ViaInterface | CALLS Invocation via IProductService.GetProductAsync(int) |

Paths:

- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int)`
- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int)`
- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- OrderService.PlaceOrderAsync(int, int, int) -IMPLEMENTS-> IOrderService.PlaceOrderAsync(int, int, int) <-CALLS- OrdersController.Place(PlaceOrderRequest)`
- `ProductRepository.GetByIdAsync(int) -IMPLEMENTS-> IRepository<TEntity, TKey>.GetByIdAsync(TKey) <-CALLS- ProductService.GetProductAsync(int) -IMPLEMENTS-> IProductService.GetProductAsync(int) <-CALLS- ProductsController.GetById(int)`

## Unknown (0)

None: every database module this change could involve was fully analyzed.

## Coverage and diagnostics

Layers covered: Discovery, CodeAnalysis, Relationships, ApiSurface, Database, SqlModules, Links, Frontend, FrontendLinks.

### Not analyzed, or analyzed only partly (2)

| Area | Subject | Why |
|---|---|---|
| Interface dispatch | 10 result(s) flagged ViaInterface/ViaImplementation | reached through interface or virtual dispatch: affected if the run-time implementation is the in-solution one (narrowed by receiver type) |
| Database | data objects | no database was analyzed in this scan, so procedures, tables and views are not assessed |

### Diagnostics (1)

| Layer | Severity | Code | Message | Location |
|---|---|---|---|---|
| CodeAnalysis | Info | CODE010 | Generated type 'tests/SampleShop.Tests/SampleShop.Tests.csproj\|AutoGeneratedProgram' excluded (NonSourceRoot: Microsoft.NET.Test.Sdk.Program.cs (outside the solution directory)). |  |
