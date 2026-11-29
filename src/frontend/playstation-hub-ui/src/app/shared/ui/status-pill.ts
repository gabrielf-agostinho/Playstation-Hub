import { ChangeDetectionStrategy, Component, input } from '@angular/core';

export type StatusTone = 'success' | 'warning' | 'danger' | 'neutral' | 'accent';

@Component({
  selector: 'hub-status-pill',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-medium ring-1 ring-inset whitespace-nowrap',
    '[class]': 'toneClass[tone()]',
  },
  template: `
    @if (dot()) {
      <span class="size-1.5 rounded-full bg-current" [class.animate-pulse]="pulse()"></span>
    }
    {{ label() }}
  `,
})
export class StatusPill {
  readonly label = input.required<string>();
  readonly tone = input<StatusTone>('neutral');
  readonly dot = input(true);
  readonly pulse = input(false);

  protected readonly toneClass: Record<StatusTone, string> = {
    success: 'bg-success/10 text-success ring-success/20',
    warning: 'bg-warning/10 text-warning ring-warning/20',
    danger: 'bg-danger/10 text-danger ring-danger/20',
    neutral: 'bg-white/5 text-fg-muted ring-white/10',
    accent: 'bg-accent/10 text-accent ring-accent/25',
  };
}
