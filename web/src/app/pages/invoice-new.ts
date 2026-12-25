import { DecimalPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Extraction, Id, InvoiceDetail, InvoiceLine, PurchaseOrder } from '../core/models';
import { Action } from '../core/problem';
import { ErrorBox } from '../shared/error-box';
import { LoadState } from '../shared/load-state';

const MAX_FILE_BYTES = 5 * 1024 * 1024;

@Component({
  selector: 'app-invoice-new',
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe, ErrorBox, LoadState],
  template: `
    <h1>Enter invoice</h1>

    <section class="card">
      <label>
        Prefill from a file (PDF or .txt, max 5 MB)
        <input
          type="file"
          accept=".pdf,.txt"
          [disabled]="upload.busy()"
          (change)="extract($event)"
        />
      </label>
      @if (upload.busy()) {
        <p class="muted" role="status">Reading the file…</p>
      }
      <app-errors [messages]="upload.errors()" />
      @if (extraction(); as result) {
        <div class="alert info" role="status">
          <p>
            Form filled by the
            {{ result.source === 'claude' ? 'AI extractor' : 'rule-based parser' }}. Check every
            value before submitting.
          </p>
          @for (warning of result.warnings; track $index) {
            <p>Warning: {{ warning }}</p>
          }
        </div>
      }
    </section>

    <app-load-state [resource]="orders" />

    <form class="card" [formGroup]="form" (ngSubmit)="save()">
      <label>
        Purchase order
        <select formControlName="purchaseOrderId">
          <option [ngValue]="null" disabled>Choose a purchase order</option>
          @if (orders.hasValue()) {
            @for (order of orders.value(); track order.id) {
              <option [ngValue]="order.id">{{ order.number }} · {{ order.supplierName }}</option>
            }
          }
        </select>
      </label>
      <div class="row">
        <label>Invoice number <input formControlName="number" /></label>
        <label>Stated total <input type="number" formControlName="total" step="0.01" /></label>
      </div>

      <div formArrayName="lines">
        @for (line of lines.controls; track line; let i = $index) {
          <fieldset [formGroupName]="i" class="line">
            <legend>Line {{ i + 1 }}</legend>
            <label>SKU <input formControlName="sku" /></label>
            <label class="grow">Description <input formControlName="description" /></label>
            <label
              >Quantity <input type="number" formControlName="quantity" min="0" step="any"
            /></label>
            <label>
              Unit price <input type="number" formControlName="unitPrice" min="0" step="0.01" />
            </label>
            <button
              type="button"
              class="secondary"
              [disabled]="lines.length === 1"
              (click)="lines.removeAt(i)"
              [attr.aria-label]="'Remove line ' + (i + 1)"
            >
              Remove
            </button>
          </fieldset>
        }
      </div>
      <button type="button" class="secondary" (click)="lines.push(newLine())">Add line</button>

      <p>
        <strong>Sum of lines: {{ linesTotal() | number: '1.2-2' }}</strong>
      </p>
      <app-errors [messages]="action.errors()" />
      <div class="actions">
        <button type="submit" [disabled]="action.busy() || upload.busy()">Submit and match</button>
        <a routerLink="/invoices">Cancel</a>
      </div>
    </form>
  `,
})
export class InvoiceNewPage {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);

  protected readonly orders = httpResource<PurchaseOrder[]>(() => '/api/purchase-orders');
  protected readonly action = new Action();
  protected readonly upload = new Action();
  protected readonly extraction = signal<Extraction | null>(null);
  protected readonly form = this.fb.group({
    purchaseOrderId: this.fb.control<Id | null>(null, Validators.required),
    number: this.fb.control('', Validators.required),
    total: this.fb.control<number | null>(null, Validators.required),
    lines: this.fb.array([this.newLine()]),
  });
  protected readonly lines = this.form.controls.lines;

  protected newLine(line?: InvoiceLine) {
    return this.fb.group({
      sku: this.fb.control(line?.sku ?? '', Validators.required),
      description: this.fb.control(line?.description ?? ''),
      quantity: this.fb.control<number | null>(line?.quantity ?? null, [
        Validators.required,
        Validators.min(0.01),
      ]),
      unitPrice: this.fb.control<number | null>(line?.unitPrice ?? null, [
        Validators.required,
        Validators.min(0),
      ]),
    });
  }

  protected linesTotal() {
    return this.lines
      .getRawValue()
      .reduce((sum, line) => sum + (line.quantity ?? 0) * (line.unitPrice ?? 0), 0);
  }

  protected async extract(event: Event) {
    const fileInput = event.target as HTMLInputElement;
    const file = fileInput.files?.[0];
    fileInput.value = ''; // so choosing the same file again fires "change"
    if (!file) return;

    this.extraction.set(null);
    if (file.size > MAX_FILE_BYTES) {
      this.upload.errors.set(['The file is larger than 5 MB.']);
      return;
    }
    const body = new FormData();
    body.append('file', file);
    const result = await this.upload.run(this.http.post<Extraction>('/api/invoices/extract', body));
    if (result) this.prefill(result);
  }

  /** Only fills the form; the user still reviews and submits. */
  private prefill(result: Extraction) {
    this.form.patchValue({ number: result.number ?? '', total: result.total });
    if (result.lines.length) {
      this.lines.clear();
      for (const line of result.lines) this.lines.push(this.newLine(line));
    }
    this.extraction.set(result);
  }

  protected async save() {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.action.errors.set([
        'Choose a purchase order and fill in the invoice number, total and every line.',
      ]);
      return;
    }
    const invoice = await this.action.run(
      this.http.post<InvoiceDetail>('/api/invoices', this.form.getRawValue()),
    );
    if (invoice) this.router.navigate(['/invoices', invoice.id]);
  }
}
