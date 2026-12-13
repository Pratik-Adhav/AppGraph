# SampleShop — Expected Project Inventory

Ground truth for Layer 1 (discovery). Tests must assert these values exactly.
If the fixture changes, update this file in the same change.

Conventions:
- Paths are relative to `fixtures/SampleShop/`, with `/` as the separator.
- "Project references" and "Package references" list only **direct** references declared in
  the project file. Transitive ones are listed separately under *Transitive (not declared)*.
- Lists are sorted ordinally (case-sensitive) by name.

## Solution

| Property      | Value                                              |
|---------------|----------------------------------------------------|
| Files         | `SampleShop.sln` (classic) and `SampleShop.slnx` (XML) |
| Project count | 5                                                  |

Both solution files list the same 5 projects and must produce **identical** project inventories
(same IDs, same everything). Because the folder has two solution files, build with an explicit
file: `dotnet build SampleShop.sln`.

## Projects

Project ID = project file path relative to the solution directory, `/`-separated, on-disk casing
(that is the Path column below). Two scans of unchanged input must produce identical IDs.

| Name                | Path                                                | SDK                       | Kind           | Target framework(s) | OutputType |
|---------------------|-----------------------------------------------------|---------------------------|----------------|---------------------|------------|
| SampleShop.Api      | `src/SampleShop.Api/SampleShop.Api.csproj`           | `Microsoft.NET.Sdk.Web`   | WebApi         | `net9.0`            | Exe        |
| SampleShop.Data     | `src/SampleShop.Data/SampleShop.Data.csproj`         | `Microsoft.NET.Sdk`       | ClassLibrary   | `net9.0`            | Library    |
| SampleShop.Services | `src/SampleShop.Services/SampleShop.Services.csproj` | `Microsoft.NET.Sdk`       | ClassLibrary   | `net9.0`            | Library    |
| SampleShop.Shared   | `src/SampleShop.Shared/SampleShop.Shared.csproj`     | `Microsoft.NET.Sdk`       | ClassLibrary   | `net8.0`, `net9.0`  | Library    |
| SampleShop.Tests    | `tests/SampleShop.Tests/SampleShop.Tests.csproj`     | `Microsoft.NET.Sdk`       | Test           | `net9.0`            | Exe ¹      |

¹ `Microsoft.NET.Test.Sdk` sets `OutputType=Exe` for test projects on .NET Core. The csproj does
not declare it; it is only visible from an evaluated project. `IsTestProject=true` is declared.

Notes:
- SampleShop.Shared declares `<TargetFrameworks>` (plural); every other project declares
  `<TargetFramework>` (singular). Both forms must produce the same inventory shape (a TFM list).
- SampleShop.Api does not declare `OutputType`. Sdk.Web defaults it to `Exe`.

## Project references (direct)

| From                | To                    |
|---------------------|-----------------------|
| SampleShop.Api      | SampleShop.Services   |
| SampleShop.Services | SampleShop.Data       |
| SampleShop.Tests    | SampleShop.Services   |

SampleShop.Data and SampleShop.Shared have no project references.
No project references SampleShop.Shared (it is a standalone library for now).

Total direct project-reference edges: **3**

### Transitive (not declared)
| From             | To (via)                                     |
|------------------|----------------------------------------------|
| SampleShop.Api   | SampleShop.Data (via SampleShop.Services)    |
| SampleShop.Tests | SampleShop.Data (via SampleShop.Services)    |

## Kind (Layer 1 rules)

| Project             | Kind         | Rule that fired                               |
|---------------------|--------------|-----------------------------------------------|
| SampleShop.Api      | WebApi       | `Microsoft.NET.Sdk.Web` with `OutputType=Exe` |
| SampleShop.Data     | ClassLibrary | `OutputType=Library`                          |
| SampleShop.Services | ClassLibrary | `OutputType=Library`                          |
| SampleShop.Shared   | ClassLibrary | `OutputType=Library`                          |
| SampleShop.Tests    | Test         | `IsTestProject=true`                          |

## Source documents

User-authored C# documents that Roslyn (MSBuildWorkspace) sees, distinct across TFMs. Excluded:
generated files under `obj/` (GlobalUsings.g.cs, AssemblyInfo.cs, AssemblyAttributes.cs) and files
injected from NuGet packages.

| Project             | Count | Files |
|---------------------|-------|-------|
| SampleShop.Api      | 5     | Program.cs, Controllers/OrdersController.cs, Controllers/ProductsController.cs, Controllers/StatusController.cs, Endpoints/HealthEndpoints.cs |
| SampleShop.Data     | 18    | Entities/Order.cs, Entities/Order.Rules.cs, Entities/OrderStatus.cs, Entities/Product.cs, IDbConnectionFactory.cs, SqlConnectionFactory.cs, IRepository.cs, RepositoryBase.cs, IProductRepository.cs, ProductRepository.cs, IOrderRepository.cs, OrderRepository.cs, Ado/OrderAdminCommands.cs, Ef/Category.cs, Ef/Customer.cs, Ef/OrderAuditEntry.cs, Ef/SampleShopDbContext.cs, Ef/CatalogRepository.cs |
| SampleShop.Services | 7     | IPricingService.cs, PricingService.cs, IProductService.cs, ProductService.cs, IOrderService.cs, OrderService.cs, ProductNotFoundException.cs |
| SampleShop.Shared   | 3     | Money.cs, PagedResult.cs, TextNormalizer.cs (same 3 files in net8.0 and net9.0, counted once) |
| SampleShop.Tests    | 1     | PricingServiceTests.cs (Microsoft.NET.Test.Sdk's injected `Microsoft.NET.Test.Sdk.Program.cs` is excluded) |

Total: **34**

## Diagnostics

After `dotnet restore SampleShop.sln`, discovery produces **no diagnostics** and **no skipped projects**.

## Package references (direct)

Each reference applies to all of its project's TFMs.

| Project             | Package                      | Version  |
|---------------------|------------------------------|----------|
| SampleShop.Api      | Microsoft.AspNetCore.OpenApi | 9.0.10   |
| SampleShop.Data     | Dapper                      | 2.1.66   |
| SampleShop.Data     | Microsoft.Data.SqlClient    | 6.0.2    |
| SampleShop.Data     | Microsoft.EntityFrameworkCore.SqlServer | 9.0.22 |
| SampleShop.Tests    | Microsoft.NET.Test.Sdk      | 17.14.1  |
| SampleShop.Tests    | xunit                       | 2.9.3    |
| SampleShop.Tests    | xunit.runner.visualstudio   | 3.1.4    |

SampleShop.Services and SampleShop.Shared have no package references.
For SampleShop.Shared, that holds for both TFMs.

Total direct package references: **7**

## Framework references (implicit, not reported by Layer 1)

| Project        | Framework reference       | Source                                 |
|----------------|---------------------------|----------------------------------------|
| SampleShop.Api | Microsoft.AspNetCore.App  | Implicit from `Microsoft.NET.Sdk.Web`  |

All projects also implicitly reference `Microsoft.NETCore.App`. Discovery need not report it.

## Build environment facts

- No `Directory.Build.props` content: the fixture's `Directory.Build.props` is an intentionally
  empty `<Project />` that stops MSBuild from inheriting AppGraph's root props.
- No `Directory.Packages.props` (no central package management).
- No `global.json` in the fixture.
- Every project sets `Nullable=enable` and `ImplicitUsings=enable`.

## Types (Layer 2a)

Asserted by `tests/AppGraph.Tests/CodeAnalysis/SampleShopTypeTests.cs`.

**Type ID** = `{ProjectId}|{MetadataName}`. MetadataName is the CLR metadata name of the generic
*definition* (`Type.FullName` style): `Namespace.Name`, generic arity as `` `N ``, nested types joined
with `+`, and no namespace prefix for the global namespace. Every ID resolves back to its symbol via
`Compilation.GetTypeByMetadataName(MetadataName)`, and a test checks this for every type in every TFM.
Below, `Api|`, `Data|` and so on abbreviate the full project IDs.

Flags: P = partial, A = abstract, S = sealed, T = static, I = implicitly declared. Lines are 1-based, start-end of
the declaration.

| ID | Kind | Access | Flags | Type params | TFMs | Locations |
|----|------|--------|-------|-------------|------|-----------|
| `Api\|Program` | Class | Internal | I | | net9.0 | Program.cs:1-36 (top-level statements) |
| `Api\|SampleShop.Api.Controllers.OrdersController` | Class | Public | S | | net9.0 | Controllers/OrdersController.cs:7-28 |
| `Api\|SampleShop.Api.Controllers.PlaceOrderRequest` | Record | Public | S | | net9.0 | Controllers/OrdersController.cs:30-30 |
| `Api\|SampleShop.Api.Controllers.ProductsController` | Class | Public | S | | net9.0 | Controllers/ProductsController.cs:7-25 |
| `Api\|SampleShop.Api.Controllers.StatusController` | Class | Public | S | | net9.0 | Controllers/StatusController.cs:6-12 |
| `Api\|SampleShop.Api.Endpoints.HealthEndpoints` | Class | Public | T (static) | | net9.0 | Endpoints/HealthEndpoints.cs:3-6 |
| `Data\|SampleShop.Data.Ado.OrderAdminCommands` | Class | Public | S | | net9.0 | Ado/OrderAdminCommands.cs:6-41 |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | Class | Public | S | | net9.0 | Ef/CatalogRepository.cs:5-36 |
| `Data\|SampleShop.Data.Ef.Category` | Class | Public | S | | net9.0 | Ef/Category.cs:4-8 |
| `Data\|SampleShop.Data.Ef.Customer` | Class | Public | S | | net9.0 | Ef/Customer.cs:6-14 |
| `Data\|SampleShop.Data.Ef.OrderAuditEntry` | Class | Public | S | | net9.0 | Ef/OrderAuditEntry.cs:4-10 |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | Class | Public | S | | net9.0 | Ef/SampleShopDbContext.cs:5-25 |
| `Data\|SampleShop.Data.Entities.Order` | Class | Public | P S | | net9.0 | Entities/Order.Rules.cs:3-6, Entities/Order.cs:3-10 |
| `Data\|SampleShop.Data.Entities.OrderStatus` | Enum | Public | | | net9.0 | Entities/OrderStatus.cs:3-9 |
| `Data\|SampleShop.Data.Entities.Product` | Class | Public | S | | net9.0 | Entities/Product.cs:3-9 |
| `Data\|SampleShop.Data.IDbConnectionFactory` | Interface | Public | | | net9.0 | IDbConnectionFactory.cs:5-8 |
| `Data\|SampleShop.Data.IOrderRepository` | Interface | Public | | | net9.0 | IOrderRepository.cs:5-8 |
| `Data\|SampleShop.Data.IProductRepository` | Interface | Public | | | net9.0 | IProductRepository.cs:5-8 |
| `Data\|SampleShop.Data.IRepository`2` | Interface | Public | | TEntity, TKey | net9.0 | IRepository.cs:3-7 |
| `Data\|SampleShop.Data.OrderRepository` | Class | Public | S | | net9.0 | OrderRepository.cs:7-29 |
| `Data\|SampleShop.Data.ProductRepository` | Class | Public | S | | net9.0 | ProductRepository.cs:7-48 |
| `Data\|SampleShop.Data.RepositoryBase` | Class | Public | A | | net9.0 | RepositoryBase.cs:3-8 |
| `Data\|SampleShop.Data.SqlConnectionFactory` | Class | Public | S | | net9.0 | SqlConnectionFactory.cs:6-13 |
| `Services\|SampleShop.Services.IOrderService` | Interface | Public | | | net9.0 | IOrderService.cs:5-9 |
| `Services\|SampleShop.Services.IPricingService` | Interface | Public | | | net9.0 | IPricingService.cs:3-6 |
| `Services\|SampleShop.Services.IProductService` | Interface | Public | | | net9.0 | IProductService.cs:5-9 |
| `Services\|SampleShop.Services.OrderService` | Class | Public | S | | net9.0 | OrderService.cs:6-32 |
| `Services\|SampleShop.Services.PricingService` | Class | Public | S | | net9.0 | PricingService.cs:5-27 |
| `Services\|SampleShop.Services.PricingService+PriceBreak` | RecordStruct | Private | | | net9.0 | PricingService.cs:26-26 (nested in PricingService) |
| `Services\|SampleShop.Services.ProductNotFoundException` | Class | Public | S | | net9.0 | ProductNotFoundException.cs:3-10 |
| `Services\|SampleShop.Services.ProductService` | Class | Public | S | | net9.0 | ProductService.cs:6-15 |
| `Shared\|SampleShop.Shared.Money` | RecordStruct | Public | | | net8.0, net9.0 | Money.cs:3-15 |
| `Shared\|SampleShop.Shared.TextNormalizer` | Class | Public | T (static) | | net8.0, net9.0 | TextNormalizer.cs:4-11 (mutual recursion Normalize ↔ Collapse: a call cycle) |
| `Shared\|SampleShop.Shared.PagedResult`1` | Record | Public | S | T | net8.0, net9.0 | PagedResult.cs:3-3 |
| `Tests\|SampleShop.Tests.PricingServiceTests` | Class | Public | | | net9.0 | PricingServiceTests.cs:6-21 |

Total: **35** types (23 Class, 2 Record, 7 Interface, 2 RecordStruct, 1 Enum).

Notes:
- `Program` is the type the compiler synthesizes for top-level statements. Roslyn reports
  `IsImplicitlyDeclared = false` for it; AppGraph flags it because its declaration is the compilation unit.
- Struct and enum types are implicitly sealed and are not flagged S; interfaces are not flagged A.

### Namespaces (top-level types directly inside; nested types not counted)

| Project  | Namespace                  | Types |
|----------|----------------------------|-------|
| Api      | `<global>`                 | 1     |
| Api      | SampleShop.Api.Controllers | 4     |
| Api      | SampleShop.Api.Endpoints   | 1     |
| Data     | SampleShop.Data            | 8     |
| Data     | SampleShop.Data.Ado        | 1     |
| Data     | SampleShop.Data.Ef         | 5     |
| Data     | SampleShop.Data.Entities   | 3     |
| Services | SampleShop.Services        | 7     |
| Shared   | SampleShop.Shared          | 3     |
| Tests    | SampleShop.Tests           | 1     |

### In-solution inheritance edges (10)

| From | Kind | To (definition ID) | As written |
|------|------|--------------------|------------|
| Data.IOrderRepository | Interface | `Data\|SampleShop.Data.IRepository`2` | `IRepository<Order, int>` |
| Data.IProductRepository | Interface | `Data\|SampleShop.Data.IRepository`2` | `IRepository<Product, int>` |
| Data.OrderRepository | BaseType | `Data\|SampleShop.Data.RepositoryBase` | |
| Data.OrderRepository | Interface | `Data\|SampleShop.Data.IOrderRepository` | |
| Data.ProductRepository | BaseType | `Data\|SampleShop.Data.RepositoryBase` | |
| Data.ProductRepository | Interface | `Data\|SampleShop.Data.IProductRepository` | |
| Data.SqlConnectionFactory | Interface | `Data\|SampleShop.Data.IDbConnectionFactory` | |
| Services.OrderService | Interface | `Services\|SampleShop.Services.IOrderService` | |
| Services.PricingService | Interface | `Services\|SampleShop.Services.IPricingService` | |
| Services.ProductService | Interface | `Services\|SampleShop.Services.IProductService` | |

All edges apply to net9.0. Implicit bases (`System.Object`, `System.ValueType`, `System.Enum`) are not recorded.

### External references (9)

| From | Kind | Target metadata name | Assembly | TFMs |
|------|------|----------------------|----------|------|
| Api.OrdersController | BaseType | Microsoft.AspNetCore.Mvc.ControllerBase | Microsoft.AspNetCore.Mvc.Core | net9.0 |
| Api.PlaceOrderRequest | Interface | System.IEquatable`1 | System.Runtime | net9.0 |
| Api.ProductsController | BaseType | Microsoft.AspNetCore.Mvc.ControllerBase | Microsoft.AspNetCore.Mvc.Core | net9.0 |
| Api.StatusController | BaseType | Microsoft.AspNetCore.Mvc.Controller | Microsoft.AspNetCore.Mvc.ViewFeatures | net9.0 |
| Data.Ef.SampleShopDbContext | BaseType | Microsoft.EntityFrameworkCore.DbContext | Microsoft.EntityFrameworkCore | net9.0 |
| Services.PricingService+PriceBreak | Interface | System.IEquatable`1 | System.Runtime | net9.0 |
| Services.ProductNotFoundException | BaseType | System.Exception | System.Runtime | net9.0 |
| Shared.Money | Interface | System.IEquatable`1 | System.Runtime | net8.0, net9.0 |
| Shared.PagedResult`1 | Interface | System.IEquatable`1 | System.Runtime | net8.0, net9.0 |

`IEquatable<T>` on records and record structs is added by the compiler, not written in source. It is
reported because the semantic model says the type implements it. Assembly names are the reference
assemblies the compiler resolved against (`System.Runtime`, not `System.Private.CoreLib`).

### Excluded generated types (1)

| ID | Reason | Detail |
|----|--------|--------|
| `Tests\|AutoGeneratedProgram` | NonSourceRoot | Microsoft.NET.Test.Sdk.Program.cs (outside the solution directory) |

### Diagnostics

None.

## Members (Layer 2b)

Asserted by `tests/AppGraph.Tests/CodeAnalysis/SampleShopMemberTests.cs`.

**Member ID** = `{ProjectId}|{documentation-comment ID}` (Roslyn `GetDocumentationCommentId()`). That ID
encodes every parameter type (so overloads differ), `@` for ref/out/in, ``` ``N ``` arity for generic methods,
and `` `N ``/` ``N ` for type and method type parameters. A local function's ID is
`{ContainingMemberId}::{Name}({parameter types})`. Below, the ID column shows the documentation ID
without the project prefix.

Included: methods, constructors (including record primary constructors), properties (including record
positional properties), and local functions. Excluded: compiler-synthesized members with no source
(implicit default constructors; record Equals/GetHashCode/ToString/PrintMembers/Deconstruct/`<Clone>$`/
operators/copy constructor/EqualityContract), property accessors (folded into their property), fields,
enum members and events.

Flags: S = static, A = async, a = abstract, o = override, I = implicitly declared. Accessors: get/set/init
with their accessibility. Lines are relative to the project folder.

Totals: Api 14, Data 53, Services 19, Shared 13, Tests 3 = **102** (49 methods, 16 constructors, 36 properties, 1 local function).

### `Api\|Program`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:Program.{Main}$(System.String[])` | Method | Private | SI | void |  |  | Program.cs:1-36 |

### `Api\|SampleShop.Api.Controllers.OrdersController`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Api.Controllers.OrdersController.#ctor(SampleShop.Services.IOrderService)` | Constructor | Public |  |  |  |  | Controllers/OrdersController.cs:13-13 |
| `M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32)` | Method | Public | A | System.Threading.Tasks.Task&lt;Microsoft.AspNetCore.Mvc.ActionResult&lt;SampleShop.Data.Entities.Order&gt;&gt; |  |  | Controllers/OrdersController.cs:15-20 |
| `M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | Method | Public | A | System.Threading.Tasks.Task&lt;Microsoft.AspNetCore.Mvc.ActionResult&lt;int&gt;&gt; |  |  | Controllers/OrdersController.cs:22-27 |

### `Api\|SampleShop.Api.Controllers.PlaceOrderRequest`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Api.Controllers.PlaceOrderRequest.#ctor(System.Int32,System.Int32,System.Int32)` | Constructor | Public |  |  |  |  | Controllers/OrdersController.cs:30-30 |
| `P:SampleShop.Api.Controllers.PlaceOrderRequest.CustomerId` | Property | Public |  | int | get:Public init:Public |  | Controllers/OrdersController.cs:30-30 |
| `P:SampleShop.Api.Controllers.PlaceOrderRequest.ProductId` | Property | Public |  | int | get:Public init:Public |  | Controllers/OrdersController.cs:30-30 |
| `P:SampleShop.Api.Controllers.PlaceOrderRequest.Quantity` | Property | Public |  | int | get:Public init:Public |  | Controllers/OrdersController.cs:30-30 |

### `Api\|SampleShop.Api.Controllers.ProductsController`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Api.Controllers.ProductsController.#ctor(SampleShop.Services.IProductService)` | Constructor | Public |  |  |  |  | Controllers/ProductsController.cs:13-13 |
| `M:SampleShop.Api.Controllers.ProductsController.GetAll` | Method | Public | A | System.Threading.Tasks.Task&lt;Microsoft.AspNetCore.Mvc.ActionResult&lt;System.Collections.Generic.IReadOnlyList&lt;SampleShop.Data.Entities.Product&gt;&gt;&gt; |  |  | Controllers/ProductsController.cs:15-17 |
| `M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32)` | Method | Public | A | System.Threading.Tasks.Task&lt;Microsoft.AspNetCore.Mvc.ActionResult&lt;SampleShop.Data.Entities.Product&gt;&gt; |  |  | Controllers/ProductsController.cs:19-24 |

### `Api\|SampleShop.Api.Controllers.StatusController`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Api.Controllers.StatusController.Index` | Method | Public |  | Microsoft.AspNetCore.Mvc.IActionResult |  |  | Controllers/StatusController.cs:8-8 |
| `M:SampleShop.Api.Controllers.StatusController.Version` | Method | Public |  | Microsoft.AspNetCore.Mvc.IActionResult |  |  | Controllers/StatusController.cs:10-11 |

### `Api\|SampleShop.Api.Endpoints.HealthEndpoints`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth` | Method | Public | S | Microsoft.AspNetCore.Http.IResult |  |  | Endpoints/HealthEndpoints.cs:5-5 |

### `Data\|SampleShop.Data.Ado.OrderAdminCommands`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.Ado.OrderAdminCommands.#ctor(System.String)` | Constructor | Public |  |  |  |  | Ado/OrderAdminCommands.cs:12-12 |
| `M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | Method | Public | A | System.Threading.Tasks.Task |  |  | Ado/OrderAdminCommands.cs:14-21 |
| `M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | Method | Public | A | System.Threading.Tasks.Task&lt;int&gt; |  |  | Ado/OrderAdminCommands.cs:23-31 |
| `M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)` | Method | Public | A | System.Threading.Tasks.Task&lt;int&gt; |  |  | Ado/OrderAdminCommands.cs:34-40 |

### `Data\|SampleShop.Data.Ef.CatalogRepository`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.Ef.CatalogRepository.#ctor(SampleShop.Data.Ef.SampleShopDbContext)` | Constructor | Public |  |  |  |  | Ef/CatalogRepository.cs:9-9 |
| `M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String)` | Method | Public | A | System.Threading.Tasks.Task |  |  | Ef/CatalogRepository.cs:14-18 |
| `M:SampleShop.Data.Ef.CatalogRepository.DeleteCustomerAsync(System.Int32)` | Method | Public |  | System.Threading.Tasks.Task&lt;int&gt; |  |  | Ef/CatalogRepository.cs:30-31 |
| `M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32)` | Method | Public |  | System.Threading.Tasks.Task&lt;System.Collections.Generic.List&lt;SampleShop.Data.Ef.OrderAuditEntry&gt;&gt; |  |  | Ef/CatalogRepository.cs:25-28 |
| `M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync` | Method | Public |  | System.Threading.Tasks.Task&lt;System.Collections.Generic.List&lt;SampleShop.Data.Ef.Category&gt;&gt; |  |  | Ef/CatalogRepository.cs:11-12 |
| `M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String)` | Method | Public |  | System.Threading.Tasks.Task&lt;int&gt; |  |  | Ef/CatalogRepository.cs:20-23 |
| `M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)` | Method | Public |  | System.Threading.Tasks.Task&lt;System.Collections.Generic.List&lt;SampleShop.Data.Ef.Customer&gt;&gt; |  |  | Ef/CatalogRepository.cs:34-35 |

### `Data\|SampleShop.Data.Ef.Category`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `P:SampleShop.Data.Ef.Category.CategoryId` | Property | Public |  | int | get:Public set:Public |  | Ef/Category.cs:6-6 |
| `P:SampleShop.Data.Ef.Category.Name` | Property | Public |  | string | get:Public set:Public |  | Ef/Category.cs:7-7 |

### `Data\|SampleShop.Data.Ef.Customer`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `P:SampleShop.Data.Ef.Customer.CreatedAtUtc` | Property | Public |  | System.DateTime | get:Public set:Public |  | Ef/Customer.cs:13-13 |
| `P:SampleShop.Data.Ef.Customer.CustomerId` | Property | Public |  | int | get:Public set:Public |  | Ef/Customer.cs:9-9 |
| `P:SampleShop.Data.Ef.Customer.Email` | Property | Public |  | string | get:Public set:Public |  | Ef/Customer.cs:10-10 |
| `P:SampleShop.Data.Ef.Customer.FullName` | Property | Public |  | string | get:Public set:Public |  | Ef/Customer.cs:11-11 |
| `P:SampleShop.Data.Ef.Customer.Phone` | Property | Public |  | string? | get:Public set:Public |  | Ef/Customer.cs:12-12 |

### `Data\|SampleShop.Data.Ef.OrderAuditEntry`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `P:SampleShop.Data.Ef.OrderAuditEntry.Action` | Property | Public |  | string | get:Public set:Public |  | Ef/OrderAuditEntry.cs:8-8 |
| `P:SampleShop.Data.Ef.OrderAuditEntry.AuditId` | Property | Public |  | long | get:Public set:Public |  | Ef/OrderAuditEntry.cs:6-6 |
| `P:SampleShop.Data.Ef.OrderAuditEntry.ChangedAtUtc` | Property | Public |  | System.DateTime | get:Public set:Public |  | Ef/OrderAuditEntry.cs:9-9 |
| `P:SampleShop.Data.Ef.OrderAuditEntry.OrderId` | Property | Public |  | int | get:Public set:Public |  | Ef/OrderAuditEntry.cs:7-7 |

### `Data\|SampleShop.Data.Ef.SampleShopDbContext`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.Ef.SampleShopDbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions{SampleShop.Data.Ef.SampleShopDbContext})` | Constructor | Public |  |  |  |  | Ef/SampleShopDbContext.cs:7-9 |
| `M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)` | Method | Protected | o | void |  | overrides M:Microsoft.EntityFrameworkCore.DbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) @Microsoft.EntityFrameworkCore | Ef/SampleShopDbContext.cs:17-24 |
| `P:SampleShop.Data.Ef.SampleShopDbContext.AuditEntries` | Property | Public |  | Microsoft.EntityFrameworkCore.DbSet&lt;SampleShop.Data.Ef.OrderAuditEntry&gt; | get:Public set:Public |  | Ef/SampleShopDbContext.cs:15-15 |
| `P:SampleShop.Data.Ef.SampleShopDbContext.Categories` | Property | Public |  | Microsoft.EntityFrameworkCore.DbSet&lt;SampleShop.Data.Ef.Category&gt; | get:Public set:Public |  | Ef/SampleShopDbContext.cs:11-11 |
| `P:SampleShop.Data.Ef.SampleShopDbContext.People` | Property | Public |  | Microsoft.EntityFrameworkCore.DbSet&lt;SampleShop.Data.Ef.Customer&gt; | get:Public set:Public |  | Ef/SampleShopDbContext.cs:13-13 |

