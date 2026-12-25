import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../core/auth';
import { InvoiceDetail, PurchaseOrderDetail } from '../core/models';
import { Action } from '../core/problem';
import { ErrorBox } from '../shared/error-box';
import { LoadState } from '../shared/load-state';
import { StatusBadge } from '../shared/status-badge';

@Component({
  selector: 'app-invoice-detail',
  imports: [RouterLink, DatePipe, DecimalPipe, ErrorBox, LoadState, StatusBadge],
  template: `
    <p><a routerLink="/invoices">← Invoices</a></p>
    <app-load-state [resource]="invoice" />

    @if (invoice.hasValue()) {
      @let inv = invoice.value();
      <div class="page-head">
        <h1>Invoice {{ inv.number }} <app-status [status]="inv.status" /></h1>
      </div>
      <p class="muted">
        {{ inv.supplierName }} · order
        <a [routerLink]="['/purchase-orders', inv.purchaseOrderId]">{{
          inv.purchaseOrderNumber
        }}</a>
        · total {{ inv.total | number: '1.2-2' }} · entered
        {{ inv.createdAt | date: 'mediumDate' }}
      </p>

      <h2>Discrepancies</h2>
      @if (inv.discrepancies.length) {
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Line</th>
                <th scope="col">Problem</th>
                <th scope="col" class="num">Expected</th>
                <th scope="col" class="num">Actual</th>
              </tr>
            </thead>
            <tbody>
              @for (item of inv.discrepancies; track $index) {
                <tr>
                  <td>{{ item.lineNo ?? 'Invoice' }}</td>
                  <td>
                    <app-status [status]="item.code" />
                    <div>{{ item.message }}</div>
                  </td>
                  <td class="num">{{ item.expected ?? '—' }}</td>
                  <td class="num flagged">{{ item.actual ?? '—' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p>Everything matches the purchase order and the goods received.</p>
      }

      <h2>Invoice compared with order</h2>
      <app-load-state [resource]="order" />
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Line</th>
              <th scope="col">Item</th>
              <th scope="col" class="num">Billed qty</th>
              <th scope="col" class="num">Billed price</th>
              <th scope="col" class="num split">Ordered qty</th>
              <th scope="col" class="num">Order price</th>
              <th scope="col" class="num">Received</th>
            </tr>
          </thead>
          <tbody>
            @for (row of comparison(); track $index) {
              <tr [class.flagged-row]="row.flagged">
                <td>{{ row.lineNo }}</td>
                <td>{{ row.sku }} · {{ row.description }}</td>
                <td class="num">{{ row.quantity | number }}</td>
                <td class="num">{{ row.unitPrice | number: '1.2-2' }}</td>
                <td class="num split">{{ (row.ordered?.quantity | number) ?? '—' }}</td>
                <td class="num">{{ (row.ordered?.unitPrice | number: '1.2-2') ?? '—' }}</td>
                <td class="num">{{ (row.ordered?.received | number) ?? '—' }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>

      @if (canDecide()) {
        <section class="card">
          <h2>Decision</h2>
          <label>
            Comment (required)
            <textarea rows="3" [value]="comment()" (input)="onComment($event)"></textarea>
          </label>
          <app-errors [messages]="action.errors()" />
          <div class="actions">
            <button type="button" [disabled]="decisionDisabled()" (click)="decide('approve')">
              Approve with override
            </button>
            <button
              type="button"
              class="danger"
              [disabled]="decisionDisabled()"
              (click)="decide('reject')"
            >
              Reject
            </button>
          </div>
        </section>
      } @else {
        <app-errors [messages]="action.errors()" />
      }

      <h2>History</h2>
      <ol class="plain history">
        @for (entry of inv.history; track $index) {
          <li>
            <strong>{{ entry.action }}</strong> by {{ entry.user }}
            <span class="muted">{{ entry.at | date: 'medium' }}</span>
            @if (entry.comment) {
              <div>{{ entry.comment }}</div>
            }
          </li>
        } @empty {
          <li class="muted">No history yet.</li>
        }
      </ol>
    }
  `,
})
export class InvoiceDetailPage {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(Auth);

  readonly id = input.required<string>(); // route parameter
  protected readonly invoice = httpResource<InvoiceDetail>(() => `/api/invoices/${this.id()}`);
  protected readonly order = httpResource<PurchaseOrderDetail>(() =>
    this.invoice.hasValue()
      ? `/api/purchase-orders/${this.invoice.value().purchaseOrderId}`
      : undefined,
  );

  /** Each invoice line next to the order line with the same SKU. */
  protected readonly comparison = computed(() => {
    if (!this.invoice.hasValue()) return [];
    const { lines, discrepancies } = this.invoice.value();
    const orderLines = this.order.hasValue() ? this.order.value().lines : [];
    return lines.map((line, index) => {
      const lineNo = line.lineNo ?? index + 1;
      return {
        ...line,
        lineNo,
        ordered: orderLines.find((ordered) => ordered.sku === line.sku),
        flagged: discrepancies.some((item) => item.lineNo === lineNo),
      };
    });
  });

  protected readonly canDecide = computed(
    () =>
      this.auth.role() === 'Finance' &&
      this.invoice.hasValue() &&
      this.invoice.value().status === 'NeedsReview',
  );
  protected readonly comment = signal('');
  protected readonly action = new Action();
  protected readonly decisionDisabled = computed(
    () => this.action.busy() || !this.comment().trim(),
  );

  protected onComment(event: Event) {
    this.comment.set((event.target as HTMLTextAreaElement).value);
  }

  protected async decide(decision: 'approve' | 'reject') {
    const updated = await this.action.run(
      this.http.post<InvoiceDetail>(`/api/invoices/${this.id()}/${decision}`, {
        comment: this.comment().trim(),
      }),
    );
    if (updated) {
      this.invoice.set(updated);
      this.comment.set('');
      this.order.reload();
    } else {
      // A 409 means the server re-matched or already decided the invoice.
      this.invoice.reload();
    }
  }
}
