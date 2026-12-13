# AppGraph: how to use it and how to read its output

AppGraph reads an Angular frontend, a .NET solution and its SQL Server database and builds one **knowledge graph** of
the application: screens, components, services, endpoints, classes, methods, tables and procedures, and how they connect
(which screen calls which endpoint, which endpoint reaches which table, what a change would affect).

## Quick start

```sh
cd /Users/pratikadhav/CWD/AppGraph

# 1. once: say what to scan (writes appgraph.json; leave the password out)
./appgraph init --solution /path/to/MyApp.sln --frontend /path/to/my-app-ui \
    --db "Server=localhost,1433;Database=MyDb;User Id=sa;TrustServerCertificate=True"

# 2. every new terminal: the database password (or put this line in ~/.zshrc)
export APPGRAPH_SQL_PASSWORD='<password>'

# 3. check the setup, then scan
./appgraph doctor
./appgraph scan
```

The scan ends by printing the run folder and the two files to open first: `reports/summary.md` (for you) and
`context/index.md` (for an AI coding agent).

| Command | What it does |
|---|---|
| `./appgraph scan` (the default) | Analyzes everything into a new run folder `out/<App>_<yyyyMMddHHmmss>/` |
| `./appgraph doctor` | Checks .NET, the solution, the database connection, Node, the frontend; prints the fix for each problem |
| `./appgraph init ...` | Writes or updates `appgraph.json` |
| `./appgraph query ...` | Asks questions of the latest scan (section 6) |
| `./appgraph report ...` | (Re)writes reports, including impact reports (section 7) |
| `./appgraph help` | All commands and options |

`./appgraph` is a small launcher: it builds AppGraph when its sources changed and installs the frontend analyzer the
first time, so there is no separate build step. It works from any folder (`/Users/pratikadhav/CWD/AppGraph/appgraph scan`).

---

## 1. Setup

### Prerequisites
- .NET SDK 10 (`dotnet --list-sdks`).
- The solution must be **SDK-style .NET 6+** projects; run `dotnet restore` on it once (`doctor` says if needed).
- Database: a reachable SQL Server and a **SQL login** (user name + password), or Integrated Security on Windows.
- Frontend: **Node.js 18+**, and the Angular app's own `node_modules` (`npm install` in the app folder). AppGraph
  reads it for type information; it never builds or runs the app.

### Configuration: `appgraph.json`

```jsonc
{
  "solution": "/Users/pratikadhav/CWD/AngularDotnet/OnlineCourse.API/OnlineCourse.API.sln",
  "frontend": "/Users/pratikadhav/CWD/AngularDotnet/online-course-ui",   // the folder with angular.json; omit = no frontend
  "frontendConfiguration": "development",   // whose environment file decides the API base URL for HTTP links
  "database": "Server=localhost,1433;Database=OnlineCourseDB;User Id=sa;TrustServerCertificate=True", // omit = no database
  "passwordVariable": "APPGRAPH_SQL_PASSWORD", // environment variable holding the password
  "output": "out"                           // where run folders go
}
```

- AppGraph uses the `appgraph.json` in the current folder or a parent folder, else the one in the AppGraph folder.
  `--config <file>` picks another one (e.g. `--config fixtures/SampleShop/appgraph.json` scans the SampleShop fixture).
- Relative paths in the file are relative to the file's folder, so results always land in the same `out/`.
- Comments are allowed; a misspelled setting is an error (it is never silently ignored).
- **The password is never stored in the file.** It is read from `APPGRAPH_SQL_PASSWORD` at scan time. Without it the
  database part is skipped, and the scan says so and how to fix it.

### Options for one run (override `appgraph.json`)

| Option | Effect |
|---|---|
| `--solution <path>` / `--frontend <path>` | Another solution / Angular workspace |
| `--configuration <name>` | Angular build configuration for HTTP links, e.g. `production` |
| `--db "<connection string>"` | Another database (without the password) |
| `--no-db` / `--no-frontend` | Skip that part |
| `--output <folder>` | Another results folder |
| `--verbose` | Also print every layer's full tables during the scan |
| `--config <file>` | Use another config file |
| `--password-variable <name>` | Read the password from another environment variable |