### `Data\|SampleShop.Data.Entities.Order`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.Entities.Order.CanBeCancelled` | Method | Public |  | bool |  |  | Entities/Order.Rules.cs:5-5 |
| `P:SampleShop.Data.Entities.Order.CreatedAtUtc` | Property | Public |  | System.DateTime | get:Public set:Public |  | Entities/Order.cs:7-7 |
| `P:SampleShop.Data.Entities.Order.CustomerId` | Property | Public |  | int | get:Public set:Public |  | Entities/Order.cs:6-6 |
| `P:SampleShop.Data.Entities.Order.OrderId` | Property | Public |  | int | get:Public set:Public |  | Entities/Order.cs:5-5 |
| `P:SampleShop.Data.Entities.Order.Status` | Property | Public |  | SampleShop.Data.Entities.OrderStatus | get:Public set:Public |  | Entities/Order.cs:9-9 |
| `P:SampleShop.Data.Entities.Order.Total` | Property | Public |  | decimal | get:Public set:Public |  | Entities/Order.cs:8-8 |

### `Data\|SampleShop.Data.Entities.Product`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `P:SampleShop.Data.Entities.Product.Name` | Property | Public |  | string | get:Public set:Public |  | Entities/Product.cs:6-6 |
| `P:SampleShop.Data.Entities.Product.ProductId` | Property | Public |  | int | get:Public set:Public |  | Entities/Product.cs:5-5 |
| `P:SampleShop.Data.Entities.Product.StockQuantity` | Property | Public |  | int | get:Public set:Public |  | Entities/Product.cs:8-8 |
| `P:SampleShop.Data.Entities.Product.UnitPrice` | Property | Public |  | decimal | get:Public set:Public |  | Entities/Product.cs:7-7 |

### `Data\|SampleShop.Data.IDbConnectionFactory`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.IDbConnectionFactory.Create` | Method | Public | a | System.Data.IDbConnection |  |  | IDbConnectionFactory.cs:7-7 |

### `Data\|SampleShop.Data.IOrderRepository`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | Method | Public | a | System.Threading.Tasks.Task&lt;int&gt; |  |  | IOrderRepository.cs:7-7 |

### `Data\|SampleShop.Data.IProductRepository`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.IProductRepository.GetAllAsync` | Method | Public | a | System.Threading.Tasks.Task&lt;System.Collections.Generic.IReadOnlyList&lt;SampleShop.Data.Entities.Product&gt;&gt; |  |  | IProductRepository.cs:7-7 |

### `Data\|SampleShop.Data.IRepository`2`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.IRepository`2.GetByIdAsync(`1)` | Method | Public | a | System.Threading.Tasks.Task&lt;TEntity?&gt; |  |  | IRepository.cs:6-6 |

### `Data\|SampleShop.Data.OrderRepository`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.OrderRepository.#ctor(SampleShop.Data.IDbConnectionFactory)` | Constructor | Public |  |  |  |  | OrderRepository.cs:9-11 |
| `M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | Method | Public | A | System.Threading.Tasks.Task&lt;int&gt; |  | implements M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) | OrderRepository.cs:21-28 |
| `M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32)` | Method | Public | A | System.Threading.Tasks.Task&lt;SampleShop.Data.Entities.Order?&gt; |  | implements M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | OrderRepository.cs:13-19 |

### `Data\|SampleShop.Data.ProductRepository`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.ProductRepository.#ctor(SampleShop.Data.IDbConnectionFactory)` | Constructor | Public |  |  |  |  | ProductRepository.cs:13-15 |
| `M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32)` | Method | Public | A | System.Threading.Tasks.Task&lt;int&gt; |  |  | ProductRepository.cs:33-37 |
| `M:SampleShop.Data.ProductRepository.GetAllAsync` | Method | Public | A | System.Threading.Tasks.Task&lt;System.Collections.Generic.IReadOnlyList&lt;SampleShop.Data.Entities.Product&gt;&gt; |  | implements M:SampleShop.Data.IProductRepository.GetAllAsync | ProductRepository.cs:17-23 |
| `M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)` | Method | Public | A | System.Threading.Tasks.Task&lt;SampleShop.Data.Entities.Product?&gt; |  | implements M:SampleShop.Data.IRepository`2.GetByIdAsync(`1) | ProductRepository.cs:25-31 |
| `M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean)` | Method | Public | A | System.Threading.Tasks.Task&lt;System.Collections.Generic.IReadOnlyList&lt;SampleShop.Data.Entities.Product&gt;&gt; |  |  | ProductRepository.cs:39-47 |

### `Data\|SampleShop.Data.RepositoryBase`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory)` | Constructor | Protected |  |  |  |  | RepositoryBase.cs:5-5 |
| `P:SampleShop.Data.RepositoryBase.Connections` | Property | Protected |  | SampleShop.Data.IDbConnectionFactory | get:Protected |  | RepositoryBase.cs:7-7 |

### `Data\|SampleShop.Data.SqlConnectionFactory`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Data.SqlConnectionFactory.#ctor(System.String)` | Constructor | Public |  |  |  |  | SqlConnectionFactory.cs:10-10 |
| `M:SampleShop.Data.SqlConnectionFactory.Create` | Method | Public |  | System.Data.IDbConnection |  | implements M:SampleShop.Data.IDbConnectionFactory.Create | SqlConnectionFactory.cs:12-12 |

### `Services\|SampleShop.Services.IOrderService`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32)` | Method | Public | a | System.Threading.Tasks.Task&lt;SampleShop.Data.Entities.Order?&gt; |  |  | IOrderService.cs:7-7 |
| `M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | Method | Public | a | System.Threading.Tasks.Task&lt;int&gt; |  |  | IOrderService.cs:8-8 |

### `Services\|SampleShop.Services.IPricingService`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32)` | Method | Public | a | decimal |  |  | IPricingService.cs:5-5 |

### `Services\|SampleShop.Services.IProductService`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.IProductService.GetProductAsync(System.Int32)` | Method | Public | a | System.Threading.Tasks.Task&lt;SampleShop.Data.Entities.Product?&gt; |  |  | IProductService.cs:8-8 |
| `M:SampleShop.Services.IProductService.GetProductsAsync` | Method | Public | a | System.Threading.Tasks.Task&lt;System.Collections.Generic.IReadOnlyList&lt;SampleShop.Data.Entities.Product&gt;&gt; |  |  | IProductService.cs:7-7 |

### `Services\|SampleShop.Services.OrderService`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService)` | Constructor | Public |  |  |  |  | OrderService.cs:12-17 |
| `M:SampleShop.Services.OrderService.GetOrderAsync(System.Int32)` | Method | Public |  | System.Threading.Tasks.Task&lt;SampleShop.Data.Entities.Order?&gt; |  | implements M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32) | OrderService.cs:19-19 |
| `M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | Method | Public | A | System.Threading.Tasks.Task&lt;int&gt; |  | implements M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32) | OrderService.cs:21-31 |

### `Services\|SampleShop.Services.PricingService`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.PricingService.CalculateTotal(SampleShop.Data.Entities.Product,System.Int32)` | Method | Public |  | decimal |  |  | PricingService.cs:24-24 |
| `M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | Method | Public |  | decimal |  | implements M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32) | PricingService.cs:12-22 |
| `…::ApplyDiscount(decimal,decimal) (in M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32))` | LocalFunction | NotApplicable | S | decimal |  |  | PricingService.cs:21-21 |

### `Services\|SampleShop.Services.PricingService+PriceBreak`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.PricingService.PriceBreak.#ctor(System.Int32,System.Decimal)` | Constructor | Public |  |  |  |  | PricingService.cs:26-26 |
| `P:SampleShop.Services.PricingService.PriceBreak.Discount` | Property | Public |  | decimal | get:Public init:Public |  | PricingService.cs:26-26 |
| `P:SampleShop.Services.PricingService.PriceBreak.MinQuantity` | Property | Public |  | int | get:Public init:Public |  | PricingService.cs:26-26 |

### `Services\|SampleShop.Services.ProductNotFoundException`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32)` | Constructor | Public |  |  |  |  | ProductNotFoundException.cs:5-7 |
| `P:SampleShop.Services.ProductNotFoundException.ProductId` | Property | Public |  | int | get:Public |  | ProductNotFoundException.cs:9-9 |

### `Services\|SampleShop.Services.ProductService`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Services.ProductService.#ctor(SampleShop.Data.IProductRepository)` | Constructor | Public |  |  |  |  | ProductService.cs:10-10 |
| `M:SampleShop.Services.ProductService.GetProductAsync(System.Int32)` | Method | Public |  | System.Threading.Tasks.Task&lt;SampleShop.Data.Entities.Product?&gt; |  | implements M:SampleShop.Services.IProductService.GetProductAsync(System.Int32) | ProductService.cs:14-14 |
| `M:SampleShop.Services.ProductService.GetProductsAsync` | Method | Public |  | System.Threading.Tasks.Task&lt;System.Collections.Generic.IReadOnlyList&lt;SampleShop.Data.Entities.Product&gt;&gt; |  | implements M:SampleShop.Services.IProductService.GetProductsAsync | ProductService.cs:12-12 |

