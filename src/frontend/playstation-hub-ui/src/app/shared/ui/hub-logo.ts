import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Original hub mark: a ring around a core, suggesting a central point that devices connect to. */
@Component({
  selector: 'hub-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.width]="size()" [attr.height]="size()" viewBox="0 0 32 32" fill="none" aria-hidden="true">
      <rect x="1" y="1" width="30" height="30" rx="9" class="fill-accent/15 stroke-accent/40" stroke-width="1.5" />
      <circle cx="16" cy="16" r="7.5" class="stroke-accent" stroke-width="2.25" />
      <circle cx="16" cy="16" r="2.75" class="fill-fg" />
      <circle cx="16" cy="8.5" r="1.6" class="fill-accent" />
    </svg>
  `,
})
export class HubLogo {
  readonly size = input(32);
}