### Scanning another application
- **Switch for good:** `./appgraph init --solution <other.sln> --frontend <other-ui> --db "<connection string>"` updates
  `appgraph.json` (settings you don't pass are kept).
- **Just once:** `./appgraph scan --solution <other.sln> --no-frontend --no-db`.
- **Several apps side by side:** one config file each, e.g. `./appgraph --config configs/shop.json scan`.
- **Backend only:** leave `"frontend"` and/or `"database"` out of the file (or pass `--no-frontend` / `--no-db`).
- Each app gets its own run folders (`out/<App>_...`); `query`/`report` use the newest scan of any app unless you pass
  `--run <folder>`.

### Is it safe to point at a real database?
Yes. AppGraph only reads the **schema**: tables, columns, keys, and the definitions of views, procedures and functions.
It never reads table rows and never executes procedures, so table size does not matter and nothing is changed.
Even so, a read-only login is the better habit. It needs only:

```sql
GRANT VIEW DEFINITION TO <login>;
GRANT SELECT ON sys.sql_expression_dependencies TO <login>;
```

---

## 2. Running it

```sh
./appgraph scan
```

### What the scan prints
One line per step, then a summary:

```
  ✓ projects       4
  ✓ code           analyzed (types, members, calls, API surface)
  ✓ database       OnlineCourseDB
  ✓ frontend       online-course-ui
  ✓ graph          512 nodes, 943 edges
  ✓ reports        5 reports + AI context pack (~3514 tokens)

What was found
  backend   4 projects, 2 controllers, 5 endpoints
  database  13 tables, 0 views, 0 procedures; code reads 12 / writes 0 (incl. procedures)
  frontend  8 routes, 11 components, 3 services; 4 HTTP calls linked to endpoints

Diagnostics: 0 errors, 53 warnings, 14 info
  ! FE135 ×2, e.g. routerLink to '/course/browse' in the template of 'Category' matches no route.
  ...
Done in 5s. Results: /Users/pratikadhav/CWD/AppGraph/out/OnlineCourse_20261129181344
```

- `✓` done, `!` done with something skipped or worth knowing, `✗` failed (see the diagnostics).
- Diagnostics are grouped by code with one example each; every single one is in the reports' "Coverage and
  diagnostics" section and in the JSON files.
- `--verbose` prints the full per-layer tables as well (projects, types, endpoints, tables, links, routes, HTTP calls).

Exit code `0` = success; `1` = at least one **Error** diagnostic (the output may be incomplete; see the reports'
coverage sections); `2` = wrong usage or missing input (the message says what to fix). `doctor` exits `1` when any
check is `✗`.

---

## 3. Where the output goes

Every scan creates its own folder, so runs never overwrite each other:

```
out/
├── latest-run.txt                    the newest completed run (used by query/report by default)
├── OnlineCourse_20261124101530/      <AppName>_<yyyyMMddHHmmss>, local start time of the scan
│   ├── inventory.json
│   ├── code.json
│   ├── relationships.json
│   ├── api.json
│   ├── database.json                 (only when the database was analyzed)
│   ├── sql-relationships.json        (only when the database was analyzed)
│   ├── links.json                    (only when the database was analyzed)
│   ├── frontend.json                 the Angular frontend: workspace and symbols (Layer 7)
│   ├── frontend-links.json           frontend HTTP calls linked to backend endpoints (Layer 7e)
│   ├── appgraph.db
│   ├── context/                      the context pack for AI coding agents (section 11)
│   │   ├── index.md
│   │   └── features/<feature>.md
│   └── reports/
│       ├── summary.md / .json
│       ├── dependencies.md / .json
│       ├── api.md / .json
│       ├── database.md / .json
│       ├── frontend.md / .json
│       └── impact-<target>.md / .json   (created by `report impact ...`)
└── OnlineCourse_20261124101530_1/    a second scan started in the same second gets _1, _2, ...
```

- **AppName** is the solution file name up to its first dot (`OnlineCourse.API.sln` → `OnlineCourse`).
- `latest-run.txt` is only updated after a scan has fully written its graph, so a failed scan never becomes the default.
- Old run folders can be deleted at any time; nothing else depends on them.

### Which file should I open?

| I want to... | Open |
|---|---|
| Get an overview of the application | `reports/summary.md` |
| See endpoints, controllers and what each endpoint reaches | `reports/api.md` |
| See screens, components, services and every frontend HTTP call | `reports/frontend.md` |
| See tables, procedures and which code touches them | `reports/database.md` |
| See project/class/method dependencies and cycles | `reports/dependencies.md` |
| Know what a change would affect | `./appgraph report impact <name>` → `reports/impact-<name>.md` |
| Check what AppGraph could **not** analyze | The "Coverage and diagnostics" section at the end of any report |
| Ask ad-hoc questions | `./appgraph query ...` (section 6) |
| Process results with a script or another tool | The `.json` files |

Markdown files read best in a preview: open in VS Code and press `Cmd+Shift+V`.

---

## 4. The reports (`reports/*.md`)

Every report starts with the **scan header** and ends with **Coverage and diagnostics**.

### Scan header (top of every report)

| Column | Meaning |
|---|---|
| Scan | Scan number inside this run's `appgraph.db` (always 1 with one folder per run) |
| Started / Completed | UTC times of the scan |
| Solution | The solution that was analyzed |
| Database | The database that was analyzed, or `(none)` if the database was skipped |
| Schema | Version of the graph storage format |
| Nodes / Edges | Size of the graph |

When a frontend was scanned, the line below the header names its folder and the build configuration used to link its
HTTP calls (e.g. "HTTP calls are linked to backend endpoints with the **development** build configuration").

### Coverage and diagnostics (bottom of every report)
**Read this first on a real application.** AppGraph never silently skips anything. Whatever it could not analyze is listed here.

- **Not analyzed, or analyzed only partly**: one row per gap, with the reason. Typical gaps:

  | Area | Meaning |
  |---|---|
  | Project | A project was skipped (e.g. not SDK-style); its code is missing from every report |
  | Generated code | Compiler/tool-generated code was deliberately left out |
  | Compiler-synthesized member | e.g. an implicit default constructor: a call target with no source |
  | External calls | Calls into framework/NuGet code are counted but not followed |
  | Unresolved calls | Dynamic, delegate or reflection calls whose target cannot be known statically |
  | Lambda handler | A minimal-API endpoint written as a lambda; its calls cannot be separated from the enclosing method, so it is "not traced" |
  | Interface dispatch | Calls through interfaces are followed to the in-solution implementations (see "Flags" below) |
  | Dynamic SQL | A procedure builds SQL at run time (`sp_executesql`, `EXEC(@sql)`); what it reads/writes is unknown |
  | SQL built at run time | C# code concatenates SQL strings; no link to tables was recorded |
  | Inferred by convention | EF Core mappings found by naming convention (medium confidence) |
  | Database | No database was analyzed in this scan |

- **Diagnostics**: the raw messages from the analysis layers: `Layer`, `Severity` (Error / Warning / Info), `Code`
  (e.g. `SQL002`, `LINK001`, `CODE010`), `Message`, `Location` (file:line or object:line). An **Error** means part
  of the analysis failed (for example a project did not load); Warnings and Info are explanations, not failures.

### `summary.md`: Solution Summary
| Section | What it shows |
|---|---|
| Totals | Counts of projects (analyzed/skipped), namespaces, types by kind, members by kind, endpoints, packages |
| Projects | Per project: kind, target frameworks, source files, and how many namespaces/classes/interfaces/members it has |
| Classes | Every non-interface type (classes, records, structs, enums: see **Kind**), its **Role** (Controller / Service / Repository, if classified), namespace, project, access, modifiers, member count, file:line |
| Interfaces | Every interface, its role hint (e.g. an interface bound to a service in DI is a Service), file:line |
| Methods | Every member grouped by type: methods, constructors, properties, local functions; `Synthesized` = generated by the compiler |

### `dependencies.md`: Dependency Report
| Section | What it shows |
|---|---|
| Project dependencies | Project → project references |
| Package references | NuGet packages per project, with versions |
| Class dependencies | Type → type: `USES` (with how: Field, ConstructorInjection, Parameter, ReturnType, ...), `INHERITS`, `IMPLEMENTS`. Only types inside the solution |
| Coupling | Per type: how many solution types it depends on, and how many depend on it. High numbers = central or heavily coupled types |
| DI bindings | `services.AddScoped<IX, X>()` style registrations: interface → implementation, lifetime, where registered |
| Method dependencies | Every call between solution members: caller, kind (Invocation, PropertyGet, ObjectCreation, ...), callee, **Receiver** (the static type the call goes through), number of call sites, **Possible targets** (implementations the call may reach at run time) |
| Cycles | Groups of projects, types or methods that depend on each other in a loop (e.g. mutual recursion) |

### `api.md`: API Report
| Section | What it shows |
|---|---|
| Controllers | Each controller, its route templates, its endpoints, the services it uses (`(DI binding)` = the implementation DI binds the interface to), and why it was classified as a controller |
| Endpoints | HTTP method, full route, source (`AttributeRoute`, `ConventionalRoute`, `MinimalApi`), handler method, and the **services, repositories and tables the endpoint reaches** through its calls. `not traced` = lambda handler (see Coverage). With a frontend: **Called by frontend**, the frontend methods calling it |
| Services | Each service class or service interface, what DI binds it to, who uses it, and why it was classified as a service |

### `database.md`: Database Report
| Section | What it shows |
|---|---|
| Totals | Counts of tables, views, procedures, functions, columns, foreign keys, EF mappings, C# data accesses, partly analyzable modules, unreferenced objects |
| Tables | Per table: primary key, **Read by** / **Written by** (procedures, views and C# methods, with the operation: Insert, Update, Delete, Merge), and every column with type, nullability and notes (PK, identity, computed, default, `FK -> table.column`) |
| Views | What each view reads, who reads it, its columns |
| Stored procedures / Functions | Parameters, what each reads, writes and calls, and who executes it (C# methods or other procedures). **Analyzability** `Partial` = contains dynamic SQL |
| Foreign keys | From table → to table, columns, ON DELETE / ON UPDATE rules |
| EF Core entity mappings | C# entity class → table, how the mapping was found, confidence |
| C# data access | Every C# method that executes a procedure or reads/writes a table: technology (AdoNet, Dapper, EfCore), how (InlineSql, StoredProcedureCommand, EfEntity), confidence |
| Not referenced by code | Database objects that no analyzed C# code reaches (directly, through EF, or through the procedures it executes). Candidates for dead objects, or for code AppGraph could not see (check Coverage) |

### `frontend.md`: Frontend Report
Only when a frontend was scanned.

| Section | What it shows |
|---|---|
| Apps | Each Angular project: builder, Angular version, build configurations (and their file replacements), the default one |
| Screens | Every route: what it shows (component, or `redirect -> ...`), guards, and **down the stack**: the backend endpoints it calls (with confidence) and the tables those reach |
| Components | Every component, directive and pipe: kind, selector (or pipe name), template file, what it renders and which pipes it uses, what it injects, which routes or components show it |
| Services | Frontend services: `providedIn`, the HTTP calls they make, who injects them |
| HTTP calls | Every HTTP call: caller, method, URL (as resolved for the build configuration), the endpoint it reaches, **Status** (`Linked`, `Unmatched` = no backend route matches, `MethodMismatch`, `Unresolved` = URL built at run time, `NotLinked` = fetch), and **Why** for medium confidence |
| Backend endpoints no frontend code calls | Endpoints no HTTP call reaches: unused, called by another client, or called in a way AppGraph cannot see |

Tip: an `Unmatched` call is either a frontend bug or a missing endpoint (in OnlineCourse: `GET /api/Course/Instructors`).
An `FE154` info means the URL differs per build configuration (in OnlineCourse, `production` has no `/api` prefix).

### `impact-<target>.md`: Impact Analysis
Created with `./appgraph report impact <name or ID>`. It answers "if I change this method / class / table / column /
procedure, what may break?"

| Section | What it shows |
|---|---|
| Target | The node analyzed, and the depth limit |
| Counts | Affected Controllers, Services, Repositories, StoredProcedures, Tables (always shown, even when 0), then the other types (Endpoints, Methods, Views, Columns, ...) |
| One section per type | Each affected node with **Depth** (number of hops from the target), **Flags**, **Why** (how it was reached), then the **Paths** that explain each result |
| Unknown | Modules that could not be fully analyzed (dynamic SQL): **neither claimed nor ruled out**, so check them by hand |
| Cycles | Loops met during the analysis |

---

## 5. How to read paths and flags

### Paths
A path explains *why* a result is there. It starts at the target and follows the graph:

```
dbo.Products.StockQuantity <-READS- ProductRepository.GetAllAsync() -IMPLEMENTS-> IProductRepository.GetAllAsync()
  <-CALLS- ProductService.GetProductsAsync() ... <-CALLS- ProductsController.GetAll() -EXPOSES-> GET /api/Products
```

- `A -EDGE-> B`: A has the relationship to B (A CALLS B, A IMPLEMENTS B, A EXPOSES B).
- `A <-EDGE- B`: B has the relationship to A, walked backwards (B READS A, B CALLS A).

Read it as: *GetAllAsync reads the column; it implements IProductRepository.GetAllAsync, which ProductService calls,
which the controller calls, which exposes `GET /api/Products`.*

### Relationship (edge) types
| Edge | Meaning |
|---|---|
| CONTAINS | Project → namespace → type → member; table → column |
| DEPENDS_ON | Project references project |
| REFERENCES | Project references a NuGet package; table/column → table/column foreign key |
| INHERITS / IMPLEMENTS | Base class / interface (types and their members) |
| OVERRIDES | Method overrides a base method |
| CALLS | Method calls method; procedure calls procedure |
| USES | Type uses another type (field, parameter, constructor injection, ...) |
| BINDS_TO | DI registration: interface → implementation |
| EXPOSES | Method (action/handler) → API endpoint |
| EXECUTES | C# method → stored procedure |
| READS / WRITES | Code or SQL → table/view/column (WRITES includes the operation) |
| MAPS_TO | EF Core entity → table |
| INJECTS | Frontend: a class or function receives a service through Angular DI |
| RENDERS | Frontend: a template uses a component or directive (bound inputs/outputs in metadata) |
| ROUTES_TO | Frontend: a route shows a component (key `component`/`lazy`) or redirects to a route (`redirect`) |
| NAVIGATES | Frontend: `router.navigate`/`navigateByUrl` or a template `routerLink` → route |
| BOOTSTRAPS | Frontend: the app's root component |
| CALLS_API | **Frontend method → backend endpoint** (an HTTP call; confidence high/medium; URL and reasons in metadata) |

### Flags (results that are *possible*, not certain)
| Flag | Meaning |
|---|---|
| ViaInterface | Reached because the target implements an interface/base method that is called |
| ViaImplementation | Reached through an implementation the interface call may dispatch to at run time |
| ViaDiBinding | Reached through a DI registration (interface → implementation) |
| ViaProcedure | Reached through a stored procedure the code executes |
| Indirect | Through another procedure (one procedure calls another) |
| Inherited | Inherited from a base type/interface |
| TableLevel | The access names no columns (EF entity access, DELETE, SELECT *): it may or may not touch the column |
| Container | The type that contains an affected member (reported, not expanded further) |
| ForeignKey | Related through a foreign key |
| ViaHttp | Reached through a frontend HTTP call to a backend endpoint (CALLS_API) |

Interface calls are narrowed by the **receiver type**: a call through `IProductRepository` can reach
`ProductRepository`, never `OrderRepository`, even when both implement the same generic interface.

---

## 6. Querying (`./appgraph query ...`)

```sh
./appgraph query <command> <name or ID> [--depth N] [--type NodeType] [--pick N] [--scan ID] [--run FOLDER]
```

| Command | Question it answers | Target |
|---|---|---|
| `find` | Which nodes match this name? | anything |
| `callers` | Who calls this method / executes this procedure? | method, procedure, function |
| `callees` | What does this method call (including possible implementations)? | method, procedure, function |
| `dependents` | Which types use / inherit / implement this type? | type |
| `interfaces` | Which interfaces does this type implement (incl. inherited)? | type |
| `exposing` | Which controller (or handler) exposes this endpoint? | endpoint |
| `services` | Which services does this controller use? | controller |
| `tables` | Which tables/views does this repository touch? | type |
| `procedures` | Which procedures does this method execute (directly or through what it calls)? | method |
| `affecting` | Which procedures write this table / column? | table, view, column |
| `paths` | Every flow Endpoint → Controller → Service → Repository → Procedure → Table; from a route or component: Route → Component → frontend service → Endpoint → … → Table | endpoint, route, component, method |
| `impact` | What may be affected if this changes? Across the stack: a backend change reaches the frontend methods calling its endpoints, then the components and **screens** (routes) showing them | anything |
| `screens` | Which screens (frontend routes) may a change of this affect? | anything |
| `api-calls` | Which backend endpoints does this route / component / frontend method call? | route, component, method |
| `unused-endpoints` | Which backend endpoints does no frontend code call? (no target) | - |

Examples (OnlineCourse):
```sh
./appgraph query find Course
./appgraph query callers CourseRepository.GetCourseDetailAsync
./appgraph query paths "GET /api/Course/Detail/{courseId}"        # endpoint -> ... -> tables
./appgraph query paths /course/session-details/:courseId           # screen -> component -> service -> endpoint -> tables
./appgraph query impact dbo.Instructor                             # everything a change to this table may affect
./appgraph query screens dbo.Instructor                            # only the screens it may affect
./appgraph query api-calls CourseDetailsComponent                  # endpoints a component calls
./appgraph query unused-endpoints
```

Output of `screens dbo.Instructor` (shortened): each screen with the path that explains it:
```
  7  [ClientRoute] /course/session-details/:courseId  <ViaInterface, Container, ViaHttp>  (shows it (component))
       dbo.Instructor <-READS- CourseRepository.GetCourseDetailAsync(int) ... -EXPOSES-> GET /api/Course/Detail/{courseId}
       <-CALLS_API- CourseService.getCourseDetails <-CALLS- CourseDetailsComponent.getCourseDetails ... <-ROUTES_TO- /course/session-details/:courseId
```

`./appgraph query` with no command lists every query.

**Names.** You can give a full node ID, a name, `Type.Member`, a prefix, part of a name, or an abbreviation
(letters in order, e.g. `CrsSvc`). The best kind of match wins. If several nodes match equally well, AppGraph
lists them numbered and does not guess:

```
'GetByIdAsync' is ambiguous (ExactName match):
   1. [Method] IRepository<TEntity, TKey>.GetByIdAsync(TKey)   member:...
   2. [Method] OrderRepository.GetByIdAsync(int)               member:...
```

Re-run with `--pick 2`, narrow with `--type Method`, or use the full ID.

**Output.** Each line is `depth  [NodeType] name  <flags>  (how it was reached)`, followed by its path.
`cycle: ...` lines report loops (they are cut, never followed forever). `depth limit reached` means there may
be more results: raise `--depth`.

**Options**
- `--depth N`: how many hops to follow (default 10; `dependents` defaults to 1).
- `--type NodeType`: only consider nodes of this type when resolving the name (`Method`, `Table`, `Controller`, ...).
- `--pick N`: choose candidate N of an ambiguous name.
- `--run FOLDER`: use an older run folder, e.g. `--run OnlineCourse_20261124101530` (default: the latest).

---

## 7. Regenerating reports (`./appgraph report ...`)

Reports are written automatically by every scan. To rewrite them, or to create an impact report:

```sh
./appgraph report                              # all five: summary, dependencies, api, database, frontend
./appgraph report api                          # just one: summary | dependencies | api | database | frontend
./appgraph report impact CourseService         # impact report for a target (same name rules as query)
./appgraph report impact dbo.Course --type Table --depth 5
./appgraph report context                      # rewrite the AI context pack (context/)
./appgraph report --run OnlineCourse_20261124101530   # reports for an older run
```

Files are written to the run folder's `reports/`.

---

## 8. The raw files

These are the direct output of each analysis layer: more detailed than the reports, intended for tools and
for checking exactly what was found. All are JSON and sorted deterministically (two scans of unchanged input
produce identical files).

| File | Layer | Contents |
|---|---|---|
| `inventory.json` | 1: Discovery | Solution, projects (kind, target frameworks, source files, project and package references), skipped projects and why, load diagnostics |
| `code.json` | 2a/2b: Code | Every type (kind, namespace, accessibility, modifiers, generics, locations, base types) and every member (signature, parameters, return type, modifiers, which interface members it implements or overrides); excluded generated code |
| `relationships.json` | 2c: Relationships | Project dependencies, inheritance, calls (with call kind, receiver type, call sites), type usages, constructor injections, DI registrations, unresolved calls |
| `api.json` | 2d: API surface | Controllers, endpoints (HTTP method, full route, handler, how found), Controller/Service/Repository classification with confidence and evidence |
| `database.json` | 3a: Database | Schemas, tables, columns (type, nullability, identity, computed, defaults), primary keys and unique constraints, foreign keys, views, procedures, functions (with parameters and SQL definitions), and SQL Server's own dependency list (`sys.sql_expression_dependencies`) |
| `sql-relationships.json` | 3b: SQL analysis | For each view/procedure/function: tables and columns it reads, writes (with operation), procedures it calls, dynamic SQL found; cross-check against SQL Server's own dependency data |
| `frontend-links.json` | 7e: Frontend → backend | Every frontend HTTP call matched to the backend endpoint it reaches, in the configured build configuration (`"frontendConfiguration"` / `--configuration`): method, URL, matched path, endpoint, status (Linked / Unmatched / MethodMismatch / Unresolved / NotLinked for fetch), confidence (High, or Medium with the reasons), and the outcome in every other configuration |
| `frontend.json` | 7: Frontend | Angular workspace: declared/installed Angular and TypeScript versions, projects (type, builder, tsconfig, entry), build configurations and their file replacements, compiled source files; every **symbol** (classes, interfaces, enums, type aliases, functions, exported variables) with its members; **Angular metadata** for components, directives, pipes, services and NgModules (selector, standalone, template, styles, imports, providers, providedIn, ...; confidence High, or Medium without `node_modules`); **relationships**: injections (constructor and `inject()`), calls resolved to the member they target (or to an npm package, e.g. `HttpClient.get`), routes with full paths (lazy targets, guards, redirects), `router.navigate`/`navigateByUrl` matched to routes, and bootstrap; **templates** (parsed with Angular's compiler): which components/directives each template uses (selector matching in the component's scope, library modules expanded from their metadata), inputs/outputs bound, component methods called from templates (e.g. `(click)="submit()"`), pipes, and `routerLink`s matched to routes; FE diagnostics (e.g. FE103 node_modules missing, FE112 TypeScript syntax error, FE121 template file missing, FE132 lazy route target missing, FE135 navigation or routerLink matches no route, FE141 unknown element, FE142 unknown pipe); **HTTP calls** (HttpClient and fetch) with their URLs folded per build configuration, and URL-rewriting interceptors |
| `links.json` | 3c: C# ↔ SQL | C# methods that execute procedures or run inline SQL / EF queries, the tables and columns involved, technology and confidence; SQL that could not be linked (built at run time) |

IDs are stable: the same element gets the same ID in every scan, so files from two runs can be compared
(e.g. with `diff`) to see what changed in the application.

---

## 9. The graph database (`appgraph.db`)

`appgraph.db` is a **SQLite** file holding the whole graph; `query` and `report` read it. Double-clicking won't
open it. Use one of:

- **DB Browser for SQLite** (free app): `brew install --cask db-browser-for-sqlite`, then *Open Database*.
- **VS Code**: the "SQLite Viewer" extension, then click the file.
- **Terminal** (from the AppGraph folder): `sqlite3 -header -column "out/$(cat out/latest-run.txt)/appgraph.db"` (type `.quit` to exit).

| Table | Contents |
|---|---|
| `scans` | One row per scan: start/end time, solution, database, frontend workspace and build configuration, counts (`stats_json`) |
| `nodes` | Every node: `id`, `type`, `name`, `project_id`, `file`, `line`, `metadata_json` (all details) |
| `edges` | Every relationship: `source_id` → `target_id`, `type`, `edge_key`, `confidence`, `metadata_json` |
| `diagnostics` | Everything that could not be analyzed: `layer`, `severity`, `code`, `message`, `location` |
| `latest_scan` | View: the newest scan |
| `schema_info` | Storage format version |

**Node types:** Project, Package, Namespace, Class, Interface, Controller, Service, Repository, Method, Endpoint,
Table, View, Column, StoredProcedure, Function; and for the frontend: FrontendApp, Component, Directive, Pipe, NgModule,
ClientService, ClientRoute, Variable (frontend classes, interfaces and methods reuse Class/Interface/Method). Frontend IDs
start with `fe`: `fe-app:<workspace>|<project>`, `fe:<workspace>|<file>#<Name>[.<member>]`, `fe-route:<workspace>|<full path>`.

Useful queries:
```sql
-- what is in the graph
SELECT type, COUNT(*) FROM nodes GROUP BY type ORDER BY 2 DESC;

-- all endpoints
SELECT name FROM nodes WHERE type = 'Endpoint' ORDER BY name;

-- C# methods that touch the database
SELECT s.name AS member, e.type, t.name AS object
FROM edges e
JOIN nodes s ON s.id = e.source_id AND s.scan_id = e.scan_id
JOIN nodes t ON t.id = e.target_id AND t.scan_id = e.scan_id
WHERE e.type IN ('READS', 'WRITES', 'EXECUTES') AND s.type = 'Method'
  AND t.type IN ('Table', 'View', 'StoredProcedure');

-- problems found during the scan
SELECT severity, code, message, location FROM diagnostics ORDER BY severity;
```

For "who calls this" or "what does this affect", `./appgraph query` is easier than SQL: it follows interface
dispatch, builds full paths and handles cycles.

---

## 10. Troubleshooting

| Symptom | Likely cause / fix |
|---|---|
| Anything unclear | `./appgraph doctor` checks every prerequisite and prints the fix |
| `! database skipped: APPGRAPH_SQL_PASSWORD is not set` | `export APPGRAPH_SQL_PASSWORD='<password>'` in this terminal (or add it to `~/.zshrc`) |
| The database fails | SQL Server not running (`docker start <container>`) or not reachable on the port in `"database"`; wrong login/password; missing `VIEW DEFINITION` permission |
| `DISC034` warnings | MSBuild reported a problem (often NuGet vulnerability audit warnings) but the project loaded; nothing is missing from the graph |
| `✗ ... is not a valid AppGraph config` | A typo in `appgraph.json`: the message names the line or the unknown setting |
| `✗ Node.js not found` / frontend `FE0xx` errors | Install Node.js 18+; `./appgraph doctor` checks the analyzer too (it installs itself on the first `./appgraph` run) |
| `FE103` (node_modules missing) | Run `npm install` in the Angular app; without it Angular types are inferred with medium confidence |
| A frontend call is `Unmatched` | No backend route matches the URL: a missing endpoint, a typo, or a different base URL; try `--configuration production` to compare |
| `permission denied: ./appgraph` | `chmod +x appgraph` |
| Projects listed as skipped, or CODE/Discovery errors | Run `dotnet restore` on your solution; non-SDK-style projects are not supported |
| Reports look empty for some code | Check "Coverage and diagnostics": that code may be generated, in a skipped project, or reached only through reflection/dynamic calls |
| An endpoint says `not traced` | Its handler is a lambda (minimal API); see Coverage |
| A procedure appears under "Unknown" | It uses dynamic SQL; review it by hand |
| `No completed scan found` | Run a scan first, or check `--run` points at an existing folder in `out/` |
| A name is "ambiguous" | Use `--pick N`, `--type`, or the full ID shown in the list |
| Exit code 1 after a scan | At least one Error diagnostic: see the Diagnostics tables in the reports |

---

## 11. The context pack for AI coding agents (`context/`)

A compact, one-fact-per-line description of the whole application (frontend → backend → database), written by every
scan to `<run>/context/` and regenerated with `./appgraph report context`. It is built for an AI coding agent: give it
`context/index.md` first, then only the feature files the task touches.

| File | Contents |
|---|---|
| `index.md` | The scan, a legend of the notation, the size of each layer, every feature (its file, estimated tokens, routes, endpoints), HTTP calls that are not linked, endpoints no frontend calls, the token budget |
| `features/<name>.md` | One feature: `screens`, `flows` (screen → component → frontend service → endpoint), `api` (endpoint → handler → … → tables), `issues` located in its files, `components` (selector, inputs, outputs, what it renders and injects), `locations` (`file:line` of every symbol mentioned) |

**Features** follow the frontend's first route segment (`/products/...` → `products`; `/` and `/**` → `root`); backend
endpoints that no screen reaches are grouped by controller (`api-<controller>`).

**Notation:**

| Symbol | Meaning |
|---|---|
| `>` | shows / is handled by (route → component, endpoint → controller action) |
| `->` | calls |
| `~>` | calls through an interface or DI binding (the in-solution implementation; a possible run-time target) |
| `=>` / `=>?` | HTTP call to a backend endpoint (CALLS_API); `=>?` = linked with medium confidence |
| `>>` | redirect |
| `x>` | executes a stored procedure |
| `R table` / `W(Insert) table` | reads / writes a table; `R dbo.A, dbo.B` = several tables at the end of the same chain |
| `ui.` | a frontend name, prefixed only where a backend name is the same (`ui.ProductService` vs `ProductService`) |
| `ui:path` | a file in the frontend workspace (other paths are relative to the solution) |

Example (`features/products.md`):

```
/products/:id > ProductDetail.ngOnInit -> ui.ProductService.getProduct => GET /api/Products/{id:int}
GET /api/Products/{id:int} > ProductsController.GetById ~> ProductRepository, SqlConnectionFactory, ProductService
```

With a database in the scan, endpoint lines go down to tables (OnlineCourse, `features/course.md`):

```
/course/session-details/:courseId > CourseDetailsComponent.getCourseDetails -> ui.CourseService.getCourseDetails => GET /api/Course/Detail/{courseId}
GET /api/Course/Detail/{courseId} > CourseController.GetCourseDetailAsync ~> CourseService.GetCourseDetailAsync ~> CourseRepository.GetCourseDetailAsync R dbo.Course, dbo.CourseCategory, dbo.Instructor, dbo.Review, dbo.SessionDetails, dbo.UserProfile
```

With stored procedures: `POST /api/orders > OrdersController.Place ~> OrderService.PlaceAsync x> dbo.usp_CreateOrder W(Insert) dbo.Orders`.

### Using it with an agent
AppGraph never writes into your application: the pack stays in AppGraph's `out/`, and the application's agent
instructions point there. You run `./appgraph scan` yourself whenever you want the map refreshed; the agent never does.

**The instructions file.** Two ready-made templates: `docs/claude-instructions.md` (Claude Code, and other agents that can
read AppGraph's `out/`) and `docs/copilot-instructions.md` (GitHub Copilot). Copy the right one into the instructions file of
the application you scanned and fill in the placeholders listed in its comment block.
Its core rule: **the map says where to look, the code says what is true.** The agent reads the map first instead of
searching, then confirms everything it states or changes in the code, treats `~>` / `=>?` links as possibilities to check,
trusts the code when the map is outdated, never runs `./appgraph scan`, and never reads `reports/` or JSON.
The template costs about 1,000 tokens per session; it pays for itself on the first task that would otherwise need searching.

- **Claude Code:** `CLAUDE.md` in the folder you start Claude Code in, or a parent folder of the app's repositories (Claude
  Code also reads `CLAUDE.md` in parent folders). For OnlineCourse: `/Users/pratikadhav/CWD/AngularDotnet/CLAUDE.md`, which
  covers sessions in both `OnlineCourse.API` and `online-course-ui`. Don't put it higher up than the app: every project
  below that folder would load it.
- **GitHub Copilot:** `.github/copilot-instructions.md` in each repository you open. Copilot does not read parent folders
  and usually cannot read files outside the open solution, so the map is copied into the repository (`.appgraph/`) after
  each scan with one command; the template's comment block has the commands (macOS and Windows) and the setup steps.
- **Other agents:** `AGENTS.md`, or the file your agent reads.

The first time, Claude Code may ask permission to read `/Users/pratikadhav/CWD/AppGraph/out` (outside its project) and to run
`./appgraph query`; allow them, or add the folder once with `/add-dir /Users/pratikadhav/CWD/AppGraph/out`.

**Token budget.** Each feature file aims at 2,000 estimated tokens, but that is a soft target: nothing is ever cut. A file over
it is marked in `index.md` as `(over 2000: large, complete)`, so the agent knows its size before reading.

Don't give an agent the `reports/`: they are written for people and are larger than the source code itself.

**Token estimates.** Each file shows its estimated tokens (characters / 3: an estimate; no tokenizer runs offline, and it
errs high for code-like text). Feature files are always complete; see "Token budget" above. SampleShop's whole stack is about 2,400 tokens; OnlineCourse about 3,500.

