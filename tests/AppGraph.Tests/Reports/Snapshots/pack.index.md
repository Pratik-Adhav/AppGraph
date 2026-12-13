# AppGraph context: SampleShop
scan 1 2026-11-09 | sln fixtures/SampleShop/SampleShop.sln | ui fixtures/SampleShop/ui (development) | db -
read: this index, then only the feature files your task touches. Paths: ui: = frontend workspace, else solution-relative.
legend: > shows/handled by | -> calls | ~> via interface/DI (possible target) | => HTTP to endpoint (=>? medium confidence) | >> redirect | x> executes proc | R/W(op) reads/writes table | ui. = frontend name where a backend name is the same
stack: ui sampleshop-ui (Angular 21.0.0): 9 routes, 13 components, 3 services | api: 5 projects (SampleShop.Api, SampleShop.Data, SampleShop.Services, SampleShop.Shared, SampleShop.Tests), 8 endpoints, 3 controllers | db: 0 tables, 0 views, 0 procs
features (file ~tokens: routes | endpoints):
features/admin.md ~177: /admin,/admin#2,/admin/orders,/admin/stock | -
features/orders.md ~282: /orders/new/:productId | POST /api/orders
features/products.md ~551: /products,/products/:id | GET /api/Products, GET /api/Products/{id:int}
features/root.md ~383: /,/** | GET /api/Products
features/api-healthendpoints.md ~53: - | GET /api/health
features/api-orders.md ~122: - | GET /api/orders/{id:int}
features/api-program.md ~144: - | GET /api/pricing/quote
features/api-status.md ~96: - | ANY /Status/Index/{id?}, GET /Status/Version/{id?}
http not linked: Unmatched GET https://localhost:5001/api/Categories from ProductService.getCategories; NotLinked GET https://localhost:5001/api/health from checkHealth (fetch)
endpoints no frontend calls: ANY /Status/Index/{id?}, GET /Status/Version/{id?}, GET /api/health
diagnostics: 0 errors, 1 warnings (feature files list those in their files; reports/*.md list all)
budget: index ~612, features ~1808, all ~2420 tokens (estimate: characters/3); per feature target 2000 (soft: nothing is cut)