### `Shared\|SampleShop.Shared.Money`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Shared.Money.#ctor(System.Decimal,System.String)` | Constructor | Public |  |  |  |  | Money.cs:3-3 |
| `M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money)` | Method | Public |  | SampleShop.Shared.Money |  |  | Money.cs:7-12 |
| `M:SampleShop.Shared.Money.ToString` | Method | Public | o | string |  | overrides M:System.ValueType.ToString @System.Runtime | Money.cs:14-14 |
| `M:SampleShop.Shared.Money.Zero(System.String)` | Method | Public | S | SampleShop.Shared.Money |  |  | Money.cs:5-5 |
| `P:SampleShop.Shared.Money.Amount` | Property | Public |  | decimal | get:Public init:Public |  | Money.cs:3-3 |
| `P:SampleShop.Shared.Money.Currency` | Property | Public |  | string | get:Public init:Public |  | Money.cs:3-3 |

### `Shared\|SampleShop.Shared.PagedResult`1`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Shared.PagedResult`1.#ctor(System.Collections.Generic.IReadOnlyList{`0},System.Int32,System.Int32,System.Int32)` | Constructor | Public |  |  |  |  | PagedResult.cs:3-3 |
| `P:SampleShop.Shared.PagedResult`1.Items` | Property | Public |  | System.Collections.Generic.IReadOnlyList&lt;T&gt; | get:Public init:Public |  | PagedResult.cs:3-3 |
| `P:SampleShop.Shared.PagedResult`1.Page` | Property | Public |  | int | get:Public init:Public |  | PagedResult.cs:3-3 |
| `P:SampleShop.Shared.PagedResult`1.PageSize` | Property | Public |  | int | get:Public init:Public |  | PagedResult.cs:3-3 |
| `P:SampleShop.Shared.PagedResult`1.TotalCount` | Property | Public |  | int | get:Public init:Public |  | PagedResult.cs:3-3 |

### `Shared\|SampleShop.Shared.TextNormalizer`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Shared.TextNormalizer.Collapse(System.String)` | Method | Private | S | string |  |  | TextNormalizer.cs:9-10 |
| `M:SampleShop.Shared.TextNormalizer.Normalize(System.String)` | Method | Public | S | string |  |  | TextNormalizer.cs:6-7 |

### `Tests\|SampleShop.Tests.PricingServiceTests`

| ID | Kind | Access | Flags | Returns | Accessors | Implements / overrides | Location |
|----|------|--------|-------|---------|-----------|------------------------|----------|
| `M:SampleShop.Tests.PricingServiceTests.At_bulk_threshold_applies_discount` | Method | Public |  | void |  |  | PricingServiceTests.cs:14-16 |
| `M:SampleShop.Tests.PricingServiceTests.Below_bulk_threshold_charges_full_price` | Method | Public |  | void |  |  | PricingServiceTests.cs:10-12 |
| `M:SampleShop.Tests.PricingServiceTests.Non_positive_quantity_throws` | Method | Public |  | void |  |  | PricingServiceTests.cs:18-20 |

Notes:
- **Overloads:** `PricingService.CalculateTotal(System.Decimal,System.Int32)` and `CalculateTotal(SampleShop.Data.Entities.Product,System.Int32)`
  have distinct IDs. Only the first implements `IPricingService.CalculateTotal`.
