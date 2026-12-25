import { Component, input } from '@angular/core';

@Component({
  selector: 'app-errors',
  template: `
    @if (messages().length) {
      <div class="alert error" role="alert">
        @for (message of messages(); track $index) {
          <p>{{ message }}</p>
        }
      </div>
    }
  `,
})
export class ErrorBox {
  readonly messages = input.required<string[]>();
}
