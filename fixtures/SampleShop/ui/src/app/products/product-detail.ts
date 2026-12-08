import { CurrencyPipe } from '@angular/common';
import { Component, Input, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Product } from '../models/product';
import { ProductService } from '../services/product.service';

@Component({
  selector: 'app-product-detail',
  standalone: true,
  imports: [CurrencyPipe, RouterLink],
  templateUrl: './product-detail.html',
})
export class ProductDetail implements OnInit {
  // Bound from the :id route parameter (withComponentInputBinding).
  @Input() id = '';
  protected product?: Product;

  constructor(private readonly productService: ProductService) {}

  ngOnInit(): void {
    this.productService.getProduct(Number(this.id)).subscribe((product) => (this.product = product));
  }
}
