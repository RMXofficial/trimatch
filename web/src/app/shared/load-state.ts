import { Component, computed, input } from '@angular/core';
import { problemMessages } from '../core/problem';
import { ErrorBox } from './error-box';

/** Loading and error feedback for an httpResource. */
@Component({
  selector: 'app-load-state',
  imports: [ErrorBox],
  template: `
    @if (resource().isLoading()) {
      <p class="muted" role="status">Loading…</p>
    }
    <app-errors [messages]="errors()" />
  `,
})
export class LoadState {
  readonly resource = input.required<{ isLoading(): boolean; error(): unknown }>();
  protected readonly errors = computed(() => {
    const error = this.resource().error();
    return error ? problemMessages(error) : [];
  });
}
