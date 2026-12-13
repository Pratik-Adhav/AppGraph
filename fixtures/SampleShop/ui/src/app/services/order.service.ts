import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { PlaceOrderRequest } from '../models/product';

// Injected through the constructor.
@Injectable({ providedIn: 'root' })
export class OrderService {
  constructor(private readonly http: HttpClient) {}

  placeOrder(request: PlaceOrderRequest): Observable<unknown> {
    return this.http.post(`${environment.apiUrl}/orders`, request);
  }

  // request() with the method as an argument; the id is a string, so the {id:int} constraint cannot be verified.
  getOrder(id: string): Observable<unknown> {
    return this.http.request('GET', `${environment.apiUrl}/orders/${id}`);
  }
}
