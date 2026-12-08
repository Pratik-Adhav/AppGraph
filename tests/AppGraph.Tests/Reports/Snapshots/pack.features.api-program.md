# api-program
api:
GET /api/pricing/quote > lambda in Program.<Main>$ (not traced)
GET /api/pricing/quote <=> ui.ProductService.getQuote (no screen reaches the caller)
issues:
W FE151 src/app/services/product.service.ts:28: ProductService.getCategories: GET /api/Categories matches no backend endpoint.
locations:
Program.<Main>$ src/SampleShop.Api/Program.cs:1
ui.ProductService.getQuote ui:src/app/services/product.service.ts:22
