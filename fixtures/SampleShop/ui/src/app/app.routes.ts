import { Routes } from '@angular/router';
import { adminGuard } from './admin/admin.guard';
import { NotFound } from './not-found';
import { ProductDetail } from './products/product-detail';
import { ProductList } from './products/product-list';

export const routes: Routes = [
  { path: '', redirectTo: 'products', pathMatch: 'full' },
  { path: 'products', component: ProductList, title: 'Products' },
  { path: 'products/:id', component: ProductDetail },
  // Lazy-loaded component.
  { path: 'orders/new/:productId', loadComponent: () => import('./orders/place-order').then((m) => m.PlaceOrder) },
  // Lazy-loaded child routes behind a functional guard.
  { path: 'admin', canActivate: [adminGuard], loadChildren: () => import('./admin/admin.routes').then((m) => m.ADMIN_ROUTES) },
  { path: '**', component: NotFound },
];
