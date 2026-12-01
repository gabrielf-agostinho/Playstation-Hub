import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { LucideTrophy } from '@lucide/angular';
import { TrophyType } from '../../core/api/api.models';

export const trophyTypeLabel: Record<TrophyType, string> = {
  platinum: 'Platina',
  gold: 'Ouro',
  silver: 'Prata',
  bronze: 'Bronze',
};

const trophyTypeColor: Record<TrophyType, string> = {
  platinum: 'text-[#b8c7ff]',
  gold: 'text-[#f5c542]',
  silver: 'text-[#c9ced8]',
  bronze: 'text-[#d08a52]',
};

/** A trophy icon in the color of its type, with the type as accessible text. */
@Component({
  selector: 'hub-trophy-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LucideTrophy],
  host: { class: 'inline-flex items-center' },
  template: `<svg lucideTrophy [size]="size()" [class]="color()" aria-hidden="true"></svg><span class="sr-only">{{ label() }}</span>`,
})
export class TrophyBadge {
  readonly type = input.required<TrophyType>();
  readonly size = input(16);
  protected readonly color = computed(() => trophyTypeColor[this.type()]);
  protected readonly label = computed(() => trophyTypeLabel[this.type()]);
}