- **Generic interfaces:** `ProductRepository.GetByIdAsync(System.Int32)` implements the generic
  definition `IRepository`2.GetByIdAsync(`1)`, not the constructed `IRepository<Product, int>`.
- **`<Main>$`** is the top-level-statements entry point. Roslyn writes its ID as `{Main}$` and cannot
  parse that back with `GetFirstSymbolForDeclarationId`; the test resolves it through `Compilation.GetEntryPoint`.
- **Interface members** without a body are abstract (Roslyn semantics).
- **Positional properties** of `record` and `readonly record struct` have `init` setters. The primary
  constructor's location is the record's parameter list.
- **Excluded members:** none.

## Relationships (Layer 2c)

Asserted by `tests/AppGraph.Tests/CodeAnalysis/SampleShopRelationshipTests.cs`. Read from Roslyn's IOperation tree,
the bound semantic form of code. `Api|`, `Data|` and so on abbreviate project IDs.

Totals: 3 DEPENDS_ON, 10 INHERITS/IMPLEMENTS, 157 CALLS (63 to solution members, 2 synthesized, 92 external), 12 interface/override links, 46 USES to solution types, 66 to external types, 10 constructor injections, 6 DI bindings, **0 diagnostics**.

Rules:
- **CALLS target the bound symbol.** Calls through an interface point at the interface member, e.g. `OrderService.GetOrderAsync` →
  `IRepository`2.GetByIdAsync(`1)`. Possible runtime targets come only from the interface/override links.
- **Attribution:** calls inside lambdas belong to the enclosing member. Calls in field/property initializers belong to the type
  (`TypeInitializer`), e.g. `PricingService` → `PriceBreak..ctor` from the static `Breaks` field.
- **Not calls:** compiler pattern calls (foreach/using/await), built-in operators (including `decimal` arithmetic), implicit `base()`
  calls, anonymous-type members (`new { productId }`) and `nameof`.
- **SynthesizedMember:** the target is a member the compiler created. The one here is `PricingService..ctor`, the implicit
  constructor called by the test's `new()`.
- **USES skips** keyword types (int, string, decimal, object, …), self-use and the base types themselves. Type arguments in base
  lists count (`IOrderRepository` uses `Order`).
- The minimal-API lambda in Program.cs is not a member, so its `pricing.CalculateTotal(...)` call belongs to `<Main>$`.
- **Receiver type:** each instance call records the static type of its receiver, e.g. `IProductRepository` for `_products.GetByIdAsync(id)`.
  Layer 5 uses it to narrow interface dispatch: a call through `IProductRepository` can reach `ProductRepository`, never `OrderRepository`.

### DEPENDS_ON

| From | To |
|------|----|
| Api | Services |
| Services | Data |
| Tests | Services |

### INHERITS / IMPLEMENTS

| From | Kind | To |
|------|------|----|
| `Data\|SampleShop.Data.IOrderRepository` | Inherits | `Data\|SampleShop.Data.IRepository`2` |
| `Data\|SampleShop.Data.IProductRepository` | Inherits | `Data\|SampleShop.Data.IRepository`2` |
| `Data\|SampleShop.Data.OrderRepository` | Implements | `Data\|SampleShop.Data.IOrderRepository` |
| `Data\|SampleShop.Data.OrderRepository` | Inherits | `Data\|SampleShop.Data.RepositoryBase` |
| `Data\|SampleShop.Data.ProductRepository` | Implements | `Data\|SampleShop.Data.IProductRepository` |
| `Data\|SampleShop.Data.ProductRepository` | Inherits | `Data\|SampleShop.Data.RepositoryBase` |
| `Data\|SampleShop.Data.SqlConnectionFactory` | Implements | `Data\|SampleShop.Data.IDbConnectionFactory` |
| `Services\|SampleShop.Services.OrderService` | Implements | `Services\|SampleShop.Services.IOrderService` |
| `Services\|SampleShop.Services.PricingService` | Implements | `Services\|SampleShop.Services.IPricingService` |
| `Services\|SampleShop.Services.ProductService` | Implements | `Services\|SampleShop.Services.IProductService` |

### DI bindings (all in `Program.<Main>$`)

| Line | Lifetime | Service | Implementation | Kind |
|------|----------|---------|----------------|------|
| 10 | Singleton | `Data\|SampleShop.Data.IDbConnectionFactory` | `Data\|SampleShop.Data.SqlConnectionFactory` | Instance |
| 11 | Scoped | `Data\|SampleShop.Data.IProductRepository` | `Data\|SampleShop.Data.ProductRepository` | Type |
| 12 | Scoped | `Data\|SampleShop.Data.IOrderRepository` | `Data\|SampleShop.Data.OrderRepository` | Type |
| 13 | Singleton | `Services\|SampleShop.Services.IPricingService` | `Services\|SampleShop.Services.PricingService` | Type |
| 14 | Scoped | `Services\|SampleShop.Services.IProductService` | `Services\|SampleShop.Services.ProductService` | Type |
| 15 | Scoped | `Services\|SampleShop.Services.IOrderService` | `Services\|SampleShop.Services.OrderService` | Type |

### Constructor injections

| Constructor | Parameter | Type |
|-------------|-----------|------|
| `Api\|M:SampleShop.Api.Controllers.OrdersController.#ctor(SampleShop.Services.IOrderService)` | orders | `Services\|SampleShop.Services.IOrderService` |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.#ctor(SampleShop.Services.IProductService)` | products | `Services\|SampleShop.Services.IProductService` |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.#ctor(SampleShop.Data.Ef.SampleShopDbContext)` | db | `Data\|SampleShop.Data.Ef.SampleShopDbContext` |
| `Data\|M:SampleShop.Data.Ef.SampleShopDbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions{SampleShop.Data.Ef.SampleShopDbContext})` | options | `Microsoft.EntityFrameworkCore.DbContextOptions`1 @Microsoft.EntityFrameworkCore` |
| `Data\|M:SampleShop.Data.OrderRepository.#ctor(SampleShop.Data.IDbConnectionFactory)` | connections | `Data\|SampleShop.Data.IDbConnectionFactory` |
| `Data\|M:SampleShop.Data.ProductRepository.#ctor(SampleShop.Data.IDbConnectionFactory)` | connections | `Data\|SampleShop.Data.IDbConnectionFactory` |
| `Services\|M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService)` | orders | `Data\|SampleShop.Data.IOrderRepository` |
| `Services\|M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService)` | pricing | `Services\|SampleShop.Services.IPricingService` |
| `Services\|M:SampleShop.Services.OrderService.#ctor(SampleShop.Data.IOrderRepository,SampleShop.Data.IProductRepository,SampleShop.Services.IPricingService)` | products | `Data\|SampleShop.Data.IProductRepository` |
| `Services\|M:SampleShop.Services.ProductService.#ctor(SampleShop.Data.IProductRepository)` | products | `Data\|SampleShop.Data.IProductRepository` |

### Interface / override links

| Base member | Implementation | Kind |
|-------------|----------------|------|
| `M:Microsoft.EntityFrameworkCore.DbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder) @Microsoft.EntityFrameworkCore` | `Data\|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)` | Override |
| `Data\|M:SampleShop.Data.IDbConnectionFactory.Create` | `Data\|M:SampleShop.Data.SqlConnectionFactory.Create` | InterfaceImplementation |
| `Data\|M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | `Data\|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | InterfaceImplementation |
| `Data\|M:SampleShop.Data.IProductRepository.GetAllAsync` | `Data\|M:SampleShop.Data.ProductRepository.GetAllAsync` | InterfaceImplementation |
| `Data\|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1)` | `Data\|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32)` | InterfaceImplementation |
| `Data\|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1)` | `Data\|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)` | InterfaceImplementation |
| `Services\|M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32)` | `Services\|M:SampleShop.Services.OrderService.GetOrderAsync(System.Int32)` | InterfaceImplementation |
| `Services\|M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | InterfaceImplementation |
| `Services\|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32)` | `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | InterfaceImplementation |
| `Services\|M:SampleShop.Services.IProductService.GetProductAsync(System.Int32)` | `Services\|M:SampleShop.Services.ProductService.GetProductAsync(System.Int32)` | InterfaceImplementation |
| `Services\|M:SampleShop.Services.IProductService.GetProductsAsync` | `Services\|M:SampleShop.Services.ProductService.GetProductsAsync` | InterfaceImplementation |
| `M:System.ValueType.ToString @System.Runtime` | `Shared\|M:SampleShop.Shared.Money.ToString` | Override |

### USES (solution types)

| From | To | Kinds |
|------|----|-------|
| `Api\|Program` | `Api\|SampleShop.Api.Endpoints.HealthEndpoints` | StaticMemberAccess |
| `Api\|Program` | `Data\|SampleShop.Data.IDbConnectionFactory` | TypeArgument |
| `Api\|Program` | `Data\|SampleShop.Data.IOrderRepository` | TypeArgument |
| `Api\|Program` | `Data\|SampleShop.Data.IProductRepository` | TypeArgument |
| `Api\|Program` | `Data\|SampleShop.Data.OrderRepository` | TypeArgument |
| `Api\|Program` | `Data\|SampleShop.Data.ProductRepository` | TypeArgument |
| `Api\|Program` | `Data\|SampleShop.Data.SqlConnectionFactory` | ObjectCreation |
| `Api\|Program` | `Services\|SampleShop.Services.IOrderService` | TypeArgument |
| `Api\|Program` | `Services\|SampleShop.Services.IPricingService` | TypeArgument |
| `Api\|Program` | `Services\|SampleShop.Services.IProductService` | TypeArgument |
| `Api\|Program` | `Services\|SampleShop.Services.OrderService` | TypeArgument |
| `Api\|Program` | `Services\|SampleShop.Services.PricingService` | TypeArgument |
| `Api\|Program` | `Services\|SampleShop.Services.ProductService` | TypeArgument |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Api\|SampleShop.Api.Controllers.PlaceOrderRequest` | Parameter |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Data\|SampleShop.Data.Entities.Order` | ReturnType, Local |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Services\|SampleShop.Services.IOrderService` | Field, ConstructorInjection |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `Data\|SampleShop.Data.Entities.Product` | ReturnType, Local |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `Services\|SampleShop.Services.IProductService` | Field, ConstructorInjection |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | `Data\|SampleShop.Data.Ef.Category` | ReturnType, ObjectCreation, TypeArgument |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | `Data\|SampleShop.Data.Ef.Customer` | ReturnType, TypeArgument |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | `Data\|SampleShop.Data.Ef.OrderAuditEntry` | ReturnType, TypeArgument |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | Field, ConstructorInjection |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | `Data\|SampleShop.Data.Ef.Category` | Property |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | `Data\|SampleShop.Data.Ef.Customer` | Property |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | `Data\|SampleShop.Data.Ef.OrderAuditEntry` | Property, TypeArgument |
| `Data\|SampleShop.Data.Entities.Order` | `Data\|SampleShop.Data.Entities.OrderStatus` | Property, StaticMemberAccess |
| `Data\|SampleShop.Data.IOrderRepository` | `Data\|SampleShop.Data.Entities.Order` | TypeArgument |
| `Data\|SampleShop.Data.IProductRepository` | `Data\|SampleShop.Data.Entities.Product` | ReturnType, TypeArgument |
| `Data\|SampleShop.Data.OrderRepository` | `Data\|SampleShop.Data.Entities.Order` | ReturnType, TypeArgument |
| `Data\|SampleShop.Data.OrderRepository` | `Data\|SampleShop.Data.IDbConnectionFactory` | ConstructorInjection |
| `Data\|SampleShop.Data.ProductRepository` | `Data\|SampleShop.Data.Entities.Product` | ReturnType, Local, TypeArgument |
| `Data\|SampleShop.Data.ProductRepository` | `Data\|SampleShop.Data.IDbConnectionFactory` | ConstructorInjection |
| `Data\|SampleShop.Data.RepositoryBase` | `Data\|SampleShop.Data.IDbConnectionFactory` | Property, ConstructorParameter |
| `Services\|SampleShop.Services.IOrderService` | `Data\|SampleShop.Data.Entities.Order` | ReturnType |
| `Services\|SampleShop.Services.IProductService` | `Data\|SampleShop.Data.Entities.Product` | ReturnType |
| `Services\|SampleShop.Services.OrderService` | `Data\|SampleShop.Data.Entities.Order` | ReturnType |
| `Services\|SampleShop.Services.OrderService` | `Data\|SampleShop.Data.Entities.Product` | Local |
| `Services\|SampleShop.Services.OrderService` | `Data\|SampleShop.Data.IOrderRepository` | Field, ConstructorInjection |
| `Services\|SampleShop.Services.OrderService` | `Data\|SampleShop.Data.IProductRepository` | Field, ConstructorInjection |
| `Services\|SampleShop.Services.OrderService` | `Services\|SampleShop.Services.IPricingService` | Field, ConstructorInjection |
| `Services\|SampleShop.Services.OrderService` | `Services\|SampleShop.Services.ProductNotFoundException` | ObjectCreation |
| `Services\|SampleShop.Services.PricingService` | `Data\|SampleShop.Data.Entities.Product` | Parameter |
| `Services\|SampleShop.Services.PricingService` | `Services\|SampleShop.Services.PricingService+PriceBreak` | Field, ObjectCreation, TypeArgument |
| `Services\|SampleShop.Services.ProductService` | `Data\|SampleShop.Data.Entities.Product` | ReturnType |
| `Services\|SampleShop.Services.ProductService` | `Data\|SampleShop.Data.IProductRepository` | Field, ConstructorInjection |
| `Tests\|SampleShop.Tests.PricingServiceTests` | `Services\|SampleShop.Services.PricingService` | Field, ObjectCreation |

### USES (external types)

| From | To | Kinds |
|------|----|-------|
| `Api\|Program` | `Microsoft.AspNetCore.Builder.WebApplication @Microsoft.AspNetCore` | Local, StaticMemberAccess |
| `Api\|Program` | `Microsoft.AspNetCore.Builder.WebApplicationBuilder @Microsoft.AspNetCore` | Local |
| `Api\|Program` | `Microsoft.AspNetCore.Routing.RouteGroupBuilder @Microsoft.AspNetCore.Routing` | Local |
| `Api\|Program` | `System.InvalidOperationException @System.Runtime` | ObjectCreation |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Microsoft.AspNetCore.Mvc.ActionResult`1 @Microsoft.AspNetCore.Mvc.Core` | ReturnType |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Microsoft.AspNetCore.Mvc.ApiControllerAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Microsoft.AspNetCore.Mvc.FromBodyAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Microsoft.AspNetCore.Mvc.HttpGetAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Microsoft.AspNetCore.Mvc.HttpPostAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `Microsoft.AspNetCore.Mvc.RouteAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.OrdersController` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `Microsoft.AspNetCore.Mvc.ActionResult`1 @Microsoft.AspNetCore.Mvc.Core` | ReturnType |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `Microsoft.AspNetCore.Mvc.ApiControllerAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `Microsoft.AspNetCore.Mvc.HttpGetAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `Microsoft.AspNetCore.Mvc.RouteAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `System.Collections.Generic.IReadOnlyList`1 @System.Runtime` | ReturnType |
| `Api\|SampleShop.Api.Controllers.ProductsController` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Api\|SampleShop.Api.Controllers.StatusController` | `Microsoft.AspNetCore.Mvc.HttpGetAttribute @Microsoft.AspNetCore.Mvc.Core` | Attribute |
| `Api\|SampleShop.Api.Controllers.StatusController` | `Microsoft.AspNetCore.Mvc.IActionResult @Microsoft.AspNetCore.Mvc.Abstractions` | ReturnType |
| `Api\|SampleShop.Api.Endpoints.HealthEndpoints` | `Microsoft.AspNetCore.Http.IResult @Microsoft.AspNetCore.Http.Abstractions` | ReturnType |
| `Api\|SampleShop.Api.Endpoints.HealthEndpoints` | `Microsoft.AspNetCore.Http.Results @Microsoft.AspNetCore.Http.Results` | StaticMemberAccess |
| `Data\|SampleShop.Data.Ado.OrderAdminCommands` | `Microsoft.Data.SqlClient.SqlCommand @Microsoft.Data.SqlClient` | Local, ObjectCreation |
| `Data\|SampleShop.Data.Ado.OrderAdminCommands` | `Microsoft.Data.SqlClient.SqlConnection @Microsoft.Data.SqlClient` | Local, ObjectCreation |
| `Data\|SampleShop.Data.Ado.OrderAdminCommands` | `System.Data.CommandType @System.Data.Common` | StaticMemberAccess |
| `Data\|SampleShop.Data.Ado.OrderAdminCommands` | `System.Threading.Tasks.Task @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.Ado.OrderAdminCommands` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | `System.Collections.Generic.List`1 @System.Collections` | ReturnType |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | `System.Threading.Tasks.Task @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.Ef.Customer` | `System.ComponentModel.DataAnnotations.Schema.TableAttribute @System.ComponentModel.Annotations` | Attribute |
| `Data\|SampleShop.Data.Ef.Customer` | `System.DateTime @System.Runtime` | Property |
| `Data\|SampleShop.Data.Ef.OrderAuditEntry` | `System.DateTime @System.Runtime` | Property |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | `Microsoft.EntityFrameworkCore.DbContextOptions`1 @Microsoft.EntityFrameworkCore` | ConstructorInjection |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | `Microsoft.EntityFrameworkCore.DbSet`1 @Microsoft.EntityFrameworkCore` | Property |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | `Microsoft.EntityFrameworkCore.ModelBuilder @Microsoft.EntityFrameworkCore` | Parameter |
| `Data\|SampleShop.Data.Entities.Order` | `System.DateTime @System.Runtime` | Property |
| `Data\|SampleShop.Data.IDbConnectionFactory` | `System.Data.IDbConnection @System.Data.Common` | ReturnType |
| `Data\|SampleShop.Data.IOrderRepository` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.IProductRepository` | `System.Collections.Generic.IReadOnlyList`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.IProductRepository` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.IRepository`2` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.OrderRepository` | `System.Data.CommandType @System.Data.Common` | StaticMemberAccess |
| `Data\|SampleShop.Data.OrderRepository` | `System.Data.IDbConnection @System.Data.Common` | Local |
| `Data\|SampleShop.Data.OrderRepository` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.ProductRepository` | `System.Collections.Generic.IEnumerable`1 @System.Runtime` | Local |
| `Data\|SampleShop.Data.ProductRepository` | `System.Collections.Generic.IReadOnlyList`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.ProductRepository` | `System.Data.CommandType @System.Data.Common` | StaticMemberAccess |
| `Data\|SampleShop.Data.ProductRepository` | `System.Data.IDbConnection @System.Data.Common` | Local |
| `Data\|SampleShop.Data.ProductRepository` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Data\|SampleShop.Data.SqlConnectionFactory` | `Microsoft.Data.SqlClient.SqlConnection @Microsoft.Data.SqlClient` | ObjectCreation |
| `Data\|SampleShop.Data.SqlConnectionFactory` | `System.Data.IDbConnection @System.Data.Common` | ReturnType |
| `Services\|SampleShop.Services.IOrderService` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Services\|SampleShop.Services.IProductService` | `System.Collections.Generic.IReadOnlyList`1 @System.Runtime` | ReturnType |
| `Services\|SampleShop.Services.IProductService` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Services\|SampleShop.Services.OrderService` | `System.InvalidOperationException @System.Runtime` | ObjectCreation |
| `Services\|SampleShop.Services.OrderService` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Services\|SampleShop.Services.PricingService` | `System.ArgumentOutOfRangeException @System.Runtime` | ObjectCreation |
| `Services\|SampleShop.Services.PricingService` | `System.Math @System.Runtime` | StaticMemberAccess |
| `Services\|SampleShop.Services.ProductService` | `System.Collections.Generic.IReadOnlyList`1 @System.Runtime` | ReturnType |
| `Services\|SampleShop.Services.ProductService` | `System.Threading.Tasks.Task`1 @System.Runtime` | ReturnType |
| `Shared\|SampleShop.Shared.Money` | `System.InvalidOperationException @System.Runtime` | ObjectCreation |
| `Shared\|SampleShop.Shared.PagedResult`1` | `System.Collections.Generic.IReadOnlyList`1 @System.Runtime` | Property, ConstructorParameter |
| `Shared\|SampleShop.Shared.TextNormalizer` | `System.StringComparison @System.Runtime` | StaticMemberAccess |
| `Tests\|SampleShop.Tests.PricingServiceTests` | `System.ArgumentOutOfRangeException @System.Runtime` | TypeArgument |
| `Tests\|SampleShop.Tests.PricingServiceTests` | `Xunit.Assert @xunit.assert` | StaticMemberAccess |
| `Tests\|SampleShop.Tests.PricingServiceTests` | `Xunit.FactAttribute @xunit.core` | Attribute |

### CALLS

| Caller | Kind | Target | Receiver | Sites |
|--------|------|--------|----------|-------|
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions.MapControllerRoute(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String,System.String,System.Object,System.Object,System.Object) @Microsoft.AspNetCore.Mvc.Core` |  | Program.cs:29 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.ControllerEndpointRouteBuilderExtensions.MapControllers(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder) @Microsoft.AspNetCore.Mvc.Core` |  | Program.cs:28 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.MapGet(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String,System.Delegate) @Microsoft.AspNetCore.Routing` |  | Program.cs:32, Program.cs:33 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.MapGroup(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String) @Microsoft.AspNetCore.Routing` |  | Program.cs:31 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.HttpsPolicyBuilderExtensions.UseHttpsRedirection(Microsoft.AspNetCore.Builder.IApplicationBuilder) @Microsoft.AspNetCore.HttpsPolicy` |  | Program.cs:27 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.OpenApiEndpointRouteBuilderExtensions.MapOpenApi(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder,System.String) @Microsoft.AspNetCore.OpenApi` |  | Program.cs:24 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(System.String[]) @Microsoft.AspNetCore` |  | Program.cs:5 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.WebApplication.Run(System.String) @Microsoft.AspNetCore` |  | Program.cs:35 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.AspNetCore.Builder.WebApplicationBuilder.Build @Microsoft.AspNetCore` |  | Program.cs:20 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.Extensions.Configuration.ConfigurationExtensions.GetConnectionString(Microsoft.Extensions.Configuration.IConfiguration,System.String) @Microsoft.Extensions.Configuration.Abstractions` |  | Program.cs:7 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.Extensions.DependencyInjection.MvcServiceCollectionExtensions.AddControllers(Microsoft.Extensions.DependencyInjection.IServiceCollection) @Microsoft.AspNetCore.Mvc` |  | Program.cs:17 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.Extensions.DependencyInjection.OpenApiServiceCollectionExtensions.AddOpenApi(Microsoft.Extensions.DependencyInjection.IServiceCollection) @Microsoft.AspNetCore.OpenApi` |  | Program.cs:18 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddScoped``2(Microsoft.Extensions.DependencyInjection.IServiceCollection) @Microsoft.Extensions.DependencyInjection.Abstractions` |  | Program.cs:11, Program.cs:12, Program.cs:14, Program.cs:15 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton``1(Microsoft.Extensions.DependencyInjection.IServiceCollection,``0) @Microsoft.Extensions.DependencyInjection.Abstractions` |  | Program.cs:10 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton``2(Microsoft.Extensions.DependencyInjection.IServiceCollection) @Microsoft.Extensions.DependencyInjection.Abstractions` |  | Program.cs:13 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `M:Microsoft.Extensions.Hosting.HostEnvironmentEnvExtensions.IsDevelopment(Microsoft.Extensions.Hosting.IHostEnvironment) @Microsoft.Extensions.Hosting.Abstractions` |  | Program.cs:22 |
| `Api\|M:Program.{Main}$(System.String[])` | MethodReference | `Api\|M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth` |  | Program.cs:32 |
| `Api\|M:Program.{Main}$(System.String[])` | ObjectCreation | `Data\|M:SampleShop.Data.SqlConnectionFactory.#ctor(System.String)` |  | Program.cs:10 |
| `Api\|M:Program.{Main}$(System.String[])` | Invocation | `Services\|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32)` | `Services\|SampleShop.Services.IPricingService` | Program.cs:33 |
| `Api\|M:Program.{Main}$(System.String[])` | ObjectCreation | `M:System.InvalidOperationException.#ctor(System.String) @System.Runtime` |  | Program.cs:8 |
| `Api\|M:Program.{Main}$(System.String[])` | PropertyGet | `P:Microsoft.AspNetCore.Builder.WebApplication.Environment @Microsoft.AspNetCore` |  | Program.cs:22 |
| `Api\|M:Program.{Main}$(System.String[])` | PropertyGet | `P:Microsoft.AspNetCore.Builder.WebApplicationBuilder.Configuration @Microsoft.AspNetCore` |  | Program.cs:7 |
| `Api\|M:Program.{Main}$(System.String[])` | PropertyGet | `P:Microsoft.AspNetCore.Builder.WebApplicationBuilder.Services @Microsoft.AspNetCore` |  | Program.cs:10, Program.cs:11, Program.cs:12, Program.cs:13, Program.cs:14, Program.cs:15, Program.cs:17, Program.cs:18 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32)` | Conversion | `M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0} @Microsoft.AspNetCore.Mvc.Core` |  | OrdersController.cs:19 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32)` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.NotFound @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.OrdersController` | OrdersController.cs:19 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32)` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.Ok(System.Object) @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.OrdersController` | OrdersController.cs:19 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32)` | Invocation | `Services\|M:SampleShop.Services.IOrderService.GetOrderAsync(System.Int32)` | `Services\|SampleShop.Services.IOrderService` | OrdersController.cs:18 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | Conversion | `M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0} @Microsoft.AspNetCore.Mvc.Core` |  | OrdersController.cs:26 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.CreatedAtAction(System.String,System.Object,System.Object) @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.OrdersController` | OrdersController.cs:26 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | Invocation | `Services\|M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | `Services\|SampleShop.Services.IOrderService` | OrdersController.cs:25 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | PropertyGet | `Api\|P:SampleShop.Api.Controllers.PlaceOrderRequest.CustomerId` | `Api\|SampleShop.Api.Controllers.PlaceOrderRequest` | OrdersController.cs:25 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | PropertyGet | `Api\|P:SampleShop.Api.Controllers.PlaceOrderRequest.ProductId` | `Api\|SampleShop.Api.Controllers.PlaceOrderRequest` | OrdersController.cs:25 |
| `Api\|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | PropertyGet | `Api\|P:SampleShop.Api.Controllers.PlaceOrderRequest.Quantity` | `Api\|SampleShop.Api.Controllers.PlaceOrderRequest` | OrdersController.cs:25 |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.GetAll` | Conversion | `M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0} @Microsoft.AspNetCore.Mvc.Core` |  | ProductsController.cs:17 |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.GetAll` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.Ok(System.Object) @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.ProductsController` | ProductsController.cs:17 |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.GetAll` | Invocation | `Services\|M:SampleShop.Services.IProductService.GetProductsAsync` | `Services\|SampleShop.Services.IProductService` | ProductsController.cs:17 |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32)` | Conversion | `M:Microsoft.AspNetCore.Mvc.ActionResult`1.op_Implicit(Microsoft.AspNetCore.Mvc.ActionResult)~Microsoft.AspNetCore.Mvc.ActionResult{`0} @Microsoft.AspNetCore.Mvc.Core` |  | ProductsController.cs:23 |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32)` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.NotFound @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.ProductsController` | ProductsController.cs:23 |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32)` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.Ok(System.Object) @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.ProductsController` | ProductsController.cs:23 |
| `Api\|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32)` | Invocation | `Services\|M:SampleShop.Services.IProductService.GetProductAsync(System.Int32)` | `Services\|SampleShop.Services.IProductService` | ProductsController.cs:22 |
| `Api\|M:SampleShop.Api.Controllers.StatusController.Index` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.Content(System.String) @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.StatusController` | StatusController.cs:8 |
| `Api\|M:SampleShop.Api.Controllers.StatusController.Version` | Invocation | `M:Microsoft.AspNetCore.Mvc.ControllerBase.Content(System.String) @Microsoft.AspNetCore.Mvc.Core` | `Api\|SampleShop.Api.Controllers.StatusController` | StatusController.cs:11 |
| `Api\|M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth` | Invocation | `M:Microsoft.AspNetCore.Http.Results.Ok``1(``0) @Microsoft.AspNetCore.Http.Results` |  | HealthEndpoints.cs:5 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | ObjectCreation | `M:Microsoft.Data.SqlClient.SqlCommand.#ctor(System.String,Microsoft.Data.SqlClient.SqlConnection) @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:17 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | ObjectCreation | `M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String) @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:16 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | Invocation | `M:Microsoft.Data.SqlClient.SqlParameterCollection.AddWithValue(System.String,System.Object) @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:18 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | Invocation | `M:System.Data.Common.DbCommand.ExecuteNonQueryAsync @System.Data.Common` |  | OrderAdminCommands.cs:20 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | Invocation | `M:System.Data.Common.DbConnection.OpenAsync @System.Data.Common` |  | OrderAdminCommands.cs:19 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | PropertySet | `P:Microsoft.Data.SqlClient.SqlCommand.CommandType @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:17 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32)` | PropertyGet | `P:Microsoft.Data.SqlClient.SqlCommand.Parameters @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:18 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | ObjectCreation | `M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String) @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:25 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | Invocation | `M:Microsoft.Data.SqlClient.SqlConnection.CreateCommand @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:26 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | Invocation | `M:Microsoft.Data.SqlClient.SqlParameterCollection.AddWithValue(System.String,System.Object) @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:28 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | Invocation | `M:System.Data.Common.DbCommand.ExecuteScalarAsync @System.Data.Common` |  | OrderAdminCommands.cs:30 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | Invocation | `M:System.Data.Common.DbConnection.OpenAsync @System.Data.Common` |  | OrderAdminCommands.cs:29 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | PropertySet | `P:Microsoft.Data.SqlClient.SqlCommand.CommandText @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:27 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32)` | PropertyGet | `P:Microsoft.Data.SqlClient.SqlCommand.Parameters @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:28 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)` | ObjectCreation | `M:Microsoft.Data.SqlClient.SqlCommand.#ctor(System.String,Microsoft.Data.SqlClient.SqlConnection) @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:37 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)` | ObjectCreation | `M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String) @Microsoft.Data.SqlClient` |  | OrderAdminCommands.cs:36 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)` | Invocation | `M:System.Data.Common.DbCommand.ExecuteNonQueryAsync @System.Data.Common` |  | OrderAdminCommands.cs:39 |
| `Data\|M:SampleShop.Data.Ado.OrderAdminCommands.PurgeAsync(System.String)` | Invocation | `M:System.Data.Common.DbConnection.OpenAsync @System.Data.Common` |  | OrderAdminCommands.cs:38 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String)` | Invocation | `M:Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync(System.Threading.CancellationToken) @Microsoft.EntityFrameworkCore` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | CatalogRepository.cs:17 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String)` | Invocation | `M:Microsoft.EntityFrameworkCore.DbSet`1.Add(`0) @Microsoft.EntityFrameworkCore` |  | CatalogRepository.cs:16 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String)` | ObjectCreation | `Data\|M:SampleShop.Data.Ef.Category.#ctor (synthesized)` |  | CatalogRepository.cs:16 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String)` | PropertySet | `Data\|P:SampleShop.Data.Ef.Category.Name` | `Data\|SampleShop.Data.Ef.Category` | CatalogRepository.cs:16 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String)` | PropertyGet | `Data\|P:SampleShop.Data.Ef.SampleShopDbContext.Categories` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | CatalogRepository.cs:16 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.DeleteCustomerAsync(System.Int32)` | Invocation | `M:Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlAsync(Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade,System.FormattableString,System.Threading.CancellationToken) @Microsoft.EntityFrameworkCore.Relational` |  | CatalogRepository.cs:31 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.DeleteCustomerAsync(System.Int32)` | PropertyGet | `P:Microsoft.EntityFrameworkCore.DbContext.Database @Microsoft.EntityFrameworkCore` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | CatalogRepository.cs:31 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32)` | Invocation | `M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync``1(System.Linq.IQueryable{``0},System.Threading.CancellationToken) @Microsoft.EntityFrameworkCore` |  | CatalogRepository.cs:26 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32)` | Invocation | `M:Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.FromSql``1(Microsoft.EntityFrameworkCore.DbSet{``0},System.FormattableString) @Microsoft.EntityFrameworkCore.Relational` |  | CatalogRepository.cs:26 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32)` | PropertyGet | `Data\|P:SampleShop.Data.Ef.SampleShopDbContext.AuditEntries` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | CatalogRepository.cs:26 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync` | Invocation | `M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync``1(System.Linq.IQueryable{``0},System.Threading.CancellationToken) @Microsoft.EntityFrameworkCore` |  | CatalogRepository.cs:12 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync` | Invocation | `M:System.Linq.Queryable.OrderBy``2(System.Linq.IQueryable{``0},System.Linq.Expressions.Expression{System.Func{``0,``1}}) @System.Linq.Queryable` |  | CatalogRepository.cs:12 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync` | PropertyGet | `Data\|P:SampleShop.Data.Ef.Category.Name` | `Data\|SampleShop.Data.Ef.Category` | CatalogRepository.cs:12 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync` | PropertyGet | `Data\|P:SampleShop.Data.Ef.SampleShopDbContext.Categories` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | CatalogRepository.cs:12 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String)` | Invocation | `M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ExecuteUpdateAsync``1(System.Linq.IQueryable{``0},System.Linq.Expressions.Expression{System.Func{Microsoft.EntityFrameworkCore.Query.SetPropertyCalls{``0},Microsoft.EntityFrameworkCore.Query.SetPropertyCalls{``0}}},System.Threading.CancellationToken) @Microsoft.EntityFrameworkCore` |  | CatalogRepository.cs:21 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String)` | Invocation | `M:Microsoft.EntityFrameworkCore.Query.SetPropertyCalls`1.SetProperty``1(System.Func{`0,``0},``0) @Microsoft.EntityFrameworkCore` |  | CatalogRepository.cs:23 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String)` | Invocation | `M:System.Linq.Queryable.Where``1(System.Linq.IQueryable{``0},System.Linq.Expressions.Expression{System.Func{``0,System.Boolean}}) @System.Linq.Queryable` |  | CatalogRepository.cs:21 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String)` | PropertyGet | `Data\|P:SampleShop.Data.Ef.Customer.CustomerId` | `Data\|SampleShop.Data.Ef.Customer` | CatalogRepository.cs:22 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String)` | PropertyGet | `Data\|P:SampleShop.Data.Ef.Customer.FullName` | `Data\|SampleShop.Data.Ef.Customer` | CatalogRepository.cs:23 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String)` | PropertyGet | `Data\|P:SampleShop.Data.Ef.SampleShopDbContext.People` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | CatalogRepository.cs:21 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)` | Invocation | `M:Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync``1(System.Linq.IQueryable{``0},System.Threading.CancellationToken) @Microsoft.EntityFrameworkCore` |  | CatalogRepository.cs:35 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)` | Invocation | `M:Microsoft.EntityFrameworkCore.RelationalQueryableExtensions.FromSqlRaw``1(Microsoft.EntityFrameworkCore.DbSet{``0},System.String,System.Object[]) @Microsoft.EntityFrameworkCore.Relational` |  | CatalogRepository.cs:35 |
| `Data\|M:SampleShop.Data.Ef.CatalogRepository.SearchCustomersAsync(System.String)` | PropertyGet | `Data\|P:SampleShop.Data.Ef.SampleShopDbContext.People` | `Data\|SampleShop.Data.Ef.SampleShopDbContext` | CatalogRepository.cs:35 |
| `Data\|M:SampleShop.Data.Ef.SampleShopDbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions{SampleShop.Data.Ef.SampleShopDbContext})` | ConstructorInitializer | `M:Microsoft.EntityFrameworkCore.DbContext.#ctor(Microsoft.EntityFrameworkCore.DbContextOptions) @Microsoft.EntityFrameworkCore` |  | SampleShopDbContext.cs:7 |
| `Data\|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)` | Invocation | `M:Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder`1.HasKey(System.Linq.Expressions.Expression{System.Func{`0,System.Object}}) @Microsoft.EntityFrameworkCore` |  | SampleShopDbContext.cs:22 |
| `Data\|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)` | Invocation | `M:Microsoft.EntityFrameworkCore.ModelBuilder.Entity``1(System.Action{Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder{``0}}) @Microsoft.EntityFrameworkCore` |  | SampleShopDbContext.cs:19 |
| `Data\|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)` | Invocation | `M:Microsoft.EntityFrameworkCore.RelationalEntityTypeBuilderExtensions.ToTable``1(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder{``0},System.String,System.String) @Microsoft.EntityFrameworkCore.Relational` |  | SampleShopDbContext.cs:21 |
| `Data\|M:SampleShop.Data.Ef.SampleShopDbContext.OnModelCreating(Microsoft.EntityFrameworkCore.ModelBuilder)` | PropertyGet | `Data\|P:SampleShop.Data.Ef.OrderAuditEntry.AuditId` | `Data\|SampleShop.Data.Ef.OrderAuditEntry` | SampleShopDbContext.cs:22 |
| `Data\|M:SampleShop.Data.Entities.Order.CanBeCancelled` | PropertyGet | `Data\|P:SampleShop.Data.Entities.Order.Status` | `Data\|SampleShop.Data.Entities.Order` | Order.Rules.cs:5 |
| `Data\|M:SampleShop.Data.OrderRepository.#ctor(SampleShop.Data.IDbConnectionFactory)` | ConstructorInitializer | `Data\|M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory)` | `Data\|SampleShop.Data.RepositoryBase` | OrderRepository.cs:9 |
| `Data\|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | Invocation | `M:Dapper.SqlMapper.ExecuteScalarAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType}) @Dapper` |  | OrderRepository.cs:24 |
| `Data\|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | Invocation | `Data\|M:SampleShop.Data.IDbConnectionFactory.Create` | `Data\|SampleShop.Data.IDbConnectionFactory` | OrderRepository.cs:23 |
| `Data\|M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | PropertyGet | `Data\|P:SampleShop.Data.RepositoryBase.Connections` | `Data\|SampleShop.Data.OrderRepository` | OrderRepository.cs:23 |
| `Data\|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32)` | Invocation | `M:Dapper.SqlMapper.QuerySingleOrDefaultAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType}) @Dapper` |  | OrderRepository.cs:16 |
| `Data\|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32)` | Invocation | `Data\|M:SampleShop.Data.IDbConnectionFactory.Create` | `Data\|SampleShop.Data.IDbConnectionFactory` | OrderRepository.cs:15 |
| `Data\|M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32)` | PropertyGet | `Data\|P:SampleShop.Data.RepositoryBase.Connections` | `Data\|SampleShop.Data.OrderRepository` | OrderRepository.cs:15 |
| `Data\|M:SampleShop.Data.ProductRepository.#ctor(SampleShop.Data.IDbConnectionFactory)` | ConstructorInitializer | `Data\|M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory)` | `Data\|SampleShop.Data.RepositoryBase` | ProductRepository.cs:13 |
| `Data\|M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32)` | Invocation | `M:Dapper.SqlMapper.ExecuteAsync(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType}) @Dapper` |  | ProductRepository.cs:36 |
| `Data\|M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32)` | Invocation | `Data\|M:SampleShop.Data.IDbConnectionFactory.Create` | `Data\|SampleShop.Data.IDbConnectionFactory` | ProductRepository.cs:35 |
| `Data\|M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32)` | PropertyGet | `Data\|P:SampleShop.Data.RepositoryBase.Connections` | `Data\|SampleShop.Data.ProductRepository` | ProductRepository.cs:35 |
| `Data\|M:SampleShop.Data.ProductRepository.GetAllAsync` | Invocation | `M:Dapper.SqlMapper.QueryAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType}) @Dapper` |  | ProductRepository.cs:20 |
| `Data\|M:SampleShop.Data.ProductRepository.GetAllAsync` | Invocation | `Data\|M:SampleShop.Data.IDbConnectionFactory.Create` | `Data\|SampleShop.Data.IDbConnectionFactory` | ProductRepository.cs:19 |
| `Data\|M:SampleShop.Data.ProductRepository.GetAllAsync` | Invocation | `M:System.Linq.Enumerable.ToList``1(System.Collections.Generic.IEnumerable{``0}) @System.Linq` |  | ProductRepository.cs:22 |
| `Data\|M:SampleShop.Data.ProductRepository.GetAllAsync` | PropertyGet | `Data\|P:SampleShop.Data.RepositoryBase.Connections` | `Data\|SampleShop.Data.ProductRepository` | ProductRepository.cs:19 |
| `Data\|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)` | Invocation | `M:Dapper.SqlMapper.QuerySingleOrDefaultAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType}) @Dapper` |  | ProductRepository.cs:28 |
| `Data\|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)` | Invocation | `Data\|M:SampleShop.Data.IDbConnectionFactory.Create` | `Data\|SampleShop.Data.IDbConnectionFactory` | ProductRepository.cs:27 |
| `Data\|M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32)` | PropertyGet | `Data\|P:SampleShop.Data.RepositoryBase.Connections` | `Data\|SampleShop.Data.ProductRepository` | ProductRepository.cs:27 |
| `Data\|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean)` | Invocation | `M:Dapper.SqlMapper.QueryAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType}) @Dapper` |  | ProductRepository.cs:42 |
| `Data\|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean)` | Invocation | `Data\|M:SampleShop.Data.IDbConnectionFactory.Create` | `Data\|SampleShop.Data.IDbConnectionFactory` | ProductRepository.cs:41 |
| `Data\|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean)` | Invocation | `M:System.Linq.Enumerable.ToList``1(System.Collections.Generic.IEnumerable{``0}) @System.Linq` |  | ProductRepository.cs:46 |
| `Data\|M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean)` | PropertyGet | `Data\|P:SampleShop.Data.RepositoryBase.Connections` | `Data\|SampleShop.Data.ProductRepository` | ProductRepository.cs:41 |
| `Data\|M:SampleShop.Data.RepositoryBase.#ctor(SampleShop.Data.IDbConnectionFactory)` | PropertySet | `Data\|P:SampleShop.Data.RepositoryBase.Connections` | `Data\|SampleShop.Data.RepositoryBase` | RepositoryBase.cs:5 |
| `Data\|M:SampleShop.Data.SqlConnectionFactory.Create` | ObjectCreation | `M:Microsoft.Data.SqlClient.SqlConnection.#ctor(System.String) @Microsoft.Data.SqlClient` |  | SqlConnectionFactory.cs:12 |
| `Services\|M:SampleShop.Services.OrderService.GetOrderAsync(System.Int32)` | Invocation | `Data\|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1)` | `Data\|SampleShop.Data.IOrderRepository` | OrderService.cs:19 |
| `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | Invocation | `Data\|M:SampleShop.Data.IOrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)` | `Data\|SampleShop.Data.IOrderRepository` | OrderService.cs:30 |
| `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | Invocation | `Data\|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1)` | `Data\|SampleShop.Data.IProductRepository` | OrderService.cs:23 |
| `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | Invocation | `Services\|M:SampleShop.Services.IPricingService.CalculateTotal(System.Decimal,System.Int32)` | `Services\|SampleShop.Services.IPricingService` | OrderService.cs:29 |
| `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | ObjectCreation | `Services\|M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32)` |  | OrderService.cs:24 |
| `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | ObjectCreation | `M:System.InvalidOperationException.#ctor(System.String) @System.Runtime` |  | OrderService.cs:27 |
| `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | PropertyGet | `Data\|P:SampleShop.Data.Entities.Product.StockQuantity` | `Data\|SampleShop.Data.Entities.Product` | OrderService.cs:26 |
| `Services\|M:SampleShop.Services.OrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)` | PropertyGet | `Data\|P:SampleShop.Data.Entities.Product.UnitPrice` | `Data\|SampleShop.Data.Entities.Product` | OrderService.cs:29 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(SampleShop.Data.Entities.Product,System.Int32)` | Invocation | `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | `Services\|SampleShop.Services.PricingService` | PricingService.cs:24 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(SampleShop.Data.Entities.Product,System.Int32)` | PropertyGet | `Data\|P:SampleShop.Data.Entities.Product.UnitPrice` | `Data\|SampleShop.Data.Entities.Product` | PricingService.cs:24 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | ObjectCreation | `M:System.ArgumentOutOfRangeException.#ctor(System.String,System.String) @System.Runtime` |  | PricingService.cs:15 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | Invocation | `M:System.Linq.Enumerable.DefaultIfEmpty``1(System.Collections.Generic.IEnumerable{``0},``0) @System.Linq` |  | PricingService.cs:18 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | Invocation | `M:System.Linq.Enumerable.Max(System.Collections.Generic.IEnumerable{System.Decimal}) @System.Linq` |  | PricingService.cs:18 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | Invocation | `M:System.Linq.Enumerable.Select``2(System.Collections.Generic.IEnumerable{``0},System.Func{``0,``1}) @System.Linq` |  | PricingService.cs:18 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | Invocation | `M:System.Linq.Enumerable.Where``1(System.Collections.Generic.IEnumerable{``0},System.Func{``0,System.Boolean}) @System.Linq` |  | PricingService.cs:18 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | PropertyGet | `Services\|P:SampleShop.Services.PricingService.PriceBreak.Discount` | `Services\|SampleShop.Services.PricingService+PriceBreak` | PricingService.cs:18 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | PropertyGet | `Services\|P:SampleShop.Services.PricingService.PriceBreak.MinQuantity` | `Services\|SampleShop.Services.PricingService+PriceBreak` | PricingService.cs:18 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | Invocation | `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)::ApplyDiscount(decimal,decimal)` |  | PricingService.cs:19 |
| `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)::ApplyDiscount(decimal,decimal)` | Invocation | `M:System.Math.Round(System.Decimal,System.Int32) @System.Runtime` |  | PricingService.cs:21 |
| `Services\|M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32)` | ConstructorInitializer | `M:System.Exception.#ctor(System.String) @System.Runtime` |  | ProductNotFoundException.cs:6 |
| `Services\|M:SampleShop.Services.ProductNotFoundException.#ctor(System.Int32)` | PropertySet | `Services\|P:SampleShop.Services.ProductNotFoundException.ProductId` | `Services\|SampleShop.Services.ProductNotFoundException` | ProductNotFoundException.cs:7 |
| `Services\|M:SampleShop.Services.ProductService.GetProductAsync(System.Int32)` | Invocation | `Data\|M:SampleShop.Data.IRepository`2.GetByIdAsync(`1)` | `Data\|SampleShop.Data.IProductRepository` | ProductService.cs:14 |
| `Services\|M:SampleShop.Services.ProductService.GetProductsAsync` | Invocation | `Data\|M:SampleShop.Data.IProductRepository.GetAllAsync` | `Data\|SampleShop.Data.IProductRepository` | ProductService.cs:12 |
| `Services\|SampleShop.Services.PricingService (initializer)` | ObjectCreation | `Services\|M:SampleShop.Services.PricingService.PriceBreak.#ctor(System.Int32,System.Decimal)` |  | PricingService.cs:10 |
| `Shared\|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money)` | ObjectCreation | `M:System.InvalidOperationException.#ctor(System.String) @System.Runtime` |  | Money.cs:10 |
| `Shared\|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money)` | PropertyGet | `Shared\|P:SampleShop.Shared.Money.Amount` | `Shared\|SampleShop.Shared.Money` | Money.cs:11 |
| `Shared\|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money)` | PropertySet | `Shared\|P:SampleShop.Shared.Money.Amount` | `Shared\|SampleShop.Shared.Money` | Money.cs:11 |
| `Shared\|M:SampleShop.Shared.Money.Add(SampleShop.Shared.Money)` | PropertyGet | `Shared\|P:SampleShop.Shared.Money.Currency` | `Shared\|SampleShop.Shared.Money` | Money.cs:9, Money.cs:10 |
| `Shared\|M:SampleShop.Shared.Money.ToString` | PropertyGet | `Shared\|P:SampleShop.Shared.Money.Amount` | `Shared\|SampleShop.Shared.Money` | Money.cs:14 |
| `Shared\|M:SampleShop.Shared.Money.ToString` | PropertyGet | `Shared\|P:SampleShop.Shared.Money.Currency` | `Shared\|SampleShop.Shared.Money` | Money.cs:14 |
| `Shared\|M:SampleShop.Shared.Money.Zero(System.String)` | ObjectCreation | `Shared\|M:SampleShop.Shared.Money.#ctor(System.Decimal,System.String)` |  | Money.cs:5 |
| `Shared\|M:SampleShop.Shared.TextNormalizer.Collapse(System.String)` | Invocation | `Shared\|M:SampleShop.Shared.TextNormalizer.Normalize(System.String)` |  | TextNormalizer.cs:10 |
| `Shared\|M:SampleShop.Shared.TextNormalizer.Collapse(System.String)` | Invocation | `M:System.String.Replace(System.String,System.String,System.StringComparison) @System.Runtime` |  | TextNormalizer.cs:10 |
| `Shared\|M:SampleShop.Shared.TextNormalizer.Normalize(System.String)` | Invocation | `Shared\|M:SampleShop.Shared.TextNormalizer.Collapse(System.String)` |  | TextNormalizer.cs:7 |
| `Shared\|M:SampleShop.Shared.TextNormalizer.Normalize(System.String)` | Invocation | `M:System.String.Contains(System.String,System.StringComparison) @System.Runtime` |  | TextNormalizer.cs:7 |
| `Shared\|M:SampleShop.Shared.TextNormalizer.Normalize(System.String)` | Invocation | `M:System.String.Trim @System.Runtime` |  | TextNormalizer.cs:7 |
| `Tests\|M:SampleShop.Tests.PricingServiceTests.At_bulk_threshold_applies_discount` | Invocation | `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | `Services\|SampleShop.Services.PricingService` | PricingServiceTests.cs:16 |
| `Tests\|M:SampleShop.Tests.PricingServiceTests.At_bulk_threshold_applies_discount` | Invocation | `M:Xunit.Assert.Equal``1(``0,``0) @xunit.assert` |  | PricingServiceTests.cs:16 |
| `Tests\|M:SampleShop.Tests.PricingServiceTests.Below_bulk_threshold_charges_full_price` | Invocation | `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | `Services\|SampleShop.Services.PricingService` | PricingServiceTests.cs:12 |
| `Tests\|M:SampleShop.Tests.PricingServiceTests.Below_bulk_threshold_charges_full_price` | Invocation | `M:Xunit.Assert.Equal``1(``0,``0) @xunit.assert` |  | PricingServiceTests.cs:12 |
| `Tests\|M:SampleShop.Tests.PricingServiceTests.Non_positive_quantity_throws` | Invocation | `Services\|M:SampleShop.Services.PricingService.CalculateTotal(System.Decimal,System.Int32)` | `Services\|SampleShop.Services.PricingService` | PricingServiceTests.cs:20 |
| `Tests\|M:SampleShop.Tests.PricingServiceTests.Non_positive_quantity_throws` | Invocation | `M:Xunit.Assert.Throws``1(System.Func{System.Object}) @xunit.assert` |  | PricingServiceTests.cs:20 |
| `Tests\|SampleShop.Tests.PricingServiceTests (initializer)` | ObjectCreation | `Services\|M:SampleShop.Services.PricingService.#ctor (synthesized)` |  | PricingServiceTests.cs:8 |

## API surface (Layer 2d)

Asserted by `tests/AppGraph.Tests/CodeAnalysis/SampleShopApiTests.cs`. Endpoint ID = `"VERB /route"`; `ANY` means no verb constraint.
Route templates are combined and tokenized with ASP.NET Core's own `AttributeRouteModel`. Conventional patterns are parsed with
`RoutePatternFactory`.

### Endpoints (8)

| Endpoint | Source | Handler | From | Location |
|----------|--------|---------|------|----------|
| `ANY /Status/Index/{id?}` | ConventionalRoute (`default`) | Method | `Api\|M:SampleShop.Api.Controllers.StatusController.Index` | Controllers/StatusController.cs:8 |
| `GET /Status/Version/{id?}` | ConventionalRoute (`default`) | Method | `Api\|M:SampleShop.Api.Controllers.StatusController.Version` | Controllers/StatusController.cs:10 |
| `GET /api/Products` | AttributeRoute | Method | `Api\|M:SampleShop.Api.Controllers.ProductsController.GetAll` | Controllers/ProductsController.cs:15 |
| `GET /api/Products/{id:int}` | AttributeRoute | Method | `Api\|M:SampleShop.Api.Controllers.ProductsController.GetById(System.Int32)` | Controllers/ProductsController.cs:19 |
| `GET /api/health` | MinimalApi | Method | `Api\|M:SampleShop.Api.Endpoints.HealthEndpoints.GetHealth` | Program.cs:32 |
| `GET /api/orders/{id:int}` | AttributeRoute | Method | `Api\|M:SampleShop.Api.Controllers.OrdersController.GetById(System.Int32)` | Controllers/OrdersController.cs:15 |
| `GET /api/pricing/quote` | MinimalApi | Lambda | `Api\|M:Program.{Main}$(System.String[])` | Program.cs:33 |
| `POST /api/orders` | AttributeRoute | Method | `Api\|M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)` | Controllers/OrdersController.cs:22 |

Notes:
- **`api/[controller]`** on ProductsController expands to `api/Products`. OrdersController uses the literal `api/orders`.
- **StatusController** has no attribute routes, so the conventional route `{controller=Home}/{action=Index}/{id?}` (Program.cs:29) applies.
  `Index` has no verb attribute → `ANY`; `Version` has `[HttpGet]` → `GET`. Shorter URLs implied by defaults (e.g. `/Status`) are
  not listed separately.
- **`/api/health`** comes from `app.MapGroup("/api")` (traced through the local `api`) plus `MapGet("/health", ...)`. Its handler is
  the method group `HealthEndpoints.GetHealth`.
- **`/api/pricing/quote`** has a lambda handler. The EXPOSES edge comes from the registering member `<Main>$` with HandlerKind `Lambda`.

### Controllers

| Type | Name | Api | Routes | Detected by |
|------|------|-----|--------|-------------|
| `Api\|SampleShop.Api.Controllers.OrdersController` | Orders | True | `api/orders` | BaseType (High) |
| `Api\|SampleShop.Api.Controllers.ProductsController` | Products | True | `api/[controller]` | BaseType (High) |
| `Api\|SampleShop.Api.Controllers.StatusController` | Status | False |  | BaseType (High) |

### Type roles

Rules, first match wins. Classes: (1) controller rules; (1b) Repository if it derives from EF Core's `DbContext`; (2) Repository if it calls a query-execution API (Dapper, EF Core,
`DbCommand`/`IDbCommand`/`SqlCommand.Execute*`); (3) Repository if its solution base class is one; (4) Service if registered in DI as
an implementation; (5) name ends with Repository/Service (**Low**). Interfaces: DI service type → role of its implementation; else
the shared role of every implementing class; else the name convention (**Low**).

