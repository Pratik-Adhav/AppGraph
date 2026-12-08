// Shapes of the SampleShop API's JSON (camelCase, as ASP.NET Core serializes them).
export interface Product {
  productId: number;
  name: string;
  unitPrice: number;
  stockQuantity: number;
}

export interface PlaceOrderRequest {
  customerId: number;
  productId: number;
  quantity: number;
}

export enum OrderStatus {
  Pending = 0,
  Paid = 1,
  Shipped = 2,
  Cancelled = 3,
}

export type ProductId = number;
