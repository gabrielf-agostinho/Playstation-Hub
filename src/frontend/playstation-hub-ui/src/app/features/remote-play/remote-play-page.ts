import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  LucideChevronLeft,
  LucideChevronRight,
  LucideCircleAlert,
  LucideHistory,
  LucideLoaderCircle,
  LucideMonitorPlay,
  LucidePackage,
  LucidePlay,
  LucideSquare,
} from '@lucide/angular';
import {
  ChiakiInstallationKind,
  RemotePlaySession,
  RemotePlaySessionPage,
  RemotePlaySessionState,
  RemotePlayStatus,
} from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError } from '../../core/api/problem';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { consoleClock } from '../../shared/console/console-clock';
import { formatDateTime, formatDuration } from '../../shared/time';
import { PageHeader } from '../../shared/ui/page-header';
import { StatusPill, StatusTone } from '../../shared/ui/status-pill';
import { RemotePlaySettingsForm } from './remote-play-settings';

const kindLabel: Record<ChiakiInstallationKind, string> = { native: 'Instalação nativa', flatpak: 'Flatpak', appImage: 'AppImage' };

const statePresentation: Record<RemotePlaySessionState, { label: string; tone: StatusTone }> = {
  starting: { label: 'Iniciando', tone: 'accent' },
  active: { label: 'Ativa', tone: 'success' },
  ended: { label: 'Encerrada', tone: 'neutral' },
  failed: { label: 'Falhou', tone: 'danger' },
  interrupted: { label: 'Interrompida', tone: 'warning' },
};

const historyPageSize = 10;

