# Database Report

| Scan | Started | Completed | Solution | Database | Schema | Nodes | Edges |
|---|---|---|---|---|---|---|---|
| 1 | 2026-11-09T10:00:00.0000000Z | 2026-11-09T10:00:05.0000000Z | fixtures/SampleShop/SampleShop.sln | SampleShopDb | 2 | 231 | 481 |

## Totals

| Item | Count |
|---|---|
| Tables | 6 |
| Views | 2 |
| Stored procedures | 9 |
| Functions | 2 |
| Columns | 43 |
| Foreign keys | 4 |
| EF entity mappings | 3 |
| C# data accesses | 14 |
| Modules not fully analyzable | 1 |
| Objects not referenced by code | 8 |

## Tables (6)

### audit.OrderAudit

Primary key: AuditId. Read by: CatalogRepository.GetAuditTrailAsync(int). Written by: audit.usp_LogOrderAction (Insert).

| Column | Type | Null | Notes |
|---|---|---|---|
| AuditId | bigint | no | PK, identity |
| OrderId | int | no |  |
| Action | nvarchar(20) | no |  |
| ChangedAtUtc | datetime2(3) | no | default (sysutcdatetime()) |

### dbo.Categories

Primary key: CategoryId. Read by: CatalogRepository.GetCategoriesAsync(), dbo.vw_ProductCatalog. Written by: CatalogRepository.AddCategoryAsync(string) (Insert).

| Column | Type | Null | Notes |
|---|---|---|---|
| CategoryId | int | no | PK, identity |
| Name | nvarchar(100) | no |  |

### dbo.Customers

Primary key: CustomerId. Read by: dbo.usp_DeleteCustomer, dbo.usp_GetCustomerOrderStats, dbo.vw_OrderSummary. Written by: CatalogRepository.RenameCustomerAsync(int, string) (Update), dbo.usp_DeleteCustomer (Delete).

| Column | Type | Null | Notes |
|---|---|---|---|
| CustomerId | int | no | PK, identity |
| Email | nvarchar(256) | no |  |
| FullName | nvarchar(200) | no |  |
| Phone | varchar(30) | yes |  |
| CreatedAtUtc | datetime2(7) | no | default (sysutcdatetime()) |

### dbo.OrderLines

Primary key: OrderId, LineNumber. Read by: dbo.fn_OrderTotal, dbo.usp_CancelOrder, dbo.usp_GetCustomerOrderStats, dbo.vw_OrderSummary. Written by: dbo.usp_CancelOrder (Delete), dbo.usp_CreateOrder (Insert).

| Column | Type | Null | Notes |
|---|---|---|---|
| OrderId | int | no | PK, FK -&gt; dbo.Orders.OrderId |
| LineNumber | int | no | PK |
| ProductId | int | no | FK -&gt; dbo.Products.ProductId |
| Quantity | int | no |  |
| UnitPrice | decimal(18,2) | no |  |
| LineTotal | decimal(29,2) | yes | computed ([Quantity]*[UnitPrice]) |

### dbo.Orders

Primary key: OrderId. Read by: OrderAdminCommands.CountOrdersAsync(int), OrderRepository.GetByIdAsync(int), dbo.usp_CancelOrder, dbo.usp_DeleteCustomer, dbo.usp_GetCustomerOrderStats, dbo.vw_OrderSummary. Written by: dbo.usp_CancelOrder (Update), dbo.usp_CreateOrder (Insert).

| Column | Type | Null | Notes |
|---|---|---|---|
| OrderId | int | no | PK, identity |
| CustomerId | int | no | FK -&gt; dbo.Customers.CustomerId |
| CreatedAtUtc | datetime2(7) | no | default (sysutcdatetime()) |
| Total | decimal(18,2) | no |  |
| Status | int | no | default ((0)) |
| Notes | nvarchar(max) | yes |  |

### dbo.Products

Primary key: ProductId. Read by: ProductRepository.AdjustStockAsync(int, int), ProductRepository.GetAllAsync(), ProductRepository.GetByIdAsync(int), dbo.fn_ProductsInCategory, dbo.usp_CreateOrder, dbo.usp_GetProductById, dbo.usp_UpdateProductPrice, dbo.usp_UpsertProduct, dbo.vw_ProductCatalog. Written by: ProductRepository.AdjustStockAsync(int, int) (Update), dbo.usp_CreateOrder (Update), dbo.usp_UpdateProductPrice (Update), dbo.usp_UpsertProduct (Merge).

