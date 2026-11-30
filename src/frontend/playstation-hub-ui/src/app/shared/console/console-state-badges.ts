import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { ConsoleStatus } from '../../core/api/api.models';
import { effectiveState, presentState, statusFreshness } from '../../core/consoles/console-status';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { FreshnessBadge } from '../ui/freshness-badge';
import { StatusPill } from '../ui/status-pill';

@Component({
  selector: 'hub-console-state-badges',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [StatusPill, FreshnessBadge],
  host: { class: 'flex items-center gap-2' },
  template: `
    <hub-status-pill [label]="view().label" [tone]="view().tone" />
    <hub-freshness-badge [state]="freshness()" />
  `,
})
export class ConsoleStateBadges {
  private readonly realtime = inject(RealtimeService);

  readonly status = input.required<ConsoleStatus>();
  readonly now = input.required<number>();

  protected readonly view = computed(() => {
    const state = effectiveState(this.status(), this.now());
    const presentation = presentState(state);
    // A stale state still tells what was last observed, so the user is not left with nothing.
    return state === 'stale' && this.status().lastKnownState !== 'unknown'
      ? { ...presentation, label: `${presentState(this.status().lastKnownState).label} (desatualizado)` }
      : presentation;
  });

  protected readonly freshness = computed(() => statusFreshness(this.status(), this.now(), this.realtime.state()));
}
