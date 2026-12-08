import { Routes } from '@angular/router';
import { AdminDashboard } from './admin-dashboard';
import { AdminOrders } from './admin-orders';

// Loaded lazily (loadChildren) under /admin.
export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    component: AdminDashboard,
    children: [
      { path: 'orders', component: AdminOrders },
      // Relative redirect: /admin/stock -> /admin/orders.
      { path: 'stock', redirectTo: 'orders' },
    ],
  },
];