| Column | Type | Null | Notes |
|---|---|---|---|
| ProductId | int | no | PK, identity |
| CategoryId | int | no | FK -&gt; dbo.Categories.CategoryId |
| Name | nvarchar(200) | no |  |
| UnitPrice | decimal(18,2) | no |  |
| StockQuantity | int | no | default ((0)) |
| RowVersion | rowversion | no |  |

## Views (2)

| View | Analyzability | Reads | Read by | Columns |
|---|---|---|---|---|
| dbo.vw_OrderSummary | Full | dbo.Customers, dbo.OrderLines, dbo.Orders |  | OrderId, Email, CreatedAtUtc, Status, LineCount, Total |
| dbo.vw_ProductCatalog | Full | dbo.Categories, dbo.Products |  | ProductId, ProductName, CategoryName, UnitPrice, StockQuantity |

## Stored procedures (9)

| Name | Analyzability | Parameters | Reads | Writes | Calls | Executed / called by |
|---|---|---|---|---|---|---|
| audit.usp_LogOrderAction | Full | @orderId int, @action nvarchar(20) |  | audit.OrderAudit (Insert) |  | dbo.usp_CancelOrder, dbo.usp_CreateOrder |
| dbo.usp_CancelOrder | Full | @orderId int | dbo.OrderLines, dbo.Orders | dbo.OrderLines (Delete), dbo.Orders (Update) | audit.usp_LogOrderAction | OrderAdminCommands.CancelAsync(int) |
| dbo.usp_CreateOrder | Full | @customerId int, @productId int, @quantity int, @total decimal(18,2) | dbo.Products | dbo.OrderLines (Insert), dbo.Orders (Insert), dbo.Products (Update) | audit.usp_LogOrderAction | OrderRepository.CreateAsync(int, int, int, decimal) |
| dbo.usp_DeleteCustomer | Full | @customerId int | dbo.Customers, dbo.Orders | dbo.Customers (Delete) |  | CatalogRepository.DeleteCustomerAsync(int) |
| dbo.usp_GetCustomerOrderStats | Full | @minOrders int | dbo.Customers, dbo.OrderLines, dbo.Orders |  |  |  |
| dbo.usp_GetProductById | Full | @productId int | dbo.Products |  |  |  |
| dbo.usp_SearchProducts | Partial | @sortColumn sysname, @descending bit, @nameFilter nvarchar(100) |  |  |  | ProductRepository.SearchAsync(string, bool) |
| dbo.usp_UpdateProductPrice | Full | @productId int, @newPrice decimal(18,2) | dbo.Products | dbo.Products (Update) |  |  |
| dbo.usp_UpsertProduct | Full | @productId int, @categoryId int, @name nvarchar(200), @unitPrice decimal(18,2), @stock int, @resultId int OUTPUT | dbo.Products | dbo.Products (Merge) |  |  |

## Functions (2)

| Name | Analyzability | Parameters | Reads | Writes | Calls | Executed / called by |
|---|---|---|---|---|---|---|
| dbo.fn_OrderTotal | Full | @orderId int | dbo.OrderLines |  |  |  |
| dbo.fn_ProductsInCategory | Full | @categoryId int | dbo.Products |  |  |  |

## Relationships: foreign keys (4)

| Foreign key | From | To | Columns | On delete | On update | Notes |
|---|---|---|---|---|---|---|
| dbo.FK_OrderLines_Orders | dbo.OrderLines | dbo.Orders | OrderId -&gt; OrderId | CASCADE | NO_ACTION |  |
| dbo.FK_OrderLines_Products | dbo.OrderLines | dbo.Products | ProductId -&gt; ProductId | NO_ACTION | NO_ACTION |  |
| dbo.FK_Orders_Customers | dbo.Orders | dbo.Customers | CustomerId -&gt; CustomerId | NO_ACTION | NO_ACTION |  |
| dbo.FK_Products_Categories | dbo.Products | dbo.Categories | CategoryId -&gt; CategoryId | NO_ACTION | NO_ACTION |  |

## Relationships: EF Core entity mappings (3)

| Entity | Table | Rule | Confidence |
|---|---|---|---|
| OrderAuditEntry | audit.OrderAudit | FluentToTable | high |
| Category | dbo.Categories | DbSetPropertyName | medium |
| Customer | dbo.Customers | TableAttribute | high |

## Relationships: C# data access (14)

