import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Role } from '../core/models';
import { problemMessages } from '../core/problem';
import { InvoiceDetailPage } from './invoice-detail';
import { InvoiceNewPage } from './invoice-new';

function setup(role: Role) {
  sessionStorage.setItem('trimatch.session', JSON.stringify({ token: 't', email: 'x', role }));
  TestBed.configureTestingModule({
    providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
  });
  return TestBed.inject(HttpTestingController);
}

/** Lets pending requests and re-rendering finish. */
const settle = () => new Promise((resolve) => setTimeout(resolve));

afterEach(() => sessionStorage.clear());

describe('problemMessages', () => {
  it('prefers field errors, then detail', () => {
    const validation = new HttpErrorResponse({
      status: 400,
      error: { title: 'Invalid', errors: { number: ['Number is required.'] } },
    });
    const conflict = new HttpErrorResponse({ status: 409, error: { detail: 'Already decided.' } });

    expect(problemMessages(validation)).toEqual(['Number is required.']);
    expect(problemMessages(conflict)).toEqual(['Already decided.']);
  });
});

describe('invoice detail', () => {
  const invoice = {
    id: 1,
    number: 'INV-1',
    purchaseOrderId: 2,
    status: 'NeedsReview',
    total: 10,
    createdAt: '2026-01-01',
    lines: [{ sku: 'A', description: 'Item', quantity: 1, unitPrice: 10 }],
    discrepancies: [
      { code: 'PriceMismatch', lineNo: 1, expected: 9, actual: 10, message: 'Price differs.' },
    ],
    history: [],
  };

  async function render(role: Role) {
    const http = setup(role);
    const fixture = TestBed.createComponent(InvoiceDetailPage);
    fixture.componentRef.setInput('id', '1');
    TestBed.tick();
    http.expectOne('/api/invoices/1').flush(invoice);
    await settle();
    TestBed.tick();
    http.expectOne('/api/purchase-orders/2').flush({ lines: [] });
    await settle();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('offers approve and reject to Finance', async () => {
    const page = await render('Finance');
    expect(page.textContent).toContain('Price differs.');
    expect(page.textContent).toContain('Approve with override');
  });

  it('hides the decision from other roles', async () => {
    const page = await render('Warehouse');
    expect(page.textContent).not.toContain('Approve with override');
  });
});

describe('invoice entry', () => {
  it('prefills the form from an uploaded file', async () => {
    const http = setup('Finance');
    const fixture = TestBed.createComponent(InvoiceNewPage);
    fixture.detectChanges();
    http.expectOne('/api/purchase-orders').flush([]);

    const page = fixture.nativeElement as HTMLElement;
    const fileInput = page.querySelector<HTMLInputElement>('input[type=file]')!;
    Object.defineProperty(fileInput, 'files', { value: [new File(['x'], 'invoice.txt')] });
    fileInput.dispatchEvent(new Event('change'));
    http.expectOne('/api/invoices/extract').flush({
      source: 'rules',
      number: 'INV-9',
      total: 30,
      lines: [
        { sku: 'A', description: 'Item A', quantity: 1, unitPrice: 10 },
        { sku: 'B', description: 'Item B', quantity: 2, unitPrice: 10 },
      ],
      warnings: ['Check the total.'],
    });
    await settle();
    fixture.detectChanges();

    expect(page.querySelectorAll('fieldset').length).toBe(2);
    expect(page.querySelector<HTMLInputElement>('input[formControlName=number]')!.value).toBe(
      'INV-9',
    );
    expect(page.textContent).toContain('Check the total.');
  });
});
