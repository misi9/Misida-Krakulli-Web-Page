import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ClosedStatus, Order, OrderItemInput, OrderSummary, Product, ProductInput } from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  products() {
    return firstValueFrom(this.http.get<Product[]>('/api/products'));
  }

  createProduct(product: ProductInput) {
    return firstValueFrom(this.http.post<Product>('/api/products', product));
  }

  updateProduct(id: number, product: ProductInput) {
    return firstValueFrom(this.http.put<void>('/api/products/' + id, product));
  }

  deleteProduct(id: number) {
    return firstValueFrom(this.http.delete<void>('/api/products/' + id));
  }

  orders() {
    return firstValueFrom(this.http.get<Order[]>('/api/orders'));
  }

  summary() {
    return firstValueFrom(this.http.get<OrderSummary>('/api/dashboard'));
  }

  createOrder(items: OrderItemInput[]) {
    return firstValueFrom(this.http.post<Order>('/api/orders', { items }));
  }

  updateOrder(id: number, items: OrderItemInput[]) {
    return firstValueFrom(this.http.put<Order>('/api/orders/' + id, { items }));
  }

  updateOrderStatus(id: number, status: ClosedStatus) {
    return firstValueFrom(this.http.patch<void>('/api/orders/' + id + '/status', { status }));
  }
}
