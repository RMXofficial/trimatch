import { DatePipe, DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../core/auth';
import { PurchaseOrder } from '../core/models';
import { LoadState } from '../shared/load-state';
import { StatusBadge } from '../shared/status-badge';

@Component({
  selector: 'app-orders',
  imports: [RouterLink, DatePipe, DecimalPipe, LoadState, StatusBadge],
  template: `
    <div class="page-head">
      <h1>Purchase orders</h1>
      @if (auth.role() === 'Purchasing') {
        <a class="button" routerLink="new">New purchase order</a>
      }
    </div>

    <app-load-state [resource]="orders" />

    @if (orders.hasValue()) {
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Number</th>
              <th scope="col">Supplier</th>
              <th scope="col">Created</th>
              <th scope="col" class="num">Total</th>
              <th scope="col">Status</th>
            </tr>
          </thead>
          <tbody>
            @for (order of orders.value(); track order.id) {
              <tr>
                <td>
                  <a [routerLink]="[order.id]">{{ order.number }}</a>
                </td>
                <td>{{ order.supplierName }}</td>
                <td>{{ order.createdAt | date: 'mediumDate' }}</td>
                <td class="num">{{ order.total | number: '1.2-2' }}</td>
                <td><app-status [status]="order.status" /></td>
              </tr>
            } @empty {
              <tr>
                <td colspan="5" class="muted">No purchase orders yet.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    }
  `,
})
export class OrdersPage {
  protected readonly auth = inject(Auth);
  protected readonly orders = httpResource<PurchaseOrder[]>(() => '/api/purchase-orders');
}
