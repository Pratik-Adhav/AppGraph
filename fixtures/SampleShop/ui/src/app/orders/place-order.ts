import { Component, EventEmitter, Input, Output, inject } from '@angular/core';
import { Router } from '@angular/router';
import { OrderService } from '../services/order.service';
import { QuantityPicker } from '../shared/quantity-picker';

@Component({
  selector: 'app-place-order',
  imports: [QuantityPicker],
  templateUrl: './place-order.html',
})
export class PlaceOrder {
  @Input({ required: true }) productId!: number;
  @Output() placed = new EventEmitter<void>();

  private readonly orders = inject(OrderService);
  private readonly router = inject(Router);
  protected quantity = 1;

  submit(): void {
    this.orders
      .placeOrder({ customerId: 1, productId: Number(this.productId), quantity: this.quantity })
      .subscribe(() => {
        this.placed.emit();
        void this.router.navigate(['/products']);
      });
  }
}
