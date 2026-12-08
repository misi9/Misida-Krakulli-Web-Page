import { CurrencyPipe, DatePipe, NgTemplateOutlet, registerLocaleData } from '@angular/common';
import localeIt from '@angular/common/locales/it';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, LOCALE_ID, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ArrowDown } from '@primeicons/angular/arrow-down';
import { ArrowUp } from '@primeicons/angular/arrow-up';
import { Book } from '@primeicons/angular/book';
import { Check } from '@primeicons/angular/check';
import { ChevronLeft } from '@primeicons/angular/chevron-left';
import { ChevronRight } from '@primeicons/angular/chevron-right';
import { Pencil } from '@primeicons/angular/pencil';
import { Trash } from '@primeicons/angular/trash';
import { ApiService } from './api.service';
import { ClosedStatus, Order, OrderItemInput, OrderStatus, OrderSummary, Product } from './models';

registerLocaleData(localeIt);

type Section = 'dashboard' | 'products' | 'orders';
type SortDirection = 'desc' | 'asc';

const pageSize = 5;
const publicPortfolioUrl = 'https://misi9.github.io/Misida-Krakulli-Web-Page/index.html#projects';
const localPortfolioUrl = 'http://127.0.0.1:8090/index.html#projects';

function isLoopbackHost(hostname: string): boolean {
  return ['localhost', '127.0.0.1', '[::1]'].includes(hostname);
}

function getPortfolioUrl(): string {
  const local = isLoopbackHost(location.hostname);
  const defaultPortfolioUrl = local ? localPortfolioUrl : publicPortfolioUrl;
  const source = new URLSearchParams(location.search).get('portfolio');

  if (source) {
    try {
      const url = new URL(source);
      if (url.href === publicPortfolioUrl) return publicPortfolioUrl;
      const isWebUrl = url.protocol === 'http:' || url.protocol === 'https:';
      if (local && isWebUrl && isLoopbackHost(url.hostname) && !url.username && !url.password) return url.href;
    } catch {
      return defaultPortfolioUrl;
    }
  }

  return defaultPortfolioUrl;
}

function paginate<T>(items: T[], requestedIndex: number) {
  const count = Math.max(1, Math.ceil(items.length / pageSize));
  const index = Math.min(requestedIndex, count - 1);
  const start = index * pageSize;
  return { items: items.slice(start, start + pageSize), index, count };
}

interface OrderDraftLine {
  productId: number | null;
  quantity: number | null;
}

@Component({
  selector: 'app-root',
  imports: [ArrowDown, ArrowUp, Book, Check, ChevronLeft, ChevronRight, CurrencyPipe, DatePipe, FormsModule, NgTemplateOutlet, Pencil, Trash],
  providers: [{ provide: LOCALE_ID, useValue: 'it' }],
  templateUrl: './app.component.html',
})
export class AppComponent implements OnInit {
  private readonly api = inject(ApiService);
  readonly portfolioUrl = getPortfolioUrl();

  readonly sections: { id: Section; label: string }[] = [
    { id: 'dashboard', label: 'Dashboard' },
    { id: 'products', label: 'Prodotti' },
    { id: 'orders', label: 'Ordini' },
  ];
  readonly statusLabels: Record<OrderStatus, string> = {
    pending: 'In attesa',
    completed: 'Completato',
    cancelled: 'Annullato',
  };

  readonly section = signal<Section>('dashboard');
  readonly products = signal<Product[]>([]);
  readonly orders = signal<Order[]>([]);
  readonly summary = signal<OrderSummary | null>(null);
  private readonly pages = signal<Record<Section, number>>({ dashboard: 0, products: 0, orders: 0 });
  readonly orderSort = signal<SortDirection>('desc');
  readonly sortedOrders = computed(() => {
    const direction = this.orderSort() === 'asc' ? 1 : -1;
    return [...this.orders()].sort((first, second) => direction * (first.id - second.id));
  });
  readonly search = signal('');
  readonly filteredProducts = computed(() => {
    const query = this.search().trim().toLocaleLowerCase('it');
    return this.products().filter(product => product.name.toLocaleLowerCase('it').includes(query));
  });
  readonly orderPage = computed(() => paginate(this.sortedOrders(), this.pages()[this.section()]));
  readonly productPage = computed(() => paginate(this.filteredProducts(), this.pages().products));
  readonly busy = signal(false);
  readonly error = signal('');
  readonly notice = signal('');