| Type | Role | Confidence | Rule | Evidence |
|------|------|------------|------|----------|
| `Api\|SampleShop.Api.Controllers.OrdersController` | Controller | High | ControllerBaseType | derives from Microsoft.AspNetCore.Mvc.ControllerBase |
| `Api\|SampleShop.Api.Controllers.ProductsController` | Controller | High | ControllerBaseType | derives from Microsoft.AspNetCore.Mvc.ControllerBase |
| `Api\|SampleShop.Api.Controllers.StatusController` | Controller | High | ControllerBaseType | derives from Microsoft.AspNetCore.Mvc.ControllerBase |
| `Data\|SampleShop.Data.Ado.OrderAdminCommands` | Repository | High | DataAccessCalls | calls System.Data.Common (M:System.Data.Common.DbCommand.ExecuteNonQueryAsync) |
| `Data\|SampleShop.Data.Ef.CatalogRepository` | Repository | High | DataAccessCalls | calls Microsoft.EntityFrameworkCore (M:Microsoft.EntityFrameworkCore.DbContext.SaveChangesAsync(System.Threading.CancellationToken)) |
| `Data\|SampleShop.Data.Ef.SampleShopDbContext` | Repository | High | DbContextBaseType | derives from Microsoft.EntityFrameworkCore.DbContext |
| `Data\|SampleShop.Data.IDbConnectionFactory` | Service | High | DiServiceInterface | DI service type bound to SampleShop.Data.SqlConnectionFactory |
| `Data\|SampleShop.Data.IOrderRepository` | Repository | High | DiServiceInterface | DI service type bound to SampleShop.Data.OrderRepository |
| `Data\|SampleShop.Data.IProductRepository` | Repository | High | DiServiceInterface | DI service type bound to SampleShop.Data.ProductRepository |
| `Data\|SampleShop.Data.IRepository`2` | Repository | High | ImplementedBy | implemented only by repository classes: Data\|SampleShop.Data.OrderRepository, Data\|SampleShop.Data.ProductRepository |
| `Data\|SampleShop.Data.OrderRepository` | Repository | High | DataAccessCalls | calls Dapper (M:Dapper.SqlMapper.ExecuteScalarAsync``1(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})) |
| `Data\|SampleShop.Data.ProductRepository` | Repository | High | DataAccessCalls | calls Dapper (M:Dapper.SqlMapper.ExecuteAsync(System.Data.IDbConnection,System.String,System.Object,System.Data.IDbTransaction,System.Nullable{System.Int32},System.Nullable{System.Data.CommandType})) |
| `Data\|SampleShop.Data.SqlConnectionFactory` | Service | High | DiImplementation | registered in DI as Singleton implementation of SampleShop.Data.IDbConnectionFactory (src/SampleShop.Api/Program.cs:10) |
| `Services\|SampleShop.Services.IOrderService` | Service | High | DiServiceInterface | DI service type bound to SampleShop.Services.OrderService |
| `Services\|SampleShop.Services.IPricingService` | Service | High | DiServiceInterface | DI service type bound to SampleShop.Services.PricingService |
| `Services\|SampleShop.Services.IProductService` | Service | High | DiServiceInterface | DI service type bound to SampleShop.Services.ProductService |
| `Services\|SampleShop.Services.OrderService` | Service | High | DiImplementation | registered in DI as Scoped implementation of SampleShop.Services.IOrderService (src/SampleShop.Api/Program.cs:15) |
| `Services\|SampleShop.Services.PricingService` | Service | High | DiImplementation | registered in DI as Singleton implementation of SampleShop.Services.IPricingService (src/SampleShop.Api/Program.cs:13) |
| `Services\|SampleShop.Services.ProductService` | Service | High | DiImplementation | registered in DI as Scoped implementation of SampleShop.Services.IProductService (src/SampleShop.Api/Program.cs:14) |

`RepositoryBase` is left unclassified: it makes no data-access calls itself, is not registered in DI, and its name does not end
with "Repository". No role in SampleShop needed the Low-confidence name convention.

### Diagnostics

None.

## Database (Layer 3a)

Asserted by `tests/AppGraph.Tests/Database/SampleShopDb*Tests.cs` against SampleShopDb as deployed by `db/deploy.sh`.
Read as `appgraph_reader`, a login with CONNECT, VIEW DEFINITION and SELECT on `sys.sql_expression_dependencies`. It cannot read
table data or execute anything; this was verified with Msg 229 on both. IDs are `schema.object`. Columns are `schema.object.column`.
Constraints are `schema.constraint`.

Totals: 2 schemas, 6 tables (29 columns), 4 foreign keys, 2 views, 9 procedures, 2 functions, 23 dependencies, **0 diagnostics**.

Schemas: `audit`, `dbo`.

### Tables and columns

**`audit.OrderAudit`**: PK `audit.PK_OrderAudit` (AuditId) clustered

| # | Column | Type | Null | Identity | Computed | Default |
|---|--------|------|------|----------|----------|---------|
| 1 | AuditId | bigint | NOT NULL | (1,1) |  |  |
| 2 | OrderId | int | NOT NULL |  |  |  |
| 3 | Action | nvarchar(20) | NOT NULL |  |  |  |
| 4 | ChangedAtUtc | datetime2(3) | NOT NULL |  |  | `(sysutcdatetime())` (DF_OrderAudit_ChangedAtUtc) |

**`dbo.Categories`**: PK `dbo.PK_Categories` (CategoryId) clustered; UQ `dbo.UQ_Categories_Name` (Name)

| # | Column | Type | Null | Identity | Computed | Default |
|---|--------|------|------|----------|----------|---------|
| 1 | CategoryId | int | NOT NULL | (1,1) |  |  |
| 2 | Name | nvarchar(100) | NOT NULL |  |  |  |

**`dbo.Customers`**: PK `dbo.PK_Customers` (CustomerId) clustered; UQ `dbo.UQ_Customers_Email` (Email)

| # | Column | Type | Null | Identity | Computed | Default |
|---|--------|------|------|----------|----------|---------|
| 1 | CustomerId | int | NOT NULL | (1,1) |  |  |
| 2 | Email | nvarchar(256) | NOT NULL |  |  |  |
| 3 | FullName | nvarchar(200) | NOT NULL |  |  |  |
| 4 | Phone | varchar(30) | NULL |  |  |  |
| 5 | CreatedAtUtc | datetime2(7) | NOT NULL |  |  | `(sysutcdatetime())` (DF_Customers_CreatedAtUtc) |

**`dbo.OrderLines`**: PK `dbo.PK_OrderLines` (OrderId, LineNumber) clustered

| # | Column | Type | Null | Identity | Computed | Default |
|---|--------|------|------|----------|----------|---------|
| 1 | OrderId | int | NOT NULL |  |  |  |
| 2 | LineNumber | int | NOT NULL |  |  |  |
| 3 | ProductId | int | NOT NULL |  |  |  |
| 4 | Quantity | int | NOT NULL |  |  |  |
| 5 | UnitPrice | decimal(18,2) | NOT NULL |  |  |  |
| 6 | LineTotal | decimal(29,2) | NULL |  | `([Quantity]*[UnitPrice])` |  |

**`dbo.Orders`**: PK `dbo.PK_Orders` (OrderId) clustered

| # | Column | Type | Null | Identity | Computed | Default |
|---|--------|------|------|----------|----------|---------|
| 1 | OrderId | int | NOT NULL | (1,1) |  |  |
| 2 | CustomerId | int | NOT NULL |  |  |  |
| 3 | CreatedAtUtc | datetime2(7) | NOT NULL |  |  | `(sysutcdatetime())` (DF_Orders_CreatedAtUtc) |
| 4 | Total | decimal(18,2) | NOT NULL |  |  |  |
| 5 | Status | int | NOT NULL |  |  | `((0))` (DF_Orders_Status) |
| 6 | Notes | nvarchar(max) | NULL |  |  |  |

**`dbo.Products`**: PK `dbo.PK_Products` (ProductId) clustered

| # | Column | Type | Null | Identity | Computed | Default |
|---|--------|------|------|----------|----------|---------|
| 1 | ProductId | int | NOT NULL | (1,1) |  |  |
| 2 | CategoryId | int | NOT NULL |  |  |  |
| 3 | Name | nvarchar(200) | NOT NULL |  |  |  |
| 4 | UnitPrice | decimal(18,2) | NOT NULL |  |  |  |
| 5 | StockQuantity | int | NOT NULL |  |  | `((0))` (DF_Products_StockQuantity) |
| 6 | RowVersion | rowversion | NOT NULL |  |  |  |

Defaults and computed expressions are recorded in the form SQL Server stores them (`((0))`, `(sysutcdatetime())`,
`([Quantity]*[UnitPrice])`). `rowversion` is reported under its current name; `sys.types` still calls it `timestamp`. The computed
`LineTotal` is `decimal(29,2) NULL`: int × decimal(18,2) gives precision 18+10+1.

### Foreign keys

| ID | From | To | On delete | On update |
|----|------|----|-----------|-----------|
| `dbo.FK_OrderLines_Orders` | dbo.OrderLines(OrderId) | dbo.Orders(OrderId) | CASCADE | NO_ACTION |
| `dbo.FK_OrderLines_Products` | dbo.OrderLines(ProductId) | dbo.Products(ProductId) | NO_ACTION | NO_ACTION |
| `dbo.FK_Orders_Customers` | dbo.Orders(CustomerId) | dbo.Customers(CustomerId) | NO_ACTION | NO_ACTION |
| `dbo.FK_Products_Categories` | dbo.Products(CategoryId) | dbo.Categories(CategoryId) | NO_ACTION | NO_ACTION |

All four are enabled, trusted and explicitly named.

### Views

**`dbo.vw_OrderSummary`**: OrderId int, Email nvarchar(256), CreatedAtUtc datetime2(7), Status int, LineCount int NULL, Total decimal(18,2)

**`dbo.vw_ProductCatalog`**: ProductId int, ProductName nvarchar(200), CategoryName nvarchar(100), UnitPrice decimal(18,2), StockQuantity int

`LineCount` (a COUNT over a LEFT JOIN) is nullable as far as the catalog is concerned.

### Procedures

| ID | Parameters | What it does |
|----|------------|--------------|
| `audit.usp_LogOrderAction` | @orderId int, @action nvarchar(20) | INSERT audit.OrderAudit |
| `dbo.usp_CancelOrder` | @orderId int | UPDATE Orders, DELETE OrderLines, EXEC audit.usp_LogOrderAction |
| `dbo.usp_CreateOrder` | @customerId int, @productId int, @quantity int, @total decimal(18,2) | INSERT Orders + OrderLines, UPDATE Products, EXEC audit.usp_LogOrderAction |
| `dbo.usp_DeleteCustomer` | @customerId int | DELETE Customers (only without orders) |
| `dbo.usp_GetCustomerOrderStats` | @minOrders int | SELECT with two CTEs (one named `Orders`, shadowing the table), JOIN, correlated EXISTS (added for Layer 3b) |
| `dbo.usp_GetProductById` | @productId int | SELECT Products |
| `dbo.usp_SearchProducts` | @sortColumn sysname, @descending bit, @nameFilter nvarchar(100) | **dynamic SQL** via sys.sp_executesql (SELECT Products) |
| `dbo.usp_UpdateProductPrice` | @productId int, @newPrice decimal(18,2) | UPDATE Products |
| `dbo.usp_UpsertProduct` | @productId int, @categoryId int, @name nvarchar(200), @unitPrice decimal(18,2), @stock int, @resultId int OUTPUT | MERGE Products, OUTPUT parameter |

Parameter defaults (`@stock INT = 0`, `@descending BIT = 0`, `@nameFilter ... = NULL`) are **not** in the catalog. SQL Server only
records them for CLR modules, so they are visible only in the definition text, which a later ScriptDom stage reads.

### Functions

**`dbo.fn_OrderTotal`**(@orderId int): Scalar, returns decimal(18,2)

**`dbo.fn_ProductsInCategory`**(@categoryId int): InlineTableValued, returns TABLE with columns ProductId int, Name nvarchar(200), UnitPrice decimal(18,2)

### Module definitions

For every view, procedure and function, `sys.sql_modules.definition` (trimmed) equals its CREATE batch in `db/SampleShopDb.sql`.
The test locates the batches with ScriptDom.

### Dependencies (sys.sql_expression_dependencies, object level)

| Referencing | Referenced |
|-------------|------------|
| `audit.usp_LogOrderAction` | `audit.OrderAudit` |
| `dbo.fn_OrderTotal` | `dbo.OrderLines` |
| `dbo.fn_ProductsInCategory` | `dbo.Products` |
| `dbo.usp_CancelOrder` | `audit.usp_LogOrderAction` |
| `dbo.usp_CancelOrder` | `dbo.OrderLines` |
| `dbo.usp_CancelOrder` | `dbo.Orders` |
| `dbo.usp_CreateOrder` | `audit.usp_LogOrderAction` |
| `dbo.usp_CreateOrder` | `dbo.OrderLines` |
| `dbo.usp_CreateOrder` | `dbo.Orders` |
| `dbo.usp_CreateOrder` | `dbo.Products` |
| `dbo.usp_DeleteCustomer` | `dbo.Customers` |
| `dbo.usp_DeleteCustomer` | `dbo.Orders` |
| `dbo.usp_GetCustomerOrderStats` | `dbo.Customers` |
| `dbo.usp_GetCustomerOrderStats` | `dbo.OrderLines` |
| `dbo.usp_GetCustomerOrderStats` | `dbo.Orders` |
| `dbo.usp_GetProductById` | `dbo.Products` |
| `dbo.usp_UpdateProductPrice` | `dbo.Products` |
| `dbo.usp_UpsertProduct` | `dbo.Products` |
| `dbo.vw_OrderSummary` | `dbo.Customers` |
| `dbo.vw_OrderSummary` | `dbo.OrderLines` |
| `dbo.vw_OrderSummary` | `dbo.Orders` |
| `dbo.vw_ProductCatalog` | `dbo.Categories` |
| `dbo.vw_ProductCatalog` | `dbo.Products` |

All are written schema-qualified and resolved in this database (not caller-dependent, ambiguous or cross-database).
`dbo.usp_SearchProducts` has **no** rows: its table reference is inside dynamic SQL, and SQL Server does not record references to
system objects such as `sys.sp_executesql`. The self-reference of `dbo.OrderLines` (its computed column naming its own columns) is
omitted.

## SQL module relationships (Layer 3b)

Asserted by `tests/AppGraph.Tests/Database/SampleShopDbRelationshipTests.cs`. Every module definition is parsed with ScriptDom
(`TSql160Parser`). Lines are 1-based within each module definition (`sys.sql_modules.definition`).

### Modules

| Module | Kind | Analyzability |
|--------|------|---------------|
| `audit.usp_LogOrderAction` | Procedure | Full |
| `dbo.fn_OrderTotal` | Function | Full |
| `dbo.fn_ProductsInCategory` | Function | Full |
| `dbo.usp_CancelOrder` | Procedure | Full |
| `dbo.usp_CreateOrder` | Procedure | Full |
| `dbo.usp_DeleteCustomer` | Procedure | Full |
| `dbo.usp_GetCustomerOrderStats` | Procedure | Full |
| `dbo.usp_GetProductById` | Procedure | Full |
| `dbo.usp_SearchProducts` | Procedure | Partial (dynamic SQL at line 12) |
| `dbo.usp_UpdateProductPrice` | Procedure | Full |
| `dbo.usp_UpsertProduct` | Procedure | Full |
| `dbo.vw_OrderSummary` | View | Full |
| `dbo.vw_ProductCatalog` | View | Full |

### READS

| Module | Reads | Lines |
|--------|-------|-------|
| `dbo.fn_OrderTotal` | `dbo.OrderLines` | 6 |
| `dbo.fn_ProductsInCategory` | `dbo.Products` | 6, 7, 8 |
| `dbo.usp_CancelOrder` | `dbo.OrderLines` | 8 |
| `dbo.usp_CancelOrder` | `dbo.Orders` | 7 |
| `dbo.usp_CreateOrder` | `dbo.Products` | 11, 19 |
| `dbo.usp_DeleteCustomer` | `dbo.Customers` | 8 |
| `dbo.usp_DeleteCustomer` | `dbo.Orders` | 9 |
| `dbo.usp_GetCustomerOrderStats` | `dbo.Customers` | 20, 22, 27 |
| `dbo.usp_GetCustomerOrderStats` | `dbo.OrderLines` | 25, 26 |
| `dbo.usp_GetCustomerOrderStats` | `dbo.Orders` | 11, 12, 13, 26, 27 |
| `dbo.usp_GetProductById` | `dbo.Products` | 7 |
| `dbo.usp_UpdateProductPrice` | `dbo.Products` | 8 |
| `dbo.usp_UpsertProduct` | `dbo.Products` | 16 |
| `dbo.vw_OrderSummary` | `dbo.Customers` | 4, 6, 8 |
| `dbo.vw_OrderSummary` | `dbo.OrderLines` | 4, 7 |
| `dbo.vw_OrderSummary` | `dbo.Orders` | 4, 5, 6, 7, 8 |
| `dbo.vw_ProductCatalog` | `dbo.Categories` | 4, 6 |
| `dbo.vw_ProductCatalog` | `dbo.Products` | 4, 5, 6 |

READS includes write targets whose columns are read: `UPDATE dbo.Products … WHERE ProductId = @productId` reads
`Products.ProductId`. In `usp_GetCustomerOrderStats`, line 18 `FROM Orders` is the CTE and produces no edge.

### WRITES

| Module | Writes | Operation | Columns | Line |
|--------|--------|-----------|---------|------|
| `audit.usp_LogOrderAction` | `audit.OrderAudit` | Insert | Action, OrderId | 8 |
| `dbo.usp_CancelOrder` | `dbo.OrderLines` | Delete | (whole rows) | 8 |
| `dbo.usp_CancelOrder` | `dbo.Orders` | Update | Status | 7 |
| `dbo.usp_CreateOrder` | `dbo.OrderLines` | Insert | LineNumber, OrderId, ProductId, Quantity, UnitPrice | 16 |
| `dbo.usp_CreateOrder` | `dbo.Orders` | Insert | CustomerId, Total | 13 |
| `dbo.usp_CreateOrder` | `dbo.Products` | Update | StockQuantity | 19 |
| `dbo.usp_DeleteCustomer` | `dbo.Customers` | Delete | (whole rows) | 7 |
| `dbo.usp_UpdateProductPrice` | `dbo.Products` | Update | UnitPrice | 8 |
| `dbo.usp_UpsertProduct` | `dbo.Products` | Merge | CategoryId, Name, StockQuantity, UnitPrice | 14 |

`usp_UpsertProduct`'s `OUTPUT inserted.ProductId INTO @ids` targets a table variable, so it produces no edge.

### CALLS

| Module | Calls | Line |
|--------|-------|------|
| `dbo.usp_CancelOrder` | `audit.usp_LogOrderAction` (Procedure) | 9 |
| `dbo.usp_CreateOrder` | `audit.usp_LogOrderAction` (Procedure) | 21 |

### Column accesses

| Module | Access | Columns |
|--------|--------|---------|
| `audit.usp_LogOrderAction` | Write Insert | `audit.OrderAudit.Action`, `audit.OrderAudit.OrderId` |
| `dbo.fn_OrderTotal` | Read | `dbo.OrderLines.LineTotal`, `dbo.OrderLines.OrderId` |
| `dbo.fn_ProductsInCategory` | Read | `dbo.Products.CategoryId`, `dbo.Products.Name`, `dbo.Products.ProductId`, `dbo.Products.UnitPrice` |
| `dbo.usp_CancelOrder` | Read | `dbo.OrderLines.OrderId`, `dbo.Orders.OrderId` |
| `dbo.usp_CancelOrder` | Write Update | `dbo.Orders.Status` |
| `dbo.usp_CreateOrder` | Write Insert | `dbo.OrderLines.LineNumber`, `dbo.OrderLines.OrderId`, `dbo.OrderLines.ProductId`, `dbo.OrderLines.Quantity`, `dbo.OrderLines.UnitPrice`, `dbo.Orders.CustomerId`, `dbo.Orders.Total` |
| `dbo.usp_CreateOrder` | Read | `dbo.Products.ProductId`, `dbo.Products.StockQuantity`, `dbo.Products.UnitPrice` |
| `dbo.usp_CreateOrder` | Write Update | `dbo.Products.StockQuantity` |
| `dbo.usp_DeleteCustomer` | Read | `dbo.Customers.CustomerId`, `dbo.Orders.CustomerId` |
| `dbo.usp_GetCustomerOrderStats` | Read | `dbo.Customers.CustomerId`, `dbo.Customers.Email`, `dbo.OrderLines.OrderId`, `dbo.Orders.CustomerId`, `dbo.Orders.OrderId`, `dbo.Orders.Total` |
| `dbo.usp_GetProductById` | Read | `dbo.Products.CategoryId`, `dbo.Products.Name`, `dbo.Products.ProductId`, `dbo.Products.StockQuantity`, `dbo.Products.UnitPrice` |
| `dbo.usp_UpdateProductPrice` | Read | `dbo.Products.ProductId` |
| `dbo.usp_UpdateProductPrice` | Write Update | `dbo.Products.UnitPrice` |
| `dbo.usp_UpsertProduct` | Write Merge | `dbo.Products.CategoryId`, `dbo.Products.Name`, `dbo.Products.StockQuantity`, `dbo.Products.UnitPrice` |
| `dbo.usp_UpsertProduct` | Read | `dbo.Products.ProductId` |
| `dbo.vw_OrderSummary` | Read | `dbo.Customers.CustomerId`, `dbo.Customers.Email`, `dbo.OrderLines.LineNumber`, `dbo.OrderLines.OrderId`, `dbo.Orders.CreatedAtUtc`, `dbo.Orders.CustomerId`, `dbo.Orders.OrderId`, `dbo.Orders.Status`, `dbo.Orders.Total` |
| `dbo.vw_ProductCatalog` | Read | `dbo.Categories.CategoryId`, `dbo.Categories.Name`, `dbo.Products.CategoryId`, `dbo.Products.Name`, `dbo.Products.ProductId`, `dbo.Products.StockQuantity`, `dbo.Products.UnitPrice` |

Which modules write `dbo.Products.StockQuantity`: `usp_CreateOrder` (Update) and `usp_UpsertProduct` (Merge).

### Dynamic SQL

`dbo.usp_SearchProducts` line 12 (`EXEC sys.sp_executesql @sql, …`): one SQL002 warning, Analyzability **Partial**, no edges. Its
`dbo.Products` reference exists only inside the string, which is never inspected.

### Cross-check with sys.sql_expression_dependencies

All 23 (module, object) pairs **agree**: every object the parser resolved is listed by the catalog, and
every catalog dependency was found by the parser. `usp_SearchProducts` agrees trivially: neither side sees inside the dynamic SQL.

### Diagnostics

One: the SQL002 above.

## Code ↔ database links (Layer 3c)

Asserted by `tests/AppGraph.Tests/Links/SampleShopLinkTests.cs` against SampleShopDb. Only compile-time constants are resolved
(the semantic model's constant value). EF Core `FromSql`/`ExecuteSql` holes are always SQL parameters, so their text, with
`@p0…` in place of the holes, is fully known. Member IDs are abbreviated to `Type.Method`.

### EF Core mappings

| Entity | Table | Rule |
|--------|-------|------|
| `SampleShop.Data.Ef.Category` | `dbo.Categories` | DbSetPropertyName |
| `SampleShop.Data.Ef.Customer` | `dbo.Customers` | TableAttribute |
| `SampleShop.Data.Ef.OrderAuditEntry` | `audit.OrderAudit` | FluentToTable |

`Customer` lives on a DbSet named `People`, but its `[Table]` attribute wins. `OrderAuditEntry` lives on `AuditEntries`, but
fluent `ToTable("OrderAudit", "audit")` wins.

### EXECUTES

| Member | Procedure | Technology | Via | Site |
|--------|-----------|------------|-----|------|
| `Ado.OrderAdminCommands.CancelAsync` | `dbo.usp_CancelOrder` | AdoNet | StoredProcedureCommand | OrderAdminCommands.cs:20 |
| `Ef.CatalogRepository.DeleteCustomerAsync` | `dbo.usp_DeleteCustomer` | EfCore | InlineSql | CatalogRepository.cs:31 |
| `OrderRepository.CreateAsync` | `dbo.usp_CreateOrder` | Dapper | StoredProcedureCommand | OrderRepository.cs:24 |
| `ProductRepository.SearchAsync` | `dbo.usp_SearchProducts` | Dapper | StoredProcedureCommand | ProductRepository.cs:42 |

### READS / WRITES

| Member | Access | Object | Columns | Technology | Via | Site |
|--------|--------|--------|---------|------------|-----|------|
| `Ado.OrderAdminCommands.CountOrdersAsync` | Read | `dbo.Orders` | CustomerId | AdoNet | InlineSql | OrderAdminCommands.cs:30 |
| `Ef.CatalogRepository.AddCategoryAsync` | Write Insert | `dbo.Categories` |  | EfCore | EfEntity | CatalogRepository.cs:16 |
| `Ef.CatalogRepository.GetAuditTrailAsync` | Read | `audit.OrderAudit` | Action, AuditId, ChangedAtUtc, OrderId | EfCore | InlineSql | CatalogRepository.cs:26 |
| `Ef.CatalogRepository.GetCategoriesAsync` | Read | `dbo.Categories` |  | EfCore | EfEntity | CatalogRepository.cs:12 |
| `Ef.CatalogRepository.RenameCustomerAsync` | Write Update | `dbo.Customers` | FullName | EfCore | EfEntity | CatalogRepository.cs:21 |
| `OrderRepository.GetByIdAsync` | Read | `dbo.Orders` | CreatedAtUtc, CustomerId, OrderId, Status, Total | Dapper | InlineSql | OrderRepository.cs:16 |
| `ProductRepository.AdjustStockAsync` | Read | `dbo.Products` | ProductId, StockQuantity | Dapper | InlineSql | ProductRepository.cs:36 |
| `ProductRepository.AdjustStockAsync` | Write Update | `dbo.Products` | StockQuantity | Dapper | InlineSql | ProductRepository.cs:36 |
| `ProductRepository.GetAllAsync` | Read | `dbo.Products` | Name, ProductId, StockQuantity, UnitPrice | Dapper | InlineSql | ProductRepository.cs:20 |
| `ProductRepository.GetByIdAsync` | Read | `dbo.Products` | Name, ProductId, StockQuantity, UnitPrice | Dapper | InlineSql | ProductRepository.cs:28 |

Notes:
- **`AdjustStockAsync`** uses SQL folded from `const` concatenation (`"UPDATE " + ProductTable + …`).
- **`GetAuditTrailAsync`**: `FromSql` replaces the mapped table, so there is only the InlineSql read and no EfEntity read.
- **`RenameCustomerAsync`**: the written column comes from `SetProperty(c => c.FullName, …)`.
- **EF reads** carry no columns: EF builds the SELECT list itself.

### Diagnostics (runtime-built SQL: no edge)

| Site | Code | Member |
|------|------|--------|
| Ado/OrderAdminCommands.cs:39 | LINK001 | `Ado.OrderAdminCommands.PurgeAsync` |
| Ef/CatalogRepository.cs:35 | LINK001 | `Ef.CatalogRepository.SearchCustomersAsync` |

## Graph (Layer 4)

Asserted by `tests/AppGraph.Tests/Graph/GraphTests.cs`. Node IDs are the layers' IDs with a kind prefix (`project:`, `package:`,
`namespace:`, `type:`, `member:`, `endpoint:`, `table:`, `view:`, `proc:`, `function:`, `column:`).

### Full graph (code + SampleShopDb): 231 nodes, 481 edges

| Node type | Count | | Edge type | Count |
|-----------|-------|-|-----------|-------|
| Class | 16 | | BINDS_TO | 6 |
| Column | 43 | | CALLS | 67 |
| Controller | 3 | | CONTAINS | 192 |
| Endpoint | 8 | | DEPENDS_ON | 3 |
| Function | 2 | | EXECUTES | 4 |
| Interface | 7 | | EXPOSES | 8 |
| Method | 104 | | IMPLEMENTS | 16 |
| Namespace | 10 | | INHERITS | 4 |
| Package | 7 | | MAPS_TO | 3 |
| Project | 5 | | READS | 87 |
| Repository | 5 | | REFERENCES | 15 |
| Service | 4 | | USES | 46 |
| StoredProcedure | 9 | | WRITES | 30 |
| Table | 6 | | | |
| View | 2 | | | |

How the counts reconcile with earlier layers:
- **Type nodes:** 16 Class + 3 Controller + 7 Interface + 5 Repository + 4 Service = the 35 types of Layer 2a. High-confidence roles
  become the node type; interfaces stay Interface.
- **Method:** 102 members + 2 compiler-synthesized call targets (implicit constructors of `PricingService` and `Ef.Category`).
- **Column:** 29 table columns + 11 view columns + 3 table-valued-function columns.
- **CALLS:** 65 C# (63 to members + 2 synthesized) + 2 SQL procedure calls. External calls are kept in metadata, not as edges.
- **IMPLEMENTS:** 6 type→interface + 10 member→interface member.
- **REFERENCES:** 7 project→package + 4 foreign keys at table level + 4 at column level.
- **CONTAINS:** 10 project→namespace + 34 namespace→type + 1 nested type + 101 type→member + 1 local function + 2 synthesized members
  + 43 columns.

Validation: no duplicate node IDs and no dangling edges. Three layer diagnostics are carried into the graph: SQL002 (dynamic SQL in
`usp_SearchProducts`) and the two LINK001 (runtime-built SQL).

Confidence: all edges are `high`, except `MAPS_TO Category → dbo.Categories` and the EF accesses resolved through it, which are
`medium` (DbSet-name convention).

### Code-only graph (no database): 169 nodes, 304 edges

The same graph without the database layers: no Table, View, StoredProcedure, Function or Column nodes. CALLS 65, CONTAINS 149,
REFERENCES 7, and no EXECUTES, MAPS_TO, READS or WRITES.

### Persistence

- **Round-trip:** writing a scan to SQLite and reading it back yields the identical graph (nodes, edges and diagnostics, byte for
  byte), for both graphs.
- **Versioning:** every scan writes a complete new graph under a new `scan_id`. Two scans of unchanged input store identical node
  and edge sets.
- **Dangling edges:** SQLite's foreign keys reject a dangling edge, and the scan is rolled back.

## Queries (Layer 5)

Asserted by `tests/AppGraph.Tests/Query/QueryTests.cs`. Queries run in memory over one scan. `<ViaInterface>` and
`<ViaImplementation>` mark results that are reached through interface dispatch: possible, but not certain, runtime paths.

| Query | Result |
|-------|--------|
| `callers OrderRepository.CreateAsync` | 1 `OrderService.PlaceOrderAsync` &lt;ViaInterface&gt;; 2 `OrdersController.Place` &lt;ViaInterface&gt; |
| `callers ProductRepository.GetByIdAsync --depth 1` | `OrderService.PlaceOrderAsync`, `ProductService.GetProductAsync`. **Not** `OrderService.GetOrderAsync`, whose call goes through `IOrderRepository`. |
| `callees OrdersController.Place --depth 1` | 3 `PlaceOrderRequest` getters, `IOrderService.PlaceOrderAsync`, `OrderService.PlaceOrderAsync` &lt;ViaImplementation&gt; |
| `callers/callees TextNormalizer.Normalize` | `Collapse` only, and **cycle** `Collapse → Normalize → Collapse` reported (no infinite loop) |
| `dependents IOrderService` | `OrderService` (IMPLEMENTS), `OrdersController` (USES), `Program` (USES: DI type argument) |
| `interfaces OrderRepository` | `IOrderRepository`; `IRepository<TEntity, TKey>` &lt;Inherited&gt; (through `IOrderRepository`) |
| `exposing GET /api/Products` | `ProductsController` (action `GetAll`) |
| `exposing GET /api/health` | `HealthEndpoints`, flagged as a minimal API handler, not a controller |
| `services OrdersController` | `IOrderService` (constructor injection); `OrderService` &lt;ViaDiBinding&gt; |
| `tables OrderRepository` | `dbo.Orders` (Dapper read; insert via `usp_CreateOrder`); `dbo.OrderLines`, `dbo.Products` &lt;ViaProcedure&gt;; `audit.OrderAudit` &lt;ViaProcedure, Indirect&gt; |
| `tables CatalogRepository` | `audit.OrderAudit` (FromSql), `dbo.Categories` (EF read + insert), `dbo.Customers` (EF update; delete via `usp_DeleteCustomer`), `dbo.Orders` &lt;ViaProcedure&gt; |
| `procedures OrdersController.Place` | `dbo.usp_CreateOrder` (depth 3); `audit.usp_LogOrderAction` &lt;Indirect&gt; |
| `affecting dbo.Products.StockQuantity` | `dbo.usp_CreateOrder` (Update), `dbo.usp_UpsertProduct` (Merge) |
| `affecting dbo.OrderLines.Quantity` | `dbo.usp_CreateOrder`; `dbo.usp_CancelOrder` &lt;TableLevel&gt; (its DELETE removes whole rows) |
| `affecting audit.OrderAudit` | `audit.usp_LogOrderAction`; `dbo.usp_CancelOrder`, `dbo.usp_CreateOrder` &lt;Indirect&gt; |

### Full paths: `paths POST /api/orders` (6)

| Table | Access | Through |
|-------|--------|---------|
| audit.OrderAudit | WRITES Insert | … `OrderRepository.CreateAsync` → `usp_CreateOrder` → `audit.usp_LogOrderAction` |
| dbo.OrderLines | WRITES Insert | … `OrderRepository.CreateAsync` → `usp_CreateOrder` |
| dbo.Orders | WRITES Insert | … `OrderRepository.CreateAsync` → `usp_CreateOrder` |
| dbo.Products | READS | … `IRepository.GetByIdAsync` ⇒ `ProductRepository.GetByIdAsync` (inline SQL) |
| dbo.Products | READS | … `OrderRepository.CreateAsync` → `usp_CreateOrder` |
| dbo.Products | WRITES Update | … `OrderRepository.CreateAsync` → `usp_CreateOrder` |

Each path starts with Endpoint → [Controller] `OrdersController.Place` → [Interface] `IOrderService.PlaceOrderAsync` ⇒ [Service]
`OrderService.PlaceOrderAsync` → [Interface] … ⇒ [Repository] …. `GET /api/Products` has one path (`dbo.Products READS`).
`GET /api/health` and `GET /Status/Version/{id?}` have none.

### Impact analysis

- **`impact ProductRepository.GetByIdAsync`**:
  - Endpoints: `GET /api/Products/{id:int}`, `POST /api/orders`.
  - Controllers: `OrdersController`, `ProductsController`.
  - Services: `OrderService`, `ProductService`.
  - Repository: `ProductRepository`.
  - Methods: `OrderService.PlaceOrderAsync`, `ProductService.GetProductAsync`, `OrdersController.Place`, `ProductsController.GetById`.
- **`impact dbo.Products.StockQuantity`**:
  - Endpoints: `GET /api/Products`, `GET /api/Products/{id:int}`, `POST /api/orders`.
  - Procedures: `usp_CreateOrder`, `usp_GetProductById`, `usp_UpsertProduct`. View: `vw_ProductCatalog`.
  - 10 methods.
  - **Unknown: `dbo.usp_SearchProducts`**, which reads `dbo.Products` only inside dynamic SQL: listed for review, neither claimed nor ruled out.
- **`impact PricingService --depth 1`**: `OrderService`, affected through the DI binding `IPricingService → PricingService`;
  `Program` and `PricingServiceTests` (USES).

## Reports (Layer 6)

Snapshots: `tests/AppGraph.Tests/Reports/Snapshots/` (`code.*` = code-only graph, `full.*` = code + SampleShopDb), each as `.md` and `.json`.
They are written from a stored scan with a fixed header (scan 1, 2026-11-09T10:00:00Z, `fixtures/SampleShop/SampleShop.sln`).
Exact values also asserted in `ReportTests.cs`:

| Report | Key facts |
|--------|-----------|
| Summary | 5 projects, 0 skipped; 35 types (28 non-interface: 23 Class, 2 Record, 2 RecordStruct, 1 Enum; 7 Interface); 104 members (49 Method, 16 Constructor, 36 Property, 1 LocalFunction, 2 Synthesized: `Category()` and `PricingService()` implicit constructors) |
| Dependencies | 3 project dependencies, 7 package references, 56 class dependencies, 6 DI bindings; 1 cycle: Method `TextNormalizer.Collapse ↔ Normalize`. `OrderService.GetOrderAsync → IRepository.GetByIdAsync` (receiver `IOrderRepository`) may dispatch only to `OrderRepository.GetByIdAsync` |
| API | 3 controllers, 8 endpoints, 8 services (4 interfaces + 4 classes). `POST /api/orders` reaches services OrderService, PricingService, SqlConnectionFactory; repositories OrderRepository, ProductRepository; tables audit.OrderAudit, dbo.OrderLines, dbo.Orders (WRITES Insert), dbo.Products (READS, WRITES Update). `GET /api/pricing/quote` (lambda in `Program.<Main>$`) is **not traced** |
| Database | 6 tables, 2 views, 9 procedures, 2 functions, 43 columns, 4 foreign keys, 3 EF mappings, 14 C# data accesses; 8 objects not referenced by code. Gaps: `usp_SearchProducts` (dynamic SQL), 2 run-time SQL strings, 3 medium-confidence EF edges |
| Impact `ProductRepository.GetByIdAsync` (code only) | Controller 2, Service 2, Repository 1, StoredProcedure 0, Table 0, Endpoint 2, Method 4 |
| Impact `dbo.Products.StockQuantity` | Controller 2, Service 2, Repository 2, StoredProcedure 3, Table 0, Endpoint 3, Method 10, View 1; Unknown: `dbo.usp_SearchProducts` |

The generated test entry point (`AutoGeneratedProgram`) is excluded from the graph and appears in every report's coverage section as CODE010 (Info).

## Frontend workspace (Layer 7a)

`ui/` is a real Angular 21 workspace (`npm install` then `npx ng build`, in both configurations). Asserted by
`tests/AppGraph.Tests/Frontend/FrontendDiscoveryTests.cs`:

| Item | Value |
|------|-------|
| Workspace | id `ui`, Angular, angular.json version 1 |
| Versions | @angular/core declared `21.0.0`, installed `21.0.0`; TypeScript declared `5.9.3`, installed `5.9.3` |
| Project | `sampleshop-ui`: application, root `""`, sourceRoot `src`, prefix `app`, builder `@angular/build:application`, tsConfig `tsconfig.app.json`, entry `src/main.ts`, default configuration `production` |
| Configurations | `development` (replaces `src/environments/environment.ts` with `src/environments/environment.development.ts`), `production` (no replacements) |
| API base URL | production `/api`, development `https://localhost:5001/api` (used from Stage 7e) |
| Source files (19) | everything under `src/**/*.ts` except specs (listed in `FrontendDiscoveryTests`) |
| Diagnostics | none |

