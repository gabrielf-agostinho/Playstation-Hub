import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { StatusPill, StatusTone } from './status-pill';

/**
 * How much the user can trust a displayed value. Every indicator about the environment declares one,
 * so unknown or old information is never presented as current.
 */
export type DataFreshness = 'confirmed' | 'estimated' | 'stale' | 'unavailable';

const presentation: Record<DataFreshness, { label: string; tone: StatusTone }> = {
  confirmed: { label: 'Confirmado', tone: 'success' },
  estimated: { label: 'Estimado', tone: 'accent' },
  stale: { label: 'Desatualizado', tone: 'warning' },
  unavailable: { label: 'Indisponível', tone: 'neutral' },
};

@Component({
  selector: 'hub-freshness-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [StatusPill],
  template: `<hub-status-pill [label]="view().label" [tone]="view().tone" [dot]="false" />`,
})
export class FreshnessBadge {
  readonly state = input.required<DataFreshness>();
  protected readonly view = computed(() => presentation[this.state()]);
}
