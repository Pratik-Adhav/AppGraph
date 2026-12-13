# products
screens:
/products > ProductList
/products/:id > ProductDetail
flows:
/products > ProductList.ngOnInit -> ui.ProductService.getProducts => GET /api/Products
/products/:id > ProductDetail.ngOnInit -> ui.ProductService.getProduct => GET /api/Products/{id:int}
api:
GET /api/Products > ProductsController.GetAll ~> ProductRepository, SqlConnectionFactory, ProductService
GET /api/Products/{id:int} > ProductsController.GetById ~> ProductRepository, SqlConnectionFactory, ProductService
issues:
W FE151 src/app/services/product.service.ts:28: ProductService.getCategories: GET /api/Categories matches no backend endpoint.
components:
ProductCard <app-product-card>; in: product; out: selected; renders HighlightDirective
ProductDetail <app-product-detail>; in: id; injects ui.ProductService
ProductList <app-product-list>; renders ProductCard; injects ui.ProductService
HighlightDirective <[appHighlight]>
locations:
/products ui:src/app/app.routes.ts:9
/products/:id ui:src/app/app.routes.ts:10
HighlightDirective ui:src/app/shared/highlight.directive.ts:3
ProductCard ui:src/app/products/product-card.ts:8
ProductDetail ui:src/app/products/product-detail.ts:7
ProductDetail.ngOnInit ui:src/app/products/product-detail.ts:20
ProductList ui:src/app/products/product-list.ts:9
ProductList.ngOnInit ui:src/app/products/product-list.ts:20
ProductsController.GetAll src/SampleShop.Api/Controllers/ProductsController.cs:15
ProductsController.GetById src/SampleShop.Api/Controllers/ProductsController.cs:19
ui.ProductService.getProduct ui:src/app/services/product.service.ts:17
ui.ProductService.getProducts ui:src/app/services/product.service.ts:13
