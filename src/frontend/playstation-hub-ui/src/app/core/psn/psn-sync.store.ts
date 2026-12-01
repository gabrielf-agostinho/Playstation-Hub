import { Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { PsnSync } from '../api/api.models';
import { HubApi } from '../api/hub-api';
import { RealtimeService } from '../realtime/realtime.service';

/** The server-wide PSN synchronization: started by any device, followed by all of them. */
@Injectable({ providedIn: 'root' })
export class PsnSyncStore {
  private readonly api = inject(HubApi);
  private readonly current = signal<PsnSync | null>(null);

  readonly sync = this.current.asReadonly();
  readonly running = computed(() => this.current()?.status === 'running');

  constructor() {
    const realtime = inject(RealtimeService);
    realtime.psnSyncChanged.pipe(takeUntilDestroyed()).subscribe((sync) => this.current.set(sync));
    realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.load().catch(() => undefined));
  }

  async load(): Promise<void> {
    this.current.set(await firstValueFrom(this.api.getPsnSync()));
  }

  async start(): Promise<void> {
    this.current.set(await firstValueFrom(this.api.startPsnSync()));
  }
}

const phaseLabel = { library: 'biblioteca', trophies: 'troféus' } as const;

/** One-line description of a synchronization for status texts. */
export function describeSync(sync: PsnSync | null): string | null {
  if (!sync || sync.status === 'idle') {
    return null;
  }
  switch (sync.status) {
    case 'running': {
      const phase = sync.phase ? phaseLabel[sync.phase] : 'PSN';
      return sync.total ? `Sincronizando ${phase}: ${sync.processed} de ${sync.total}…` : `Sincronizando ${phase}…`;
    }
    case 'completed':
      return 'Sincronização concluída.';
    case 'partial':
      return `Sincronização concluída com ${sync.problems.length === 1 ? '1 item ignorado' : sync.problems.length + ' itens ignorados'}.`;
    case 'paused':
      return 'Sincronização pausada para respeitar o limite de requisições à PSN; ela continua automaticamente.';
    case 'failed':
      return `Sincronização falhou: ${sync.error ?? 'erro desconhecido'}`;
  }
}
