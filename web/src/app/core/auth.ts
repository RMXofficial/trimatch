import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, tap, throwError } from 'rxjs';
import { Role, Session } from './models';

const STORAGE_KEY = 'trimatch.session';

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly current = signal<Session | null>(
    JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? 'null'),
  );

  readonly session = this.current.asReadonly();
  readonly role = computed(() => this.current()?.role);

  login(email: string, password: string) {
    return this.http.post<Session>('/api/auth/login', { email, password }).pipe(
      tap((session) => {
        sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
        this.current.set(session);
      }),
    );
  }

  logout() {
    sessionStorage.removeItem(STORAGE_KEY);
    this.current.set(null);
    this.router.navigateByUrl('/login');
  }
}

/** Adds the JWT to every request and signs out when the API says it is no longer valid. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(Auth);
  const token = auth.session()?.token;
  if (!token) return next(req);

  return next(req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 401) auth.logout();
      return throwError(() => error);
    }),
  );
};

export const signedIn: CanActivateFn = () =>
  inject(Auth).session() ? true : inject(Router).parseUrl('/login');

/** The API enforces roles; this only keeps users away from forms they cannot submit. */
export const hasRole =
  (role: Role): CanActivateFn =>
  () =>
    inject(Auth).role() === role ? true : inject(Router).parseUrl('/');
