import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { Product } from '../models/product';

// Injected with inject().
@Injectable({ providedIn: 'root' })
export class ProductService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/Products`;

  getProducts(): Observable<Product[]> {
    return this.http.get<Product[]>(this.baseUrl);
  }

  getProduct(id: number): Observable<Product> {
    return this.http.get<Product>(`${this.baseUrl}/${id}`);
  }

  // A query string: only the path is matched (GET /api/pricing/quote, a minimal API).
  getQuote(productId: number, quantity: number): Observable<{ total: number }> {
    return this.http.get<{ total: number }>(`${environment.apiUrl}/pricing/quote?productId=${productId}&quantity=${quantity}`);
  }

  // The SampleShop API has no categories endpoint: reported as unmatched.
  getCategories(): Observable<string[]> {
    return this.http.get<string[]>(environment.apiUrl + '/Categories');
  }
}
