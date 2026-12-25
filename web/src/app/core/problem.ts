import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';

/** Turns a failed request (RFC 7807 ProblemDetails) into readable messages. */
export function problemMessages(error: unknown): string[] {
  if (!(error instanceof HttpErrorResponse)) return ['Something went wrong.'];
  if (error.status === 0) return ['Cannot reach the server.'];

  const problem = typeof error.error === 'object' ? error.error : null;
  const fieldErrors = Object.values<string[]>(problem?.errors ?? {}).flat();
  if (fieldErrors.length) return fieldErrors;

  const message = problem?.detail ?? problem?.title;
  if (message) return [message];
  if (error.status === 403) return ['Your role is not allowed to do this.'];
  return [`Request failed (HTTP ${error.status}).`];
}

/** Busy flag and error messages for one user action (save, approve, upload...). */
export class Action {
  readonly busy = signal(false);
  readonly errors = signal<string[]>([]);

  /** Resolves to the response, or to undefined when the request failed. */
  async run<T>(request: Observable<T>): Promise<T | undefined> {
    this.busy.set(true);
    this.errors.set([]);
    try {
      return await firstValueFrom(request);
    } catch (error) {
      this.errors.set(problemMessages(error));
      return undefined;
    } finally {
      this.busy.set(false);
    }
  }
}
