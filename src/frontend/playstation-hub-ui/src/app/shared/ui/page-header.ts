import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'hub-page-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between' },
  template: `
    <div class="min-w-0">
      @if (eyebrow()) {
        <p class="mb-1 text-xs font-semibold uppercase tracking-[0.14em] text-accent">{{ eyebrow() }}</p>
      }
      <h1 class="text-2xl font-semibold tracking-tight text-fg sm:text-3xl">{{ title() }}</h1>
      @if (description()) {
        <p class="mt-1.5 max-w-2xl text-sm text-fg-muted">{{ description() }}</p>
      }
    </div>
    <div class="flex shrink-0 items-center gap-2"><ng-content /></div>
  `,
})
export class PageHeader {
  readonly title = input.required<string>();
  readonly description = input<string>();
  readonly eyebrow = input<string>();
}