  readonly editingId = signal<number | null>(null);
  readonly name = signal('');
  readonly price = signal<number | null>(null);
  private savedNewOrder: { lines: OrderDraftLine[]; index: number } | null = null;
  readonly editingOrder = signal<Order | null>(null);
  readonly orderProducts = computed(() => {
    const products = new Map(this.products().map(product => [product.id, product]));
    // Prices already recorded on this order also apply to edits of the same line.
    for (const item of this.editingOrder()?.items ?? []) {
      products.set(item.productId, { id: item.productId, name: item.productName, priceCents: item.unitPriceCents });
    }
    return products;
  });
  readonly orderLines = signal<OrderDraftLine[]>([this.emptyOrderLine()]);
  readonly orderLineIndex = signal(0);
  readonly currentOrderLine = computed(() => this.orderLines()[this.orderLineIndex()]);
  readonly selectedProductIds = computed(() => new Set(this.orderLines().map(line => line.productId)));
  readonly hasEmptyOrderLine = computed(() => this.selectedProductIds().has(null));
  readonly canAddOrderLine = computed(() =>
    !this.hasEmptyOrderLine() && this.orderLines().length < this.orderProducts().size,
  );
  readonly orderDraft = computed(() => {
    const products = this.orderProducts();
    const items: OrderItemInput[] = [];
    const selected = new Set<number>();
    let totalCents = 0;

    for (const { productId, quantity } of this.orderLines()) {
      if (productId === null) {
        if (quantity === 1) continue;
        return { estimate: null, hint: 'Seleziona il prodotto a cui applicare la quantità indicata.' };
      }

      const product = products.get(productId);
      if (!product) {
        return { estimate: null, hint: 'Scegli un prodotto disponibile nel catalogo.' };
      }
      if (selected.has(productId)) {
        return { estimate: null, hint: 'Usa una sola riga per ciascun prodotto.' };
      }
      if (quantity === null || !Number.isInteger(quantity) || quantity < 1 || quantity > 1000) {
        return { estimate: null, hint: 'Inserisci una quantità intera da 1 a 1000 per ogni prodotto.' };
      }

      selected.add(productId);
      items.push({ productId, quantity });
      totalCents += product.priceCents * quantity;
    }

    return items.length
      ? { estimate: { items, totalCents }, hint: '' }
      : { estimate: null, hint: 'Seleziona almeno un prodotto per registrare l’ordine.' };
  });

  ngOnInit() {
    void this.refresh();
  }

  navigate(section: Section) {
    this.section.set(section);
    this.notice.set('');
  }

  setOrderSort(direction: SortDirection) {
    if (this.orderSort() === direction) return;
    this.orderSort.set(direction);
    this.pages.update(pages => ({ ...pages, dashboard: 0, orders: 0 }));
  }

  setSearch(query: string) {
    this.search.set(query);
    this.setPage('products', 0);
  }

  movePage(section: Section, direction: number) {
    const page = section === 'products' ? this.productPage() : this.orderPage();
    const next = page.index + direction;
    if (next >= 0 && next < page.count) this.setPage(section, next);
  }

  private setPage(section: Section, index: number) {
    this.pages.update(pages => ({ ...pages, [section]: index }));
  }

  async refresh() {
    await this.run(() => this.load());
  }

  editProduct(product: Product) {
    this.editingId.set(product.id);
    this.name.set(product.name);
    this.price.set(product.priceCents / 100);
    document.getElementById('product-name')?.focus();
  }

  resetProduct() {
    this.editingId.set(null);
    this.name.set('');
    this.price.set(null);
  }

  async saveProduct() {
    const name = this.name().trim();
    const price = this.price();
    const priceCents = Math.round((price ?? 0) * 100);
    if (!name || priceCents < 1 || priceCents > 100_000_000 || price !== priceCents / 100) {
      this.error.set('Inserisci un nome e un prezzo valido.');
      return;
    }

    const input = { name, priceCents };
    const id = this.editingId();
    await this.run(async () => {
      if (id === null) {
        await this.api.createProduct(input);
      } else {
        await this.api.updateProduct(id, input);
      }
      this.resetProduct();
      this.notice.set('Prodotto salvato.');
      await this.load();
    });
  }