## Frontend symbols (Layer 7b)

Asserted by `tests/AppGraph.Tests/Frontend/FrontendSymbolTests.cs`. 21 symbols: 12 Angular classes, 2 interfaces,
1 enum, 1 type alias, 5 exported variables (`appConfig`, `routes`, `errorInterceptor`, both `environment`s).
Symbol IDs are `<file>#<name>`, e.g. `src/app/products/product-list.ts#ProductList`; members `…#ProductList.open`.

| Class | Angular | Key metadata |
|-------|---------|--------------|
| App | Component | `app-root`, standalone (default), `app.html`, imports RouterOutlet, RouterLink |
| LegacyBanner | Component | `app-legacy-banner`, **standalone: false** (explicit), inline template |
| LegacyModule | NgModule | declares and exports LegacyBanner, imports CommonModule |
| PlaceOrder | Component | `app-place-order`, imports QuantityPicker; `@Input productId`, `@Output placed` |
| ProductCard | Component | `app-product-card`, **decorator imported as `NgComponent`** (still Angular), inline template, imports CurrencyPipe, HighlightDirective |
| ProductDetail | Component | `app-product-detail`, standalone: true (explicit), imports CurrencyPipe, RouterLink; `@Input id`; constructor-injected ProductService; `ngOnInit` hook |
| ProductList | Component | `app-product-list`, `product-list.html` + `product-list.css`, imports ProductCard, PricePipe |
| OrderService | Injectable | providedIn root; constructor parameter property `http: HttpClient` |
| ProductService | Injectable | providedIn root; `inject(HttpClient)` |
| HighlightDirective | Directive | `[appHighlight]`, exportAs `appHighlight`, two `@HostListener`s |
| PricePipe | Pipe | name `price`, **pure: false** |
| QuantityPicker | Component | `app-quantity-picker`, signal APIs `model`, `input.required`, `output` |

