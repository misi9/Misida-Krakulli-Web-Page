export interface ProductInput {
  name: string;
  priceCents: number;
}

export interface Product extends ProductInput {
  id: number;
}

export type ClosedStatus = 'completed' | 'cancelled';
export type OrderStatus = 'pending' | ClosedStatus;

export interface OrderItemInput {
  productId: number;
  quantity: number;
}

export interface OrderItem extends OrderItemInput {
  productName: string;
  unitPriceCents: number;
  totalCents: number;
}

export interface Order {
  id: number;
  items: OrderItem[];
  totalCents: number;
  status: OrderStatus;
  createdAt: string;
}

export interface OrderSummary {
  orderCount: number;
  pendingCount: number;
  revenueCents: number;
}
