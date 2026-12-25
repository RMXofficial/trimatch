import { DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed } from '@angular/core';
import { Liability } from '../core/models';
import { LoadState } from '../shared/load-state';

@Component({
  selector: 'app-liabilities',
  imports: [DecimalPipe, LoadState],
  template: `
    <h1>Open liabilities</h1>
    <p class="muted">What is still owed, or may be owed, to each supplier.</p>
    <app-load-state [resource]="report" />

    @if (report.hasValue()) {
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Supplier</th>
              <th scope="col" class="num">Approved, unpaid</th>
              <th scope="col" class="num">Needs review</th>
              <th scope="col" class="num">Received, not invoiced</th>
            </tr>
          </thead>
          <tbody>
            @for (row of report.value(); track row.supplierId) {
              <tr>
                <th scope="row">{{ row.supplierName }}</th>
                <td class="num">{{ row.approvedUnpaid | number: '1.2-2' }}</td>
                <td class="num">{{ row.needsReview | number: '1.2-2' }}</td>
                <td class="num">{{ row.receivedNotInvoiced | number: '1.2-2' }}</td>
              </tr>
            } @empty {
              <tr>
                <td colspan="4" class="muted">No open liabilities.</td>
              </tr>
            }
          </tbody>
          <tfoot>
            <tr>
              <th scope="row">Total</th>
              <td class="num">{{ totals().approvedUnpaid | number: '1.2-2' }}</td>
              <td class="num">{{ totals().needsReview | number: '1.2-2' }}</td>
              <td class="num">{{ totals().receivedNotInvoiced | number: '1.2-2' }}</td>
            </tr>
          </tfoot>
        </table>
      </div>
    }
  `,
})
export class LiabilitiesPage {
  protected readonly report = httpResource<Liability[]>(() => '/api/reports/open-liabilities');
  protected readonly totals = computed(() => {
    const rows = this.report.hasValue() ? this.report.value() : [];
    const sum = (pick: (row: Liability) => number) =>
      rows.reduce((total, row) => total + pick(row), 0);
    return {
      approvedUnpaid: sum((row) => row.approvedUnpaid),
      needsReview: sum((row) => row.needsReview),
      receivedNotInvoiced: sum((row) => row.receivedNotInvoiced),
    };
  });
}
