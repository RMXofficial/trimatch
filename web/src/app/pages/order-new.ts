import { DecimalPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Id, Product, PurchaseOrderDetail, Supplier } from '../core/models';
import { Action } from '../core/problem';
import { ErrorBox } from '../shared/error-box';
import { LoadState } from '../shared/load-state';

@Component({
  selector: 'app-order-new',
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe, ErrorBox, LoadState],
  template: `
    <h1>New purchase order</h1>
    <app-load-state [resource]="suppliers" />
    <app-load-state [resource]="products" />

    <form class="card" [formGroup]="form" (ngSubmit)="save()">
      <label>
        Supplier
        <select formControlName="supplierId">
          <option [ngValue]="null" disabled>Choose a supplier</option>
          @if (suppliers.hasValue()) {
            @for (supplier of suppliers.value(); track supplier.id) {
              <option [ngValue]="supplier.id">{{ supplier.name }}</option>
            }
          }
        </select>
      </label>

      <div formArrayName="lines">
        @for (line of lines.controls; track line; let i = $index) {
          <fieldset [formGroupName]="i" class="line">
            <legend>Line {{ i + 1 }}</legend>
            <label class="grow">
              Product
              <select formControlName="productId">
                <option [ngValue]="null" disabled>Choose a product</option>
                @if (products.hasValue()) {
                  @for (product of products.value(); track product.id) {
                    <option [ngValue]="product.id">{{ product.sku }} · {{ product.name }}</option>
                  }
                }
              </select>
            </label>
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
        <strong>Total: {{ total() | number: '1.2-2' }}</strong>
      </p>
      <app-errors [messages]="action.errors()" />
      <div class="actions">
        <button type="submit" [disabled]="action.busy()">Create order</button>
        <a routerLink="/purchase-orders">Cancel</a>
      </div>
    </form>
  `,
})
export class OrderNewPage {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);

  protected readonly suppliers = httpResource<Supplier[]>(() => '/api/suppliers');
  protected readonly products = httpResource<Product[]>(() => '/api/products');
  protected readonly action = new Action();
  protected readonly form = this.fb.group({
    supplierId: this.fb.control<Id | null>(null, Validators.required),
    lines: this.fb.array([this.newLine()]),
  });
  protected readonly lines = this.form.controls.lines;

  protected newLine() {
    return this.fb.group({
      productId: this.fb.control<Id | null>(null, Validators.required),
      quantity: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01)]),
      unitPrice: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01)]),
    });
  }

  protected total() {
    return this.lines
      .getRawValue()
      .reduce((sum, line) => sum + (line.quantity ?? 0) * (line.unitPrice ?? 0), 0);
  }

  protected async save() {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.action.errors.set(['Choose a supplier and complete every line with positive values.']);
      return;
    }
    const order = await this.action.run(
      this.http.post<PurchaseOrderDetail>('/api/purchase-orders', this.form.getRawValue()),
    );
    if (order) this.router.navigate(['/purchase-orders', order.id]);
  }
}
