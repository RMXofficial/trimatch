import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Auth } from './core/auth';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    @if (auth.session(); as session) {
      <a class="skip-link" href="#main" (click)="$event.preventDefault(); main.focus()">
        Skip to content
      </a>
      <header class="topbar">
        <strong>TriMatch</strong>
        <nav aria-label="Main">
          <a routerLink="/purchase-orders" routerLinkActive="active" ariaCurrentWhenActive="page">
            Purchase orders
          </a>
          <a routerLink="/invoices" routerLinkActive="active" ariaCurrentWhenActive="page">
            Invoices
          </a>
          <a routerLink="/liabilities" routerLinkActive="active" ariaCurrentWhenActive="page">
            Open liabilities
          </a>
        </nav>
        <span class="who">{{ session.email }} · {{ session.role }}</span>
        <button type="button" class="secondary" (click)="auth.logout()">Sign out</button>
      </header>
    }
    <main #main id="main" tabindex="-1">
      <router-outlet />
    </main>
  `,
})
export class App {
  protected readonly auth = inject(Auth);
}
