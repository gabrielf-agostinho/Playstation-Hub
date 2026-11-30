import { Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { DiscoveredConsole, DiscoverySnapshot, GameConsole } from '../api/api.models';
import { HubApi } from '../api/hub-api';
import { RealtimeService } from '../realtime/realtime.service';

/** The server-wide network scan. Any device can start or cancel it; all of them follow its progress. */
@Injectable({ providedIn: 'root' })
export class DiscoveryStore {
  private readonly api = inject(HubApi);
  private readonly current = signal<DiscoverySnapshot | null>(null);

  readonly snapshot = this.current.asReadonly();
  readonly running = computed(() => this.current()?.status === 'running');

  constructor() {
    const realtime = inject(RealtimeService);
    realtime.discoveryChanged.pipe(takeUntilDestroyed()).subscribe((snapshot) => this.apply(snapshot));
    realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.load().catch(() => undefined));
  }

  async load(): Promise<void> {
    this.apply(await firstValueFrom(this.api.getDiscovery()));
  }

  async start(): Promise<void> {
    this.apply(await firstValueFrom(this.api.startDiscovery()));
  }

  async cancel(): Promise<void> {
    await firstValueFrom(this.api.cancelDiscovery());
  }

  /** Snapshots may arrive out of order (REST response vs. SignalR push); never go back to an older scan state. */
  private apply(snapshot: DiscoverySnapshot): void {
    const previous = this.current();
    const sameScan = previous?.startedAt === snapshot.startedAt;
    if (sameScan && previous.status !== 'running' && snapshot.status === 'running') {
      return;
    }
    if (sameScan && previous.status === snapshot.status && previous.consoles.length > snapshot.consoles.length) {
      return;
    }
    this.current.set(snapshot);
  }
}

/** The registered console a discovery result corresponds to, matched by host-id first, then by address. */
export function matchRegistered(found: DiscoveredConsole, consoles: readonly GameConsole[]): GameConsole | null {
  return (
    (found.hostId ? consoles.find((c) => c.hostId === found.hostId) : undefined) ??
    consoles.find((c) => c.ipAddress === found.ipAddress) ??
    null
  );
}
