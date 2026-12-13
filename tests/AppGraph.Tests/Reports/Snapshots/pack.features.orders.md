# orders
screens:
/orders/new/:productId > lazy PlaceOrder
flows:
/orders/new/:productId > PlaceOrder.submit -> ui.OrderService.placeOrder => POST /api/orders
api:
POST /api/orders > OrdersController.Place ~> OrderRepository, ProductRepository, SqlConnectionFactory, OrderService, PricingService
components:
PlaceOrder <app-place-order>; in: productId; out: placed; renders QuantityPicker; injects ui.OrderService
QuantityPicker <app-quantity-picker>; in: max, value; out: limitReached
locations:
/orders/new/:productId ui:src/app/app.routes.ts:12
OrdersController.Place src/SampleShop.Api/Controllers/OrdersController.cs:22
PlaceOrder ui:src/app/orders/place-order.ts:6
PlaceOrder.submit ui:src/app/orders/place-order.ts:19
QuantityPicker ui:src/app/shared/quantity-picker.ts:4
ui.OrderService.placeOrder ui:src/app/services/order.service.ts:12
