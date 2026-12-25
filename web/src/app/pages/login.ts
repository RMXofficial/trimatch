import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { Auth } from '../core/auth';
import { Action } from '../core/problem';
import { ErrorBox } from '../shared/error-box';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, ErrorBox],
  template: `
    <section class="card narrow">
      <h1>Sign in to TriMatch</h1>
      <p class="muted">Three-way matching of purchase orders, goods receipts and invoices.</p>

      <form [formGroup]="form" (ngSubmit)="submit()">
        <app-errors [messages]="action.errors()" />
        <label>Email <input type="email" formControlName="email" autocomplete="username" /></label>
        <label>
          Password
          <input type="password" formControlName="password" autocomplete="current-password" />
        </label>
        <button type="submit" [disabled]="form.invalid || action.busy()">Sign in</button>
      </form>

      <h2>Demo users</h2>
      <p class="muted">Fictional seed accounts. Choose one to fill in the form.</p>
      <ul class="plain">
        @for (user of demoUsers; track user.email) {
          <li>
            <button type="button" class="secondary block" (click)="use(user.email)">
              <strong>{{ user.role }}</strong> {{ user.email }}
              <span class="muted">{{ user.can }}</span>
            </button>
          </li>
        }
      </ul>
      <p class="muted">
        Password for all: <code>{{ demoPassword }}</code>
      </p>
    </section>
  `,
})
export class LoginPage {
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);

  protected readonly demoPassword = 'Demo123!';
  protected readonly demoUsers = [
    { role: 'Purchasing', email: 'purchasing@trimatch.test', can: 'Creates purchase orders' },
    { role: 'Warehouse', email: 'warehouse@trimatch.test', can: 'Receives goods' },
    { role: 'Finance', email: 'finance@trimatch.test', can: 'Enters and decides invoices' },
  ];
  protected readonly action = new Action();
  protected readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  protected use(email: string) {
    this.form.setValue({ email, password: this.demoPassword });
  }

  protected async submit() {
    const { email, password } = this.form.getRawValue();
    if (await this.action.run(this.auth.login(email, password))) {
      this.router.navigateByUrl('/');
    }
  }
}