| Member | Object | Access | Technology | Via | Confidence |
|---|---|---|---|---|---|
| CatalogRepository.AddCategoryAsync(string) | dbo.Categories | WRITES Insert | EfCore | EfEntity | medium |
| CatalogRepository.DeleteCustomerAsync(int) | dbo.usp_DeleteCustomer | EXECUTES | EfCore | InlineSql | high |
| CatalogRepository.GetAuditTrailAsync(int) | audit.OrderAudit | READS | EfCore | InlineSql | high |
| CatalogRepository.GetCategoriesAsync() | dbo.Categories | READS | EfCore | EfEntity | medium |
| CatalogRepository.RenameCustomerAsync(int, string) | dbo.Customers | WRITES Update | EfCore | EfEntity | high |
| OrderAdminCommands.CancelAsync(int) | dbo.usp_CancelOrder | EXECUTES | AdoNet | StoredProcedureCommand | high |
| OrderAdminCommands.CountOrdersAsync(int) | dbo.Orders | READS | AdoNet | InlineSql | high |
| OrderRepository.CreateAsync(int, int, int, decimal) | dbo.usp_CreateOrder | EXECUTES | Dapper | StoredProcedureCommand | high |
| OrderRepository.GetByIdAsync(int) | dbo.Orders | READS | Dapper | InlineSql | high |
| ProductRepository.AdjustStockAsync(int, int) | dbo.Products | READS | Dapper | InlineSql | high |
| ProductRepository.AdjustStockAsync(int, int) | dbo.Products | WRITES Update | Dapper | InlineSql | high |
| ProductRepository.GetAllAsync() | dbo.Products | READS | Dapper | InlineSql | high |
| ProductRepository.GetByIdAsync(int) | dbo.Products | READS | Dapper | InlineSql | high |
| ProductRepository.SearchAsync(string, bool) | dbo.usp_SearchProducts | EXECUTES | Dapper | StoredProcedureCommand | high |

## Not referenced by code (8)

Objects no analyzed C# code reaches, directly, through an EF mapping, or through the procedures it executes.

- dbo.fn_OrderTotal (Function)
- dbo.fn_ProductsInCategory (Function)
- dbo.usp_GetCustomerOrderStats (StoredProcedure)
- dbo.usp_GetProductById (StoredProcedure)
- dbo.usp_UpdateProductPrice (StoredProcedure)
- dbo.usp_UpsertProduct (StoredProcedure)
- dbo.vw_OrderSummary (View)
- dbo.vw_ProductCatalog (View)

## Coverage and diagnostics

Layers covered: Database, SqlModules, Links.

### Not analyzed, or analyzed only partly (6)

| Area | Subject | Why |
|---|---|---|
| Dynamic SQL | dbo.usp_SearchProducts | analyzability Partial: 'dbo.usp_SearchProducts' line 12: sp_executesql runs dynamic SQL; its reads, writes and calls are not analyzed. |
| SQL built at run time | src/SampleShop.Data/Ado/OrderAdminCommands.cs:39 | CommandText of 'command' is built at run time ('"DELETE FROM dbo.Orders_" + tableSuffix + " WHERE Status = 3"'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)') |
| SQL built at run time | src/SampleShop.Data/Ef/CatalogRepository.cs:35 | EF Core FromSqlRaw SQL is built at run time ('"SELECT * FROM dbo.Customers ORDER BY " + orderBy'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)') |
| Inferred by convention | 1 MAPS_TO edge(s) at medium confidence | EF Core mappings and entity accesses follow EF conventions (DbSet names, entity types), not SQL text; columns touched are not known |
| Inferred by convention | 1 READS edge(s) at medium confidence | EF Core mappings and entity accesses follow EF conventions (DbSet names, entity types), not SQL text; columns touched are not known |
| Inferred by convention | 1 WRITES edge(s) at medium confidence | EF Core mappings and entity accesses follow EF conventions (DbSet names, entity types), not SQL text; columns touched are not known |

### Diagnostics (3)

| Layer | Severity | Code | Message | Location |
|---|---|---|---|---|
| SqlModules | Warning | SQL002 | 'dbo.usp_SearchProducts' line 12: sp_executesql runs dynamic SQL; its reads, writes and calls are not analyzed. | dbo.usp_SearchProducts:12 |
| Links | Warning | LINK001 | CommandText of 'command' is built at run time ('"DELETE FROM dbo.Orders_" + tableSuffix + " WHERE Status = 3"'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)') | src/SampleShop.Data/Ado/OrderAdminCommands.cs:39 |
| Links | Warning | LINK001 | EF Core FromSqlRaw SQL is built at run time ('"SELECT * FROM dbo.Customers ORDER BY " + orderBy'); no link recorded. (in 'src/SampleShop.Data/SampleShop.Data.csproj\|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)') | src/SampleShop.Data/Ef/CatalogRepository.cs:35 |
