# api-orders
api:
GET /api/orders/{id:int} > OrdersController.GetById ~> OrderRepository, SqlConnectionFactory, OrderService
GET /api/orders/{id:int} <=>? ui.OrderService.getOrder (no screen reaches the caller)
locations:
OrdersController.GetById src/SampleShop.Api/Controllers/OrdersController.cs:15
ui.OrderService.getOrder ui:src/app/services/order.service.ts:17
