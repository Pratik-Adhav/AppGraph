import { Component, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { Product } from '../models/product';
import { ProductService } from '../services/product.service';
import { PricePipe } from '../shared/price.pipe';
import { ProductCard } from './product-card';

// No "standalone" property: standalone by default since Angular 19.
@Component({
  selector: 'app-product-list',
  imports: [ProductCard, PricePipe],
  templateUrl: './product-list.html',
  styleUrl: './product-list.css',
})
export class ProductList implements OnInit {
  private readonly products = inject(ProductService);
  private readonly router = inject(Router);
  protected items: Product[] = [];

  ngOnInit(): void {
    this.products.getProducts().subscribe((items) => (this.items = items));
  }

  open(productId: number): void {
    void this.router.navigate(['/products', productId]);
  }
}
