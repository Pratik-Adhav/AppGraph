# Frontend Report

| Scan | Started | Completed | Solution | Database | Schema | Nodes | Edges |
|---|---|---|---|---|---|---|---|
| 1 | 2026-11-09T10:00:00.0000000Z | 2026-11-09T10:00:05.0000000Z | fixtures/SampleShop/SampleShop.sln | (none) | 2 | 258 | 436 |

Frontend: `fixtures/SampleShop/ui`. HTTP calls are linked to backend endpoints with the **development** build configuration.

## Apps (1)

| App | Builder | Angular | Configurations | Default |
|---|---|---|---|---|
| sampleshop-ui | @angular/build:application | 21.0.0 | development (1 file replacement(s)), production | production |

## Screens (9)

Each route, what it shows, and down the stack: the backend endpoints it calls and the tables those reach.

| Route | Shows | Guards | Backend endpoints | Tables |
|---|---|---|---|---|
| / | redirect -&gt; /products |  | GET /api/Products (high) |  |
| /** | NotFound |  |  |  |
| /admin | lazy children ADMIN_ROUTES | canActivate adminGuard |  |  |
| /admin#2 | AdminDashboard |  |  |  |
| /admin/orders | AdminOrders |  |  |  |
| /admin/stock | redirect -&gt; /admin/orders |  |  |  |
| /orders/new/:productId | lazy PlaceOrder |  | POST /api/orders (high) |  |
| /products | ProductList |  | GET /api/Products (high) |  |
| /products/:id | ProductDetail |  | GET /api/Products/{id:int} (high) |  |

## Components (13)

| Name | Kind | Selector / pipe | Template | Renders / pipes | Injects | Shown by |
|---|---|---|---|---|---|---|
| AdminDashboard | Component | app-admin-dashboard | inline (line 7) | RouterLink (@angular/router), RouterOutlet (@angular/router) | Router (@angular/router) | route /admin#2 |
| AdminOrders | Component | app-admin-orders | inline (line 5) |  |  | route /admin/orders |
| App | Component | app-root | src/app/app.html | RouterLink (@angular/router), RouterOutlet (@angular/router) |  | bootstrap (sampleshop-ui) |
| HighlightDirective | Directive | [appHighlight] |  |  | ElementRef (@angular/core) | ProductCard |
| LegacyBanner | Component | app-legacy-banner | inline (line 8) | NgIf (@angular/common), UpperCasePipe (@angular/common) |  |  |
| NotFound | Component | app-not-found | inline (line 5) |  |  | route /** |
| PlaceOrder | Component | app-place-order | src/app/orders/place-order.html | QuantityPicker | OrderService, Router (@angular/router) | route /orders/new/:productId |
| PricePipe | Pipe | price |  |  | LOCALE_ID (@angular/core) |  |
| ProductCard | Component | app-product-card | inline (line 11) | HighlightDirective, CurrencyPipe (@angular/common) |  | ProductList |
| ProductDetail | Component | app-product-detail | src/app/products/product-detail.html | RouterLink (@angular/router), CurrencyPipe (@angular/common) | ProductService | route /products/:id |
| ProductList | Component | app-product-list | src/app/products/product-list.html | ProductCard, PricePipe (pipe) | ProductService, Router (@angular/router) | route /products |
| QuantityPicker | Component | app-quantity-picker | inline (line 6) |  |  | PlaceOrder |
| RecentlyViewed | Component | app-recently-viewed | inline (line 8) | RouterLink (@angular/router) |  |  |

## Services (3)

| Service | providedIn | HTTP calls | Injected by |
|---|---|---|---|
| AuthService | root |  | adminGuard |
| OrderService | root | getOrder: GET https://localhost:5001/api/orders/{id:string} -&gt; GET /api/orders/{id:int} (medium), placeOrder: POST https://localhost:5001/api/orders -&gt; POST /api/orders (high) | PlaceOrder |
| ProductService | root | getCategories: GET https://localhost:5001/api/Categories -&gt; Unmatched, getProduct: GET https://localhost:5001/api/Products/{id:number} -&gt; GET /api/Products/{id:int} (high), getProducts: GET https://localhost:5001/api/Products -&gt; GET /api/Products (high), getQuote: GET https://localhost:5001/api/pricing/quote?productId={productId:number}&quantity={quantity:number} -&gt; GET /api/pricing/quote (high) | ProductDetail, ProductList |

## HTTP calls (7)

Every frontend HTTP call and the backend endpoint it reaches. Medium: linked, but something could not be verified (see why).

| Caller | Method | URL | Endpoint | Status | Why |
|---|---|---|---|---|---|
| OrderService.getOrder | GET | https://localhost:5001/api/orders/{id:string} | GET /api/orders/{id:int} | Linked (medium) | {id} (string) against {id:int} cannot be verified, a URL-rewriting interceptor exists (FE152); it may change this request's URL |
| OrderService.placeOrder | POST | https://localhost:5001/api/orders | POST /api/orders | Linked (high) | a URL-rewriting interceptor exists (FE152); it may change this request's URL |
| ProductService.getCategories | GET | https://localhost:5001/api/Categories | - | Unmatched | no endpoint route matches the path |
| ProductService.getProduct | GET | https://localhost:5001/api/Products/{id:number} | GET /api/Products/{id:int} | Linked (high) | a URL-rewriting interceptor exists (FE152); it may change this request's URL |
| ProductService.getProducts | GET | https://localhost:5001/api/Products | GET /api/Products | Linked (high) | a URL-rewriting interceptor exists (FE152); it may change this request's URL |
| ProductService.getQuote | GET | https://localhost:5001/api/pricing/quote?productId={productId:number}&quantity={quantity:number} | GET /api/pricing/quote | Linked (high) | a URL-rewriting interceptor exists (FE152); it may change this request's URL |
| checkHealth (fetch) | GET | https://localhost:5001/api/health | - | NotLinked | fetch() calls are not linked |

## Backend endpoints no frontend code calls (3)

- ANY /Status/Index/{id?}
- GET /Status/Version/{id?}
- GET /api/health

## Coverage and diagnostics

Layers covered: Frontend, FrontendLinks.

### Not analyzed, or analyzed only partly (5)

| Area | Subject | Why |
|---|---|---|
| HTTP call not linked | 1 x NotLinked | fetch() calls are detected but not linked to endpoints |
| HTTP call not linked | 1 x Unmatched | the path matches no backend endpoint (a missing endpoint, or a URL the build configuration changes) |
| HTTP link not fully verified | 1 call(s) linked with medium confidence | see each call's reasons (e.g. a string value against an int route constraint) |
| URL rewriting | apiVersionInterceptor | an interceptor rewrites request URLs (req.clone({ url })); requests may reach other endpoints than linked |
| Navigation not resolved | 1 navigation(s) | relative, dynamic or unmatched router.navigate / routerLink targets (kept in node metadata) |

### Diagnostics (4)

| Layer | Severity | Code | Message | Location |
|---|---|---|---|---|
| Frontend | Info | FE134 | routerLink 'details' in the template of 'RecentlyViewed' is relative, and the component is rendered under no route; the route it reaches is not resolved. | src/app/shared/recently-viewed.ts:8 |
| Frontend | Info | FE152 | 'apiVersionInterceptor' rewrites request URLs (req.clone({ url })): requests may reach a different URL than the one in the calling code. | src/app/shared/api-version.interceptor.ts:5 |
| FrontendLinks | Warning | FE151 | ProductService.getCategories: GET /api/Categories matches no backend endpoint. | src/app/services/product.service.ts:28 |
| FrontendLinks | Info | FE153 | checkHealth: fetch(https://localhost:5001/api/health) is not linked to backend endpoints (only HttpClient calls are). | src/app/services/health.ts:5 |
