import { Component, computed, input } from '@angular/core';

const TONES: Record<string, string> = {
  Approved: 'good',
  ApprovedWithOverride: 'good',
  Received: 'good',
  NeedsReview: 'warn',
  PartiallyReceived: 'warn',
  Rejected: 'bad',
};

@Component({
  selector: 'app-status',
  template: `<span class="badge" [class]="tone()">{{ label() }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<string>();
  protected readonly tone = computed(() => TONES[this.status()] ?? '');
  /** "PartiallyReceived" -> "Partially received" */
  protected readonly label = computed(() =>
    this.status().replace(/(?<=[a-z])[A-Z]/g, (letter) => ' ' + letter.toLowerCase()),
  );
}
