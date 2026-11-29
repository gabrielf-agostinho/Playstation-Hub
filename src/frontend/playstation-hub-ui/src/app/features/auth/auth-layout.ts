import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { HubLogo } from '../../shared/ui/hub-logo';

@Component({
  selector: 'hub-auth-layout',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [HubLogo],
  host: { class: 'grid min-h-dvh place-items-center px-4 py-10' },
  template: `
    <div class="w-full max-w-sm fade-up">
      <div class="mb-8 flex flex-col items-center text-center">
        <hub-logo [size]="52" />
        <h1 class="mt-5 text-2xl font-semibold tracking-tight text-fg">{{ title() }}</h1>
        <p class="mt-2 text-sm text-fg-muted">{{ subtitle() }}</p>
      </div>
      <div class="panel p-6 shadow-2xl shadow-black/40"><ng-content /></div>
      <p class="mt-6 text-center text-xs text-fg-subtle">PlayStation Hub · execução local</p>
    </div>
  `,
})
export class AuthLayout {
  readonly title = input.required<string>();
  readonly subtitle = input.required<string>();
}
