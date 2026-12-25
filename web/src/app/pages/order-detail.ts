import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../core/auth';
import { PurchaseOrderDetail } from '../core/models';
import { Action } from '../core/problem';
import { ErrorBox } from '../shared/error-box';
import { LoadState } from '../shared/load-state';
import { StatusBadge } from '../shared/status-badge';

@Component({
  selector: 'app-order-detail',
  imports: [RouterLink, DatePipe, DecimalPipe, ErrorBox, LoadState, StatusBadge],
  template: `
    <p><a routerLink="/purchase-orders">← Purchase orders</a></p>
    <app-load-state [resource]="order" />

    @if (order.hasValue()) {
      @let po = order.value();
      <div class="page-head">
        <h1>{{ po.number }} <app-status [status]="po.status" /></h1>
      </div>
      <p class="muted">
        {{ po.supplierName }} · created {{ po.createdAt | date: 'mediumDate' }} · total
        {{ po.total | number: '1.2-2' }}
      </p>

      <form (submit)="$event.preventDefault(); receive()">
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Line</th>
                <th scope="col">Product</th>
                <th scope="col" class="num">Ordered</th>
                <th scope="col" class="num">Unit price</th>
                <th scope="col" class="num">Received</th>
                <th scope="col" class="num">Invoiced</th>
                @if (canReceive()) {
                  <th scope="col">Receive now</th>
                }
              </tr>
            </thead>
            <tbody>
              @for (line of po.lines; track line.lineNo) {
                <tr>
                  <td>{{ line.lineNo }}</td>
                  <td>{{ line.sku }} · {{ line.productName }}</td>
                  <td class="num">{{ line.quantity | number }}</td>
                  <td class="num">{{ line.unitPrice | number: '1.2-2' }}</td>
                  <td class="num">{{ line.received | number }}</td>
                  <td class="num">{{ line.invoiced | number }}</td>
                  @if (canReceive()) {
                    <td>
                      <input
                        #qty
                        type="number"
                        class="qty"
                        min="0"
                        step="any"
                        [max]="line.quantity - line.received"
                        [value]="quantities()[line.lineNo] ?? ''"
                        [disabled]="line.received >= line.quantity"
                        [attr.aria-label]="'Quantity to receive for line ' + line.lineNo"
                        (input)="setQuantity(line.lineNo, qty.valueAsNumber)"
                      />
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>

        <app-errors [messages]="action.errors()" />
        @if (canReceive()) {
          <div class="actions">
            <button type="submit" [disabled]="action.busy()">Receive goods</button>
          </div>
        }
      </form>
    }
  `,
})
export class OrderDetailPage {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(Auth);

  readonly id = input.required<string>(); // route parameter
  protected readonly order = httpResource<PurchaseOrderDetail>(
    () => `/api/purchase-orders/${this.id()}`,
  );
  protected readonly canReceive = computed(
    () =>
      this.auth.role() === 'Warehouse' &&
      this.order.hasValue() &&
      this.order.value().status !== 'Received',
  );
  protected readonly quantities = signal<Record<number, number>>({});
  protected readonly action = new Action();

  protected setQuantity(lineNo: number, quantity: number) {
    this.quantities.update((all) => ({ ...all, [lineNo]: quantity }));
  }

  protected async receive() {
    const lines = Object.entries(this.quantities())
      .map(([lineNo, quantity]) => ({ lineNo: Number(lineNo), quantity }))
      .filter((line) => line.quantity > 0);
    if (!lines.length) {
      this.action.errors.set(['Enter a quantity for at least one line.']);
      return;
    }
    const updated = await this.action.run(
      this.http.post<PurchaseOrderDetail>(`/api/purchase-orders/${this.id()}/receipts`, { lines }),
    );
    if (updated) {
      this.order.set(updated);
      this.quantities.set({});
    }
  }
}