Angular 21's own compiler compiles the aliased `NgComponent` as a component, but its NG8110 check for signal inputs does
not follow the alias, so ProductCard uses `@Input`/`@Output`.

Stage 7c added AdminDashboard, AdminOrders, NotFound (components), AuthService (providedIn root), `adminGuard` and
`ADMIN_ROUTES`: 25 files, 27 symbols.

## Frontend relationships (Layer 7c)

Asserted by `tests/AppGraph.Tests/Frontend/FrontendRelationshipTests.cs`.

- **Bootstrap:** `bootstrapApplication(App, appConfig)` in `src/main.ts`.
- **Injections (12):** constructor (`ProductDetail ← ProductService`, `OrderService ← HttpClient`, `PricePipe ← LOCALE_ID` via
  `@Inject`) and `inject()` (fields of ProductList, PlaceOrder, ProductService, AdminDashboard, HighlightDirective; and
  inside the functional `adminGuard`: AuthService, Router).
- **Calls (53 caller→target pairs, none unresolved).** Between workspace code: `ProductList.ngOnInit → ProductService.getProducts`,
  `ProductDetail.ngOnInit → ProductService.getProduct`, `PlaceOrder.submit → OrderService.placeOrder`,
  `adminGuard → AuthService.isAdmin`. HTTP: `ProductService.getProducts/getProduct → HttpClient.get`,
  `OrderService.placeOrder → HttpClient.post` (package `@angular/common`).