@Component({
  selector: 'hub-remote-play-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterLink,
    PageHeader,
    StatusPill,
    RemotePlaySettingsForm,
    LucideMonitorPlay,
    LucidePackage,
    LucidePlay,
    LucideSquare,
    LucideLoaderCircle,
    LucideCircleAlert,
    LucideHistory,
    LucideChevronLeft,
    LucideChevronRight,
  ],
  template: `
    <div class="space-y-6 fade-up">
      <hub-page-header title="Remote Play" description="Sessões de Remote Play abertas pelo hub com o Chiaki-ng, neste computador.">
        @if (status(); as s) {
          @if (s.currentSession) {
            <hub-status-pill label="Sessão em andamento" tone="success" [pulse]="true" />
          } @else if (anyReady()) {
            <hub-status-pill label="Pronto" tone="success" />
          } @else {
            <hub-status-pill label="Configuração necessária" tone="warning" />
          }
        }
      </hub-page-header>

      @if (loadError(); as message) {
        <div class="alert alert-danger" role="alert">
          <span class="flex-1">{{ message }}</span>
          <button type="button" class="btn-ghost -my-1" (click)="refresh()">Tentar novamente</button>
        </div>
      }

      @if (status(); as s) {
        <!-- Current session -->
        @if (s.currentSession; as session) {
          <section class="panel relative overflow-hidden p-6" aria-labelledby="session-title">
            <div class="pointer-events-none absolute -top-24 -right-24 size-72 rounded-full bg-success/10 blur-3xl"></div>
            <div class="relative flex flex-wrap items-center justify-between gap-4">
              <div class="flex items-center gap-4">
                <div class="grid size-12 place-items-center rounded-2xl bg-success/10 ring-1 ring-success/25">
                  <svg lucideMonitorPlay [size]="22" class="text-success"></svg>
                </div>
                <div>
                  <h2 id="session-title" class="text-lg font-semibold text-fg">{{ session.consoleName }}</h2>
                  <p class="text-sm text-fg-muted">{{ session.client }} · iniciada {{ formatDateTime(session.startedAt) }} · {{ elapsed(session) }}</p>
                </div>
              </div>
              <div class="flex items-center gap-3">
                <hub-status-pill [label]="present(session.state).label" [tone]="present(session.state).tone" [pulse]="session.state === 'starting'" />
                <button type="button" class="btn-secondary" [disabled]="stopping()" (click)="stop(session)">
                  @if (stopping()) { <svg lucideLoaderCircle [size]="15" class="animate-spin"></svg> } @else { <svg lucideSquare [size]="15"></svg> }
                  Encerrar sessão
                </button>
              </div>
            </div>
            <p class="relative mt-4 text-xs text-fg-subtle">A janela do Chiaki-ng abre no computador onde o hub está rodando.</p>
          </section>
        }

        @if (lastEnded(); as ended) {
          @if (ended.state === 'failed' || ended.state === 'interrupted') {
            <p class="alert alert-danger" role="alert">
              <svg lucideCircleAlert [size]="18" class="mt-0.5 shrink-0"></svg>
              <span>A sessão com {{ ended.consoleName }} {{ ended.state === 'failed' ? 'falhou' : 'foi interrompida' }}: {{ ended.error }}</span>
            </p>
          }
        }

        <div class="grid gap-6 xl:grid-cols-3">
          <!-- Consoles -->
          <section class="panel p-6 xl:col-span-2" aria-labelledby="consoles-title">
            <h2 id="consoles-title" class="panel-title">Consoles</h2>
            @if (s.consoles.length === 0) {
              <p class="mt-4 text-sm text-fg-muted">
                Nenhum console cadastrado. <a routerLink="/console" class="text-accent hover:underline">Cadastre o console</a> para iniciar sessões.
              </p>
            }
            <ul class="mt-4 space-y-3">
              @for (console of s.consoles; track console.consoleId) {
                <li class="rounded-xl bg-white/[0.02] p-4 ring-1 ring-line">
                  <div class="flex flex-wrap items-center justify-between gap-3">
                    <div class="min-w-0">
                      <p class="truncate text-sm font-medium text-fg">{{ console.consoleName }}</p>
                      <p class="text-xs text-fg-subtle">
                        <span class="font-mono">{{ console.ipAddress }}</span>
                        @if (console.clientRegistration) { · registro “{{ console.clientRegistration }}” no Chiaki-ng }
                      </p>
                    </div>
                    <button
                      type="button"
                      class="btn-primary"
                      [disabled]="!console.ready || !!s.currentSession || starting() !== null"
                      (click)="start(console.consoleId)"
                    >
                      @if (starting() === console.consoleId) { <svg lucideLoaderCircle [size]="15" class="animate-spin"></svg> } @else { <svg lucidePlay [size]="15"></svg> }
                      Iniciar sessão
                    </button>
                  </div>
                  @if (console.problems.length > 0) {
                    <ul class="mt-3 space-y-1.5">
                      @for (problem of console.problems; track problem.code) {
                        <li class="flex gap-2 text-xs text-fg-muted"><svg lucideCircleAlert [size]="14" class="mt-0.5 shrink-0 text-warning"></svg>{{ problem.message }}</li>
                      }
                    </ul>
                  }
                  @if (startError(); as error) {
                    @if (error.consoleId === console.consoleId) {
                      <p class="alert alert-danger mt-3" role="alert">{{ error.message }}</p>
                    }
                  }
                </li>
              }
            </ul>
          </section>

          <!-- Installation -->
          <section class="panel p-6" aria-labelledby="install-title">
            <h2 id="install-title" class="flex items-center gap-2.5 panel-title"><svg lucidePackage [size]="17" class="text-accent"></svg>Chiaki-ng</h2>
            @if (s.installation; as installation) {
              <dl class="mt-4 space-y-3 text-sm">
                <div><dt class="text-xs text-fg-subtle">Instalação</dt><dd class="text-fg">{{ kindLabel[installation.kind] }}{{ installation.isCustom ? ' (configurada)' : ' (detectada)' }}</dd></div>
                <div><dt class="text-xs text-fg-subtle">Versão</dt><dd [class]="installation.version ? 'text-fg' : 'text-fg-subtle'">{{ installation.version ?? 'Não identificada' }}</dd></div>
                <div><dt class="text-xs text-fg-subtle">Local</dt><dd class="break-all font-mono text-xs text-fg-muted">{{ installation.location }}</dd></div>
                @if (s.clientConfigLocation) {
                  <div><dt class="text-xs text-fg-subtle">Registros lidos de</dt><dd class="break-all font-mono text-xs text-fg-muted">{{ s.clientConfigLocation }}</dd></div>
                }
              </dl>
            } @else {
              <div class="mt-4 space-y-2 text-sm text-fg-muted">
                <p class="font-medium text-fg">Chiaki-ng não encontrado</p>
                <p>Instale pelo Flathub:</p>
                <pre class="overflow-x-auto rounded-lg bg-surface px-3 py-2 font-mono text-xs text-fg ring-1 ring-line">flatpak install -y io.github.streetpea.Chiaki4deck</pre>
                <p>
                  ou baixe um AppImage nas
                  <a href="https://github.com/streetpea/chiaki-ng/releases" target="_blank" rel="noopener noreferrer" class="text-accent hover:underline">versões do Chiaki-ng</a>
                  e informe o caminho abaixo.
                </p>
              </div>
            }
            @if (!s.graphicalSession) {
              <p class="alert alert-warning mt-4" role="status">O hub não está numa sessão gráfica e não conseguirá abrir a janela do Chiaki-ng.</p>
            }
            <div class="mt-6 border-t border-line pt-5">
              <hub-remote-play-settings [settings]="s.settings" (changed)="refresh()" />
            </div>
          </section>
        </div>
      } @else if (!loadError()) {
        <p class="flex items-center gap-2 text-sm text-fg-muted"><svg lucideLoaderCircle [size]="16" class="animate-spin"></svg>Verificando o Chiaki-ng…</p>
      }

      <!-- History -->
      <section class="panel p-6" aria-labelledby="sessions-title">
        <h2 id="sessions-title" class="flex items-center gap-2.5 panel-title"><svg lucideHistory [size]="17" class="text-accent"></svg>Histórico de sessões</h2>
        @if (history(); as page) {
          @if (page.items.length === 0) {
            <p class="mt-4 text-sm text-fg-subtle">Nenhuma sessão registrada.</p>
          } @else {
            <ol class="mt-4 divide-y divide-line">
              @for (session of page.items; track session.id) {
                <li class="flex flex-wrap items-center justify-between gap-3 py-3">
                  <div class="min-w-0">
                    <p class="text-sm text-fg">{{ session.consoleName }} · {{ formatDateTime(session.startedAt) }}</p>
                    <p class="text-xs text-fg-subtle">
                      {{ session.durationSeconds !== null ? duration(session.durationSeconds) : 'em andamento' }} · {{ session.client }}
                      @if (session.stoppedByUser) { · encerrada pelo hub }
                      @if (session.error) { · {{ session.error }} }
                    </p>
                  </div>
                  <hub-status-pill [label]="present(session.state).label" [tone]="present(session.state).tone" [dot]="false" />
                </li>
              }
            </ol>
            @if (page.total > page.pageSize) {
              <div class="mt-4 flex items-center justify-end gap-2">
                <button type="button" class="btn-ghost" aria-label="Página anterior" [disabled]="page.page <= 1" (click)="loadHistory(page.page - 1)"><svg lucideChevronLeft [size]="16"></svg></button>
                <button type="button" class="btn-ghost" aria-label="Próxima página" [disabled]="page.page * page.pageSize >= page.total" (click)="loadHistory(page.page + 1)"><svg lucideChevronRight [size]="16"></svg></button>
              </div>
            }
          }
        }
      </section>
    </div>
  `,
})
export class RemotePlayPage {
  private readonly api = inject(HubApi);

