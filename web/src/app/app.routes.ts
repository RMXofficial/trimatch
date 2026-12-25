import { Routes } from '@angular/router';
import { hasRole, signedIn } from './core/auth';
import { InvoiceDetailPage } from './pages/invoice-detail';
import { InvoiceNewPage } from './pages/invoice-new';
import { InvoicesPage } from './pages/invoices';
import { LiabilitiesPage } from './pages/liabilities';
import { LoginPage } from './pages/login';
import { OrderDetailPage } from './pages/order-detail';
import { OrderNewPage } from './pages/order-new';
import { OrdersPage } from './pages/orders';

export const routes: Routes = [
  { path: 'login', title: 'Sign in · TriMatch', component: LoginPage },
  {
    path: '',
    canActivateChild: [signedIn],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'purchase-orders' },
      { path: 'purchase-orders', title: 'Purchase orders · TriMatch', component: OrdersPage },
      {
        path: 'purchase-orders/new',
        title: 'New purchase order · TriMatch',
        component: OrderNewPage,
        canActivate: [hasRole('Purchasing')],
      },
      {
        path: 'purchase-orders/:id',
        title: 'Purchase order · TriMatch',
        component: OrderDetailPage,
      },
      { path: 'invoices', title: 'Invoices · TriMatch', component: InvoicesPage },
      {
        path: 'invoices/new',
        title: 'Enter invoice · TriMatch',
        component: InvoiceNewPage,
        canActivate: [hasRole('Finance')],
      },
      { path: 'invoices/:id', title: 'Invoice · TriMatch', component: InvoiceDetailPage },
      { path: 'liabilities', title: 'Open liabilities · TriMatch', component: LiabilitiesPage },
    ],
  },
  { path: '**', redirectTo: '' },
];
