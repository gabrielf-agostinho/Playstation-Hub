import { DOCUMENT, Injectable, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { Preferences, PreferencesUpdate } from '../api/api.models';
import { HubApi } from '../api/hub-api';
import { RealtimeService } from '../realtime/realtime.service';

/** Holds the user's preferences and applies the visual ones to the document. */
@Injectable({ providedIn: 'root' })
export class PreferencesStore {
  private readonly api = inject(HubApi);
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<Preferences | null>(null);

  readonly preferences = this.current.asReadonly();
  readonly hubName = computed(() => this.current()?.hubName ?? 'PlayStation Hub');

  constructor() {
    const realtime = inject(RealtimeService);
    realtime.preferencesChanged.pipe(takeUntilDestroyed()).subscribe((preferences) => this.current.set(preferences));
    realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.load());

    effect(() => {
      const preferences = this.current();
      const root = this.document.documentElement;
      root.dataset['accent'] = preferences?.accentColor ?? 'blue';
      root.toggleAttribute('data-reduce-motion', preferences?.reduceMotion ?? false);
    });
  }

  async load(): Promise<void> {
    this.current.set(await firstValueFrom(this.api.getPreferences()));
  }

  async update(changes: Partial<PreferencesUpdate>): Promise<Preferences> {
    const base = this.current() ?? (await firstValueFrom(this.api.getPreferences()));
    const updated = await firstValueFrom(
      this.api.updatePreferences({
        hubName: changes.hubName ?? base.hubName,
        accentColor: changes.accentColor ?? base.accentColor,
        reduceMotion: changes.reduceMotion ?? base.reduceMotion,
        sidebarCollapsed: changes.sidebarCollapsed ?? base.sidebarCollapsed,
      }),
    );
    this.current.set(updated);
    return updated;
  }
}