  protected readonly status = signal<RemotePlayStatus | null>(null);
  protected readonly history = signal<RemotePlaySessionPage | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly starting = signal<string | null>(null);
  protected readonly stopping = signal(false);
  protected readonly startError = signal<{ consoleId: string; message: string } | null>(null);
  /** The most recent session that ended while this page was open, to explain failures. */
  protected readonly lastEnded = signal<RemotePlaySession | null>(null);
  protected readonly now = consoleClock(1_000);

  protected readonly anyReady = computed(() => this.status()?.consoles.some((c) => c.ready) ?? false);
  protected readonly kindLabel = kindLabel;
  protected readonly formatDateTime = formatDateTime;

  constructor() {
    const realtime = inject(RealtimeService);
    realtime.remotePlaySessionChanged.pipe(takeUntilDestroyed()).subscribe((session) => this.onSession(session));
    realtime.remotePlaySettingsChanged.pipe(takeUntilDestroyed()).subscribe(() => void this.refresh());
    realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.refresh());
    void this.refresh();
  }

  protected present(state: RemotePlaySessionState) {
    return statePresentation[state];
  }

  protected elapsed(session: RemotePlaySession): string {
    return formatDuration(this.now() - new Date(session.startedAt).getTime());
  }

  protected duration(seconds: number): string {
    return seconds < 60 ? `${Math.round(seconds)} s` : formatDuration(seconds * 1_000);
  }

  async refresh(): Promise<void> {
    try {
      this.status.set(await firstValueFrom(this.api.getRemotePlayStatus()));
      this.loadError.set(null);
    } catch (error) {
      this.loadError.set(describeError(error, 'Não foi possível verificar o Remote Play.'));
    }
    await this.loadHistory(this.history()?.page ?? 1);
  }

  protected async loadHistory(page: number): Promise<void> {
    try {
      this.history.set(await firstValueFrom(this.api.listRemotePlaySessions(page, historyPageSize)));
    } catch {
      // The status section already reports connectivity problems.
    }
  }

  protected async start(consoleId: string): Promise<void> {
    this.starting.set(consoleId);
    this.startError.set(null);
    this.lastEnded.set(null);
    try {
      this.onSession(await firstValueFrom(this.api.startRemotePlay(consoleId)));
      void this.loadHistory(1);
    } catch (error) {
      this.startError.set({ consoleId, message: describeError(error, 'Não foi possível iniciar a sessão.') });
    } finally {
      this.starting.set(null);
    }
  }

  protected async stop(session: RemotePlaySession): Promise<void> {
    this.stopping.set(true);
    try {
      await firstValueFrom(this.api.stopRemotePlay(session.id));
    } catch (error) {
      this.loadError.set(describeError(error, 'Não foi possível encerrar a sessão.'));
    } finally {
      this.stopping.set(false);
    }
  }

  private onSession(session: RemotePlaySession): void {
    const open = session.state === 'starting' || session.state === 'active';
    this.status.update((status) => (status ? { ...status, currentSession: open ? session : null } : status));
    if (!open) {
      this.lastEnded.set(session);
      void this.loadHistory(1);
    }
  }
}
