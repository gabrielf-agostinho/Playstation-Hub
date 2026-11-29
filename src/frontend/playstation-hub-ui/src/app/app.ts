import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { SessionStore } from './core/auth/session.store';
import { HubLogo } from './shared/ui/hub-logo';

@Component({
  selector: 'hub-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, HubLogo],
  template: `
    @if (session.error(); as message) {
      <div class="grid min-h-dvh place-items-center px-4">
        <div class="max-w-sm text-center">
          <div class="flex justify-center"><hub-logo [size]="48" /></div>
          <h1 class="mt-5 text-lg font-semibold text-fg">Servidor indisponível</h1>
          <p class="mt-2 text-sm text-fg-muted">{{ message }}</p>
          <button type="button" class="btn-primary mt-6" (click)="retry()">Tentar novamente</button>
        </div>
      </div>
    } @else {
      <router-outlet />
    }
  `,
})
export class App {
  protected readonly session = inject(SessionStore);
  private readonly router = inject(Router);

  protected async retry(): Promise<void> {
    const state = await this.session.refresh();
    if (!this.session.error()) {
      await this.router.navigateByUrl(state.authenticated ? this.router.url : '/');
    }
  }
}