| Route | Shows |
|-------|-------|
| `/` | redirect → `/products` (pathMatch full) |
| `/products` | ProductList (title "Products") |
| `/products/:id` | ProductDetail |
| `/orders/new/:productId` | lazy `PlaceOrder` |
| `/admin` | lazy children `ADMIN_ROUTES`, `canActivate: adminGuard` |
| `/admin` (`route:/admin#2`) | AdminDashboard (empty-path child) |
| `/admin/orders` | AdminOrders |
| `/admin/stock` | redirect `orders` → `/admin/orders` |
| `/**` | NotFound |

| Navigation | Pattern | Route |
|------------|---------|-------|
| `AdminDashboard.openOrders` (navigateByUrl) | `/admin/orders` | `/admin/orders` |
| `PlaceOrder.submit` (navigate) | `/products` | `/products` |
| `ProductList.open` (navigate) | `/products/{productId}` | `/products/:id` |

## Frontend templates (Layer 7d)

Asserted by `tests/AppGraph.Tests/Frontend/FrontendTemplateTests.cs`. 11 templates (4 files, 7 inline), all parsed with
Angular's compiler, no errors. Stage 7d added `RecentlyViewed` (not rendered anywhere) and `*ngIf`/`uppercase` in
LegacyBanner (26 files, 28 symbols).

| Template of | Uses (selector match in scope) | Calls | Pipes |
|-------------|--------------------------------|-------|-------|
| App | RouterLink (`<a>`), RouterOutlet | | |
| AdminDashboard | RouterLink, RouterOutlet | `openOrders` (click) | |
| LegacyBanner | NgIf (`*ngIf`, via LegacyModule → CommonModule) | | `uppercase` → UpperCasePipe |
| PlaceOrder | QuantityPicker (inputs `max`, `value`; output `valueChange` from `[(value)]`) | `submit` (click) | |
| ProductCard | HighlightDirective (`[appHighlight]` on `<div>`) | `selected.emit` (click) | `currency` → CurrencyPipe |
| ProductDetail | RouterLink | | `currency` |
| ProductList | ProductCard (input `product`, output `selected`) | `open` (selected) | `price` → PricePipe |
| QuantityPicker | | `change` (click, lines 7 and 9) | |
| RecentlyViewed | RouterLink | | |

| routerLink in | Pattern | Route |
|---------------|---------|-------|
| App | `/products` | `/products` |
| AdminDashboard | `orders` → `/admin/orders` (relative to `/admin`, the route that renders it) | `/admin/orders` |
| ProductDetail | `/orders/new/{product.productId}` | `/orders/new/:productId` |
| RecentlyViewed | `details` | not resolved: rendered by no route (FE134) |

## Frontend → backend links (Layer 7e)

Asserted by `tests/AppGraph.Tests/Frontend/FrontendHttpTests.cs`. Stage 7e added `getQuote`, `getCategories`,
`OrderService.getOrder`, a URL-rewriting `apiVersionInterceptor` (FE152) and a `fetch` in `checkHealth` (28 files).
URLs are folded per build configuration: development `https://localhost:5001/api/...`, production `/api/...`.

| Frontend call | Method + path | Backend endpoint | Status |
|---------------|---------------|------------------|--------|
| `checkHealth` (fetch) | GET `/api/health` | - | not linked (FE153) |
| `OrderService.placeOrder` | POST `/api/orders` | `POST /api/orders` | High |
| `OrderService.getOrder` | GET `/api/orders/{id}` | `GET /api/orders/{id:int}` | Medium: a `string` id against `{id:int}` |
| `ProductService.getProducts` | GET `/api/Products` | `GET /api/Products` | High |
| `ProductService.getProduct` | GET `/api/Products/{id}` | `GET /api/Products/{id:int}` | High (`number` id) |
| `ProductService.getQuote` | GET `/api/pricing/quote` (query dropped) | `GET /api/pricing/quote` | High |
| `ProductService.getCategories` | GET `/api/Categories` | - | unmatched (FE151) |

Both configurations reach the same endpoints (no FE154). Every link notes the URL-rewriting interceptor.

## Frontend in the graph (Layer 7f)

Asserted by `tests/AppGraph.Tests/Graph/FrontendGraphTests.cs`, building the code-only backend graph (169 nodes / 304 edges)
with the UI and its links: **258 nodes, 436 edges**, no GRAPH001-003 diagnostics.

| Frontend nodes (89) | | Frontend edges (132) | |
|---|---|---|---|
| FrontendApp | 1 | CONTAINS | 88 |
| Component | 11 | CALLS (code + `template:<event>`) | 9 |
| ClientService | 3 | CALLS_API (→ backend endpoints) | 5 |
| Directive / Pipe / NgModule | 1 / 1 / 1 | USES (imports, pipes, declarations/exports, guard) | 8 |
| ClientRoute | 9 | ROUTES_TO (component, lazy, redirect) | 8 |
| Class (enum) / Interface (incl. type alias) | 1 / 3 | NAVIGATES (navigate, routerLink) | 6 |
| Method (members, functions) | 50 | INJECTS | 4 |
| Variable | 8 | RENDERS / BOOTSTRAPS | 3 / 1 |

CALLS_API: `OrderService.getOrder → GET /api/orders/{id:int}` (medium), `OrderService.placeOrder → POST /api/orders`,
`ProductService.getProduct → GET /api/Products/{id:int}`, `ProductService.getProducts → GET /api/Products`,
`ProductService.getQuote → GET /api/pricing/quote` (high). Unlinked calls (`getCategories`, the `checkHealth` fetch) stay in their
method's `http` metadata. IDs: `fe-app:ui|sampleshop-ui`, `fe:ui|src/app/…#Name[.member]`, `fe-route:ui|/full/path`.
Graph schema version 2: scans record `frontend_path` and `frontend_configuration` (version 1 databases are migrated).

## Queries and reports across the stack (Layer 7g)

Asserted by `tests/AppGraph.Tests/Query/StackQueryTests.cs` (backend code-only graph + UI) and the snapshots
`stack.frontend.*`, `stack.api.*`.

| Query | Result |
|-------|--------|
| `impact ProductRepository.GetByIdAsync` (backend) | screens `/products/:id`, `/orders/new/:productId`; components ProductDetail, PlaceOrder; client services ProductService, OrderService; frontend methods `getProduct`, `ProductDetail.ngOnInit`, `placeOrder`, `PlaceOrder.submit` (through GET /api/Products/{id:int} and POST /api/orders, flagged ViaHttp) |
| `impact QuantityPicker` | PlaceOrder (renders it), screen `/orders/new/:productId` |
| `impact ProductService.getProduct` | `ProductDetail.ngOnInit`, ProductDetail, ProductService, screen `/products/:id` |
| `impact AuthService` | `adminGuard` (injects it), screen `/admin` (guarded) |
| `impact /admin` (route) | child routes `/admin#2`, `/admin/orders`, `/admin/stock`; AdminDashboard and `openOrders` (navigate there) |
| `impact PricingService.CalculateTotal(decimal, int)` | screen `/orders/new/:productId`; `TextNormalizer.Normalize` reaches no frontend |
| `paths /products/:id` | ROUTES_TO ProductDetail → ngOnInit → ProductService.getProduct → CALLS_API GET /api/Products/{id:int} (high) |
| `paths /` | redirect /products → ProductList → getProducts → GET /api/Products |
| `screens GET /api/Products` | `/products`, `/` |
| `api-calls ProductDetail` / `OrderService.getOrder` | GET /api/Products/{id:int} (high) / GET /api/orders/{id:int} (medium) |
| `unused-endpoints` | ANY /Status/Index/{id?}, GET /Status/Version/{id?}, GET /api/health (called only by fetch, not linked) |

Reports: the new **frontend** report (apps, 9 screens with endpoints and tables, 13 components/directives/pipes,
3 services with their HTTP calls, 7 HTTP calls, 3 unused endpoints, coverage); the **API** report gains "Called by
frontend" (e.g. `GET /api/orders/{id:int}`: `OrderService.getOrder (medium)`). Summary and Dependencies stay backend-only.

## Context pack for AI agents (Layer 7h)

Asserted by `tests/AppGraph.Tests/Reports/ContextPackTests.cs` and the snapshots `pack.*` (backend code-only + UI):
`index.md` plus 8 feature files: `admin`, `orders`, `products`, `root` (frontend), `api-healthendpoints`, `api-orders`
(`GET /api/orders/{id:int}`, called only by `ui.OrderService.getOrder`, which no screen reaches), `api-program`
(`GET /api/pricing/quote`, lambda handler, called by `ui.ProductService.getQuote`), `api-status`. About 2,400
estimated tokens for the whole stack; every feature file within the 2000-token budget.

Edge cases live in `fixtures/FrontendEdgeCases` (see its README): comments and trailing commas in angular.json and
tsconfig, `extends`, a library declared with `targets`, files reached through imports outside the include pattern, a
spec file excluded, and FE103/FE105/FE106/FE107/FE108/FE109/FE112/FE114.

## Non-project content (for later stages)

- `db/`: SampleShopDb create script, read-only login script, deploy script and README (see "Database (Layer 3a)").
- `src/SampleShop.Api/appsettings.json`: connection string `ConnectionStrings:SampleShop`.