  async deleteProduct(product: Product) {
    if (!window.confirm('Eliminare dal catalogo “' + product.name + '”?')) return;

    await this.run(async () => {
      await this.api.deleteProduct(product.id);
      if (this.editingId() === product.id) this.resetProduct();
      this.notice.set('Prodotto eliminato.');
      await this.load();
    });
  }

  addOrderLine() {
    if (!this.canAddOrderLine()) return;
    this.orderLines.update(lines => [...lines, this.emptyOrderLine()]);
    this.orderLineIndex.set(this.orderLines().length - 1);
  }

  moveOrderLine(direction: number) {
    const index = this.orderLineIndex() + direction;
    if (index >= 0 && index < this.orderLines().length) this.orderLineIndex.set(index);
  }

  updateOrderLine(changes: Partial<OrderDraftLine>) {
    const index = this.orderLineIndex();
    this.orderLines.update(lines => lines.map((line, position) => position === index ? { ...line, ...changes } : line));
  }

  removeOrderLine() {
    const lines = this.orderLines();
    if (lines.length === 1) return;

    const index = this.orderLineIndex();
    this.orderLines.set(lines.filter((_, position) => position !== index));
    this.orderLineIndex.set(Math.min(index, lines.length - 2));
  }

  editOrder(order: Order) {
    if (this.editingOrder() !== null || order.status !== 'pending') return;

    this.savedNewOrder = { lines: this.orderLines(), index: this.orderLineIndex() };
    this.editingOrder.set(order);
    this.orderLines.set(order.items.map(item => ({
      productId: item.productId,
      quantity: item.quantity,
    })));
    this.orderLineIndex.set(0);
    this.error.set('');
    this.notice.set('');
    document.getElementById('order-form-title')?.focus();
  }

  cancelOrderEdit() {
    this.editingOrder.set(null);
    const availableIds = new Set(this.products().map(product => product.id));
    this.orderLines.set((this.savedNewOrder?.lines ?? [this.emptyOrderLine()]).map(line =>
      line.productId !== null && !availableIds.has(line.productId) ? { ...line, productId: null } : line,
    ));
    this.orderLineIndex.set(this.savedNewOrder?.index ?? 0);
    this.savedNewOrder = null;
  }

  async saveOrder() {
    const { estimate } = this.orderDraft();
    if (!estimate) return;

    const editing = this.editingOrder();
    await this.run(async () => {
      const saved = editing
        ? await this.api.updateOrder(editing.id, estimate.items)
        : await this.api.createOrder(estimate.items);

      if (editing) {
        this.cancelOrderEdit();
        this.notice.set('Modifiche salvate.');
      } else {
        this.orderLines.set([this.emptyOrderLine()]);
        this.orderLineIndex.set(0);
        this.notice.set('Ordine registrato.');
      }

      await this.load();
      const position = this.sortedOrders().findIndex(order => order.id === saved.id);
      if (position >= 0) this.setPage('orders', Math.floor(position / pageSize));
    });
  }

  private emptyOrderLine(): OrderDraftLine {
    return { productId: null, quantity: 1 };
  }

  async closeOrder(order: Order, status: ClosedStatus) {
    await this.run(async () => {
      await this.api.updateOrderStatus(order.id, status);
      this.notice.set(status === 'completed' ? 'Ordine completato.' : 'Ordine annullato.');
      await this.load();
    });
  }

  private async load() {
    const [products, orders, summary] = await Promise.all([
      this.api.products(), this.api.orders(), this.api.summary(),
    ]);
    this.products.set(products);
    this.setPage('products', this.productPage().index);
    this.orders.set(orders);
    this.summary.set(summary);

    const editing = this.editingOrder();
    if (editing && !orders.some(order => order.id === editing.id && order.status === 'pending')) {
      this.cancelOrderEdit();
    }

    const orderProducts = this.orderProducts();
    this.orderLines.update(lines => lines.map(line =>
      line.productId !== null && !orderProducts.has(line.productId) ? { ...line, productId: null } : line,
    ));
  }

  private async run(action: () => Promise<void>) {
    if (this.busy()) return;

    this.busy.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      await action();
    } catch (error) {
      const message = error instanceof HttpErrorResponse ? error.error?.message : undefined;
      this.error.set(typeof message === 'string'
        ? message
        : 'Impossibile aggiornare i dati. Verifica che i servizi siano avviati e riprova.');
    } finally {
      this.busy.set(false);
    }
  }
}
