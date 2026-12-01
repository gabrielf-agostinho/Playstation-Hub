import { Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { PsnAccount, PsnStatus } from '../api/api.models';
import { HubApi } from '../api/hub-api';
import { RealtimeService } from '../realtime/realtime.service';
import { DataFreshness } from '../../shared/ui/freshness-badge';

/** The profile is re-read on demand or by synchronization; after this long it is shown as stale. */
const profileFreshForMs = 6 * 60 * 60 * 1_000;

@Injectable({ providedIn: 'root' })
export class PsnStore {
  private readonly api = inject(HubApi);
  private readonly realtime = inject(RealtimeService);
  private readonly current = signal<PsnStatus | null>(null);

  readonly status = this.current.asReadonly();
  readonly account = computed(() => this.current()?.account ?? null);

  constructor() {
    this.realtime.psnAccountChanged.pipe(takeUntilDestroyed()).subscribe((account) =>
      this.current.update((status) => (status ? { ...status, account } : status)),
    );
    this.realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.load().catch(() => undefined));
  }

  async load(): Promise<void> {
    this.current.set(await firstValueFrom(this.api.getPsnStatus()));
  }

  async connect(npsso: string, acceptRisks: boolean): Promise<PsnAccount> {
    return this.apply(await firstValueFrom(this.api.connectPsn(npsso, acceptRisks)));
  }

  async refresh(): Promise<PsnAccount> {
    return this.apply(await firstValueFrom(this.api.refreshPsnProfile()));
  }

  async disconnect(): Promise<void> {
    await firstValueFrom(this.api.disconnectPsn());
    this.current.update((status) => (status ? { ...status, account: null } : status));
  }

  /** Confirmed only while recent, connected, and while the realtime channel can report changes. */
  freshness(now: number): DataFreshness {
    const account = this.account();
    if (!account) {
      return 'unavailable';
    }
    const recent = now - new Date(account.profileSyncedAt).getTime() < profileFreshForMs;
    return account.status === 'connected' && recent && this.realtime.state() === 'connected' ? 'confirmed' : 'stale';
  }

  private apply(account: PsnAccount): PsnAccount {
    this.current.update((status) => (status ? { ...status, account } : status));
    return account;
  }
}
