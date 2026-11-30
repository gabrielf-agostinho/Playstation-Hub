import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  LucideArrowRight,
  LucideBot,
  LucideDatabase,
  LucideGlobe,
  LucideLock,
  LucideMonitorPlay,
  LucideRadio,
  LucideServer,
  LucideSettings,
  LucideTv,
  LucideUsers,
} from '@lucide/angular';
import { HostSettings, ModuleStatus, SystemStatusResponse } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { ConsoleStore } from '../../core/consoles/console.store';
import { describeError } from '../../core/api/problem';
import { PreferencesStore } from '../../core/preferences/preferences.store';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { DataFreshness, FreshnessBadge } from '../../shared/ui/freshness-badge';
import { ConsoleStateBadges } from '../../shared/console/console-state-badges';
import { presentReachability } from '../../core/consoles/console-status';
import { PageHeader } from '../../shared/ui/page-header';
import { StatusPill } from '../../shared/ui/status-pill';
import { formatDuration, formatRelative } from '../../shared/time';

const integrationKeys = ['console', 'remote-play', 'psn', 'automation', 'assistant'];

@Component({
  selector: 'hub-dashboard',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    PageHeader,
    StatusPill,
    FreshnessBadge,
    ConsoleStateBadges,
    LucideServer,
    LucideDatabase,
    LucideRadio,
    LucideUsers,
    LucideGlobe,
    LucideLock,
    LucideTv,
    LucideArrowRight,
    LucideMonitorPlay,
    LucideBot,
    LucideSettings,
  ],
  templateUrl: './dashboard.html',
})
export class Dashboard {
  private readonly api = inject(HubApi);
  private readonly realtime = inject(RealtimeService);
  protected readonly preferences = inject(PreferencesStore);
  protected readonly consoles = inject(ConsoleStore);

  protected readonly status = signal<SystemStatusResponse | null>(null);
  protected readonly host = signal<HostSettings | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly now = signal(Date.now());

  protected readonly realtimeState = this.realtime.state;
  protected readonly connectedClients = computed(() => this.realtime.connectedClients() ?? this.status()?.connectedClients ?? null);

  /** Values fetched over REST stay "confirmed" only while the realtime channel can tell us about changes. */
  protected readonly freshness = computed<DataFreshness>(() => {
    if (!this.status()) {
      return 'unavailable';
    }
    return this.realtimeState() === 'connected' ? 'confirmed' : 'stale';
  });

  protected readonly uptime = computed(() => {
    const status = this.status();
    return status ? formatDuration(this.now() - new Date(status.system.startedAt).getTime()) : '—';
  });

  protected readonly checkedAgo = computed(() => {
    const status = this.status();
    return status ? formatRelative(status.system.checkedAt, this.now()) : null;
  });

  protected readonly integrations = computed<ModuleStatus[]>(
    () => this.status()?.system.modules.filter((module) => integrationKeys.includes(module.key)) ?? [],
  );

  protected readonly primaryConsole = computed(() => this.consoles.consoles()?.[0] ?? null);

  protected readonly consoleFacts = computed(() => {
    const console = this.primaryConsole();
    if (!console) {
      return null;
    }
    const { status } = console;
    const relative = (iso: string | null) => (iso ? formatRelative(iso, this.now()) : null);
    return {
      network: presentReachability(status, this.now()),
      lastSeen: relative(status.lastSeenAt) ?? 'Nunca',
      lastChange: relative(status.stateChangedAt),
      lastCheck: relative(status.lastCheckedAt),
    };
  });

  constructor() {
    this.realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.refresh());
    this.realtime.hostSettingsChanged.pipe(takeUntilDestroyed()).subscribe((settings) => this.host.set(settings));

    const timer = setInterval(() => this.now.set(Date.now()), 5_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));

    void this.refresh();
  }

  protected async refresh(): Promise<void> {
    // The console card reports its own unavailability; it must not hide the system status.
    void this.consoles.load().catch(() => undefined);
    try {
      const [status, host] = await Promise.all([
        firstValueFrom(this.api.getSystemStatus()),
        firstValueFrom(this.api.getHostSettings()),
      ]);
      this.status.set(status);
      this.host.set(host);
      this.now.set(Date.now());
      this.error.set(null);
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível obter o estado do sistema.'));
    }
  }
}
