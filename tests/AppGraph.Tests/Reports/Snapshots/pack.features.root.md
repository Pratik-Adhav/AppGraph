# root
screens:
/ >> /products
/** > NotFound
flows:
/ > /products > ProductList.ngOnInit -> ui.ProductService.getProducts => GET /api/Products
api:
GET /api/Products > ProductsController.GetAll ~> ProductRepository, SqlConnectionFactory, ProductService
issues:
W FE151 src/app/services/product.service.ts:28: ProductService.getCategories: GET /api/Categories matches no backend endpoint.
components:
NotFound <app-not-found>
ProductCard <app-product-card>; in: product; out: selected; renders HighlightDirective
ProductList <app-product-list>; renders ProductCard; injects ui.ProductService
HighlightDirective <[appHighlight]>
locations:
/ ui:src/app/app.routes.ts:8
/** ui:src/app/app.routes.ts:15
/products ui:src/app/app.routes.ts:9
HighlightDirective ui:src/app/shared/highlight.directive.ts:3
NotFound ui:src/app/not-found.ts:3
ProductCard ui:src/app/products/product-card.ts:8
ProductList ui:src/app/products/product-list.ts:9
ProductList.ngOnInit ui:src/app/products/product-list.ts:20
ProductsController.GetAll src/SampleShop.Api/Controllers/ProductsController.cs:15
ui.ProductService.getProducts ui:src/app/services/product.service.ts:13
