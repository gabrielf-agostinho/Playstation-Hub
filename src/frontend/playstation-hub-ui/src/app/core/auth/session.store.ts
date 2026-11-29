import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SessionState } from '../api/api.models';
import { HubApi } from '../api/hub-api';

const signedOut: SessionState = {
  authenticated: false,
  method: null,
  setupRequired: false,
  setupAllowed: false,
  desktopMode: false,
};

@Injectable({ providedIn: 'root' })
export class SessionStore {
  private readonly api = inject(HubApi);
  private readonly state = signal<SessionState>(signedOut);
  private readonly loadError = signal<string | null>(null);

  readonly session = this.state.asReadonly();
  readonly authenticated = computed(() => this.state().authenticated);
  readonly error = this.loadError.asReadonly();

  async refresh(): Promise<SessionState> {
    try {
      const session = await firstValueFrom(this.api.getSession());
      this.state.set(session);
      this.loadError.set(null);
      return session;
    } catch {
      this.state.set(signedOut);
      this.loadError.set('Não foi possível contactar o servidor do PlayStation Hub.');
      return signedOut;
    }
  }

  async login(password: string): Promise<void> {
    await firstValueFrom(this.api.login(password));
    await this.refresh();
  }

  async setup(password: string): Promise<void> {
    await firstValueFrom(this.api.setup(password));
    await this.refresh();
  }

  async logout(): Promise<void> {
    await firstValueFrom(this.api.logout());
    await this.refresh();
  }

  /** Called when the backend rejects the session (expired, password changed, server restarted). */
  markSignedOut(): void {
    this.state.update((current) => ({ ...current, authenticated: false, method: null }));
  }
}
