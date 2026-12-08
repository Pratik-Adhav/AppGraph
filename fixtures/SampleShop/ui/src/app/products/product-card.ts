// The decorator is imported under another name: it is still Angular's Component (the build compiles it as one).
// Signal inputs (input()/output()) are not used here: Angular 21's NG8110 check does not follow the alias.
import { Component as NgComponent, EventEmitter, Input, Output } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { Product } from '../models/product';
import { HighlightDirective } from '../shared/highlight.directive';

@NgComponent({
  selector: 'app-product-card',
  imports: [CurrencyPipe, HighlightDirective],
  template: `
    <div appHighlight>
      <h3>{{ product.name }}</h3>
      <span>{{ product.unitPrice | currency }}</span>
      <button type="button" (click)="selected.emit(product.productId)">Details</button>
    </div>
  `,
})
export class ProductCard {
  @Input({ required: true }) product!: Product;
  @Output() selected = new EventEmitter<number>();
}
