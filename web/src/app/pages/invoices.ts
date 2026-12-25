import { DatePipe, DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../core/auth';
import { Invoice } from '../core/models';
import { LoadState } from '../shared/load-state';
import { StatusBadge } from '../shared/status-badge';

@Component({
  selector: 'app-invoices',
  imports: [RouterLink, DatePipe, DecimalPipe, LoadState, StatusBadge],
  template: `
    <div class="page-head">
      <h1>Invoices</h1>
      @if (auth.role() === 'Finance') {
        <a class="button" routerLink="new">Enter invoice</a>
      }
    </div>

    <label class="filter">
      Status
      <select #filter (change)="status.set(filter.value)">
        <option value="">All</option>
        <option value="NeedsReview">Needs review</option>
        <option value="Approved">Approved</option>
        <option value="ApprovedWithOverride">Approved with override</option>
        <option value="Rejected">Rejected</option>
      </select>
    </label>

    <app-load-state [resource]="invoices" />

    @if (invoices.hasValue()) {
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Number</th>
              <th scope="col">Supplier</th>
              <th scope="col">Purchase order</th>
              <th scope="col">Entered</th>
              <th scope="col" class="num">Total</th>
              <th scope="col">Status</th>
            </tr>
          </thead>
          <tbody>
            @for (invoice of invoices.value(); track invoice.id) {
              <tr>
                <td>
                  <a [routerLink]="[invoice.id]">{{ invoice.number }}</a>
                </td>
                <td>{{ invoice.supplierName }}</td>
                <td>
                  <a [routerLink]="['/purchase-orders', invoice.purchaseOrderId]">
                    {{ invoice.purchaseOrderNumber }}
                  </a>
                </td>
                <td>{{ invoice.createdAt | date: 'mediumDate' }}</td>
                <td class="num">{{ invoice.total | number: '1.2-2' }}</td>
                <td><app-status [status]="invoice.status" /></td>
              </tr>
            } @empty {
              <tr>
                <td colspan="6" class="muted">No invoices found.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    }
  `,
})
export class InvoicesPage {
  protected readonly auth = inject(Auth);
  protected readonly status = signal('');
  protected readonly invoices = httpResource<Invoice[]>(() => ({
    url: '/api/invoices',
    params: this.status() ? { status: this.status() } : undefined,
  }));
}
