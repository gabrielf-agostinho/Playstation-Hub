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
  LucidePower,
  LucideRefreshCw,
  LucideLoaderCircle,
  LucideRadio,
  LucideServer,
  LucideSettings,
  LucideTv,
  LucideUsers,
} from '@lucide/angular';
import { HostSettings, ModuleStatus, SystemStatusResponse, TrophySummary } from '../../core/api/api.models';
import { TrophyBadge } from '../../shared/trophies/trophy-badge';
import { HubApi } from '../../core/api/hub-api';
import { ConsoleStore } from '../../core/consoles/console.store';
import { describeError } from '../../core/api/problem';
import { PreferencesStore } from '../../core/preferences/preferences.store';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { DataFreshness, FreshnessBadge } from '../../shared/ui/freshness-badge';
import { ConsoleStateBadges } from '../../shared/console/console-state-badges';
import { effectiveState, presentReachability, statusFreshness, wakeBlocker } from '../../core/consoles/console-status';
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
    TrophyBadge,
    LucideServer,
    LucideDatabase,
    LucideRadio,
    LucideUsers,
    LucideGlobe,
    LucideLock,
    LucideTv,
    LucideArrowRight,
    LucideMonitorPlay,
    LucidePower,
    LucideRefreshCw,
    LucideLoaderCircle,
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
  /** Null until loaded or when trophies cannot be read; the card then explains how to get them. */
  protected readonly trophies = signal<TrophySummary | null>(null);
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

  /**
   * Each indicator declares its own freshness: values from the last check follow that check; historical
   * facts are confirmed once recorded; the last activity is estimated, because titles are only seen at checks.
   */
  protected readonly consoleFacts = computed<{ label: string; value: string; freshness: DataFreshness }[] | null>(() => {
    const console = this.primaryConsole();
    if (!console) {
      return null;
    }
    const { status } = console;
    const now = this.now();
    const live = statusFreshness(status, now, this.realtimeState());
    const relative = (iso: string) => formatRelative(iso, now);
    const playingNow = effectiveState(status, now) === 'online' && status.runningAppName;

    return [
      { label: 'Rede', value: presentReachability(status, now), freshness: live },
      {
        label: 'Última conexão',
        value: status.lastSeenAt ? relative(status.lastSeenAt) : 'Nunca',
        freshness: status.lastSeenAt ? 'confirmed' : 'unavailable',
      },
      playingNow
        ? { label: 'Última atividade', value: `Jogando ${status.runningAppName}`, freshness: live }
        : status.lastActivityName && status.lastActivityAt
          ? { label: 'Última atividade', value: `${status.lastActivityName} · ${relative(status.lastActivityAt)}`, freshness: 'estimated' as const }
          : { label: 'Última atividade', value: 'Sem dados', freshness: 'unavailable' as const },
      {
        label: 'Última verificação',
        value: status.lastCheckedAt ? relative(status.lastCheckedAt) : 'Nunca',
        freshness: live,
      },
    ];
  });

  protected readonly wakeBlocker = computed(() => {
    const console = this.primaryConsole();
    return console ? wakeBlocker(console, this.now()) : null;
  });

  protected readonly busy = signal<'wake' | 'check' | null>(null);
  protected readonly actionMessage = signal<{ ok: boolean; text: string } | null>(null);

  protected async wake(): Promise<void> {
    const console = this.primaryConsole();
    if (!console) {
      return;
    }
    await this.act('wake', async () => {
      const result = await this.consoles.wake(console.id);
      return { ok: result.outcome === 'succeeded' || result.outcome === 'alreadyOn', text: result.message };
    });
  }

  protected async check(): Promise<void> {
    const console = this.primaryConsole();
    if (!console) {
      return;
    }
    await this.act('check', async () => {
      await this.consoles.check(console.id);
      return null;
    });
  }

  private async act(kind: 'wake' | 'check', action: () => Promise<{ ok: boolean; text: string } | null>): Promise<void> {
    this.busy.set(kind);
    this.actionMessage.set(null);
    try {
      this.actionMessage.set(await action());
    } catch (error) {
      this.actionMessage.set({ ok: false, text: describeError(error, 'Não foi possível concluir a ação.') });
    } finally {
      this.busy.set(null);
    }
  }

  constructor() {
    this.realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.refresh());
    this.realtime.hostSettingsChanged.pipe(takeUntilDestroyed()).subscribe((settings) => this.host.set(settings));
    this.realtime.trophiesChanged.pipe(takeUntilDestroyed()).subscribe(() => void this.refresh());

    const timer = setInterval(() => this.now.set(Date.now()), 5_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));

    void this.refresh();
  }

  protected ago(iso: string): string {
    return formatRelative(iso, this.now());
  }

  protected async refresh(): Promise<void> {
    // The console and trophy cards report their own unavailability; they must not hide the system status.
    void this.consoles.load().catch(() => undefined);
    void firstValueFrom(this.api.getTrophySummary()).then(
      (summary) => this.trophies.set(summary),
      () => this.trophies.set(null),
    );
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
