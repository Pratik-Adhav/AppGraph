import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-admin-dashboard',
  imports: [RouterOutlet, RouterLink],
  template: `
    <h2>Admin</h2>
    <a routerLink="orders">Orders</a>
    <button type="button" (click)="openOrders()">Open orders</button>
    <router-outlet />
  `,
})
export class AdminDashboard {
  private readonly router = inject(Router);

  openOrders(): void {
    void this.router.navigateByUrl('/admin/orders');
  }
}
