# admin
screens:
/admin > lazy children ADMIN_ROUTES [canActivate adminGuard]
/admin#2 > AdminDashboard
/admin/orders > AdminOrders
/admin/stock >> /admin/orders
components:
AdminDashboard <app-admin-dashboard>
AdminOrders <app-admin-orders>
locations:
/admin ui:src/app/app.routes.ts:14
/admin#2 ui:src/app/admin/admin.routes.ts:7
/admin/orders ui:src/app/admin/admin.routes.ts:11
/admin/stock ui:src/app/admin/admin.routes.ts:13
AdminDashboard ui:src/app/admin/admin-dashboard.ts:4
AdminOrders ui:src/app/admin/admin-orders.ts:3
