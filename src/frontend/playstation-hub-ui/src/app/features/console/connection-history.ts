import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { debounceTime, firstValueFrom } from 'rxjs';
import { LucideChevronLeft, LucideChevronRight, LucideHistory, LucideLoaderCircle } from '@lucide/angular';
import { ConnectionEvent, ConnectionHistoryPage } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError } from '../../core/api/problem';
import { ConsoleStore } from '../../core/consoles/console.store';
import { presentState } from '../../core/consoles/console-status';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { formatDateTime } from '../../shared/time';
import { StatusPill } from '../../shared/ui/status-pill';
import { ToggleSwitch } from '../../shared/ui/toggle-switch';

type Period = '24h' | '7d' | '30d' | 'custom';

const periodHours: Record<Exclude<Period, 'custom'>, number> = { '24h': 24, '7d': 24 * 7, '30d': 24 * 30 };
const pageSize = 20;

const reachabilityText = { reachable: 'rede acessível', unreachable: 'sem resposta na rede', unknown: 'rede não determinada' } as const;

@Component({
  selector: 'hub-connection-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, StatusPill, ToggleSwitch, LucideHistory, LucideLoaderCircle, LucideChevronLeft, LucideChevronRight],
  template: `
    <section class="panel p-6" aria-labelledby="history-title">
      <h2 id="history-title" class="flex items-center gap-2.5 panel-title"><svg lucideHistory [size]="17" class="text-accent"></svg>Histórico de conexões</h2>

      <div class="mt-5 flex flex-wrap items-end gap-4">
        <div>
          <label for="history-period" class="field-label">Período</label>
          <select id="history-period" class="input w-44" [ngModel]="period()" (ngModelChange)="setPeriod($event)">
            <option value="24h">Últimas 24 horas</option>
            <option value="7d">Últimos 7 dias</option>
            <option value="30d">Últimos 30 dias</option>
            <option value="custom">Personalizado</option>
          </select>
        </div>
        @if (period() === 'custom') {
          <div>
            <label for="history-from" class="field-label">De</label>
            <input id="history-from" type="datetime-local" class="input" [ngModel]="customFrom()" (ngModelChange)="customFrom.set($event); reload(1)" />
          </div>
          <div>
            <label for="history-to" class="field-label">Até</label>
            <input id="history-to" type="datetime-local" class="input" [ngModel]="customTo()" (ngModelChange)="customTo.set($event); reload(1)" />
          </div>
        }
        @if ((consoles.consoles()?.length ?? 0) > 1) {
          <div>
            <label for="history-console" class="field-label">Console</label>
            <select id="history-console" class="input w-48" [ngModel]="consoleId()" (ngModelChange)="consoleId.set($event); reload(1)">
              <option [ngValue]="null">Todos</option>
              @for (console of consoles.consoles(); track console.id) {
                <option [ngValue]="console.id">{{ console.name }}</option>
              }
            </select>
          </div>
        }
        <label class="flex items-center gap-3 pb-2 text-sm text-fg-muted">
          <hub-toggle-switch [ngModel]="includeChecks()" (ngModelChange)="includeChecks.set($event); reload(1)" label="Incluir verificações" />
          Incluir verificações
        </label>
      </div>

      @if (error(); as message) {
        <p class="alert alert-danger mt-5" role="alert">{{ message }}</p>
      }

      @if (page(); as current) {
        @if (current.items.length > 0) {
          <ol class="mt-5 divide-y divide-line">
            @for (entry of current.items; track entry.id) {
              <li class="flex flex-wrap items-center justify-between gap-3 py-3">
                <div class="min-w-0">
                  <p class="text-sm text-fg">{{ describe(entry) }}</p>
                  <p class="text-xs text-fg-subtle">
                    {{ formatDateTime(entry.occurredAt) }} · {{ entry.consoleName }} · {{ reachability(entry) }}
                    @if (entry.detail) { · {{ entry.detail }} }
                  </p>
                </div>
                <hub-status-pill [label]="presentState(entry.state).label" [tone]="presentState(entry.state).tone" [dot]="entry.kind !== 'check'" />
              </li>
            }
          </ol>

          <div class="mt-4 flex items-center justify-between gap-3 text-sm text-fg-muted">
            <span>{{ rangeLabel() }}</span>
            <div class="flex gap-2">
              <button type="button" class="btn-ghost" aria-label="Página anterior" [disabled]="loading() || current.page <= 1" (click)="reload(current.page - 1)">
                <svg lucideChevronLeft [size]="16"></svg>
              </button>
              <button type="button" class="btn-ghost" aria-label="Próxima página" [disabled]="loading() || current.page >= pages()" (click)="reload(current.page + 1)">
                <svg lucideChevronRight [size]="16"></svg>
              </button>
            </div>
          </div>
        } @else {
          <p class="mt-5 text-sm text-fg-subtle">Nenhum evento no período selecionado.</p>
        }
      } @else if (loading()) {
        <p class="mt-5 flex items-center gap-2 text-sm text-fg-muted"><svg lucideLoaderCircle [size]="16" class="animate-spin"></svg>Carregando histórico…</p>
      }
    </section>
  `,
})
export class ConnectionHistory {
  private readonly api = inject(HubApi);
  protected readonly consoles = inject(ConsoleStore);

  protected readonly period = signal<Period>('24h');
  protected readonly customFrom = signal('');
  protected readonly customTo = signal('');
  protected readonly consoleId = signal<string | null>(null);
  protected readonly includeChecks = signal(false);
  protected readonly page = signal<ConnectionHistoryPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly pages = computed(() => {
    const page = this.page();
    return page ? Math.max(1, Math.ceil(page.total / page.pageSize)) : 1;
  });

  protected readonly rangeLabel = computed(() => {
    const page = this.page();
    if (!page) {
      return '';
    }
    const first = (page.page - 1) * page.pageSize + 1;
    return `${first}–${first + page.items.length - 1} de ${page.total}`;
  });

  protected readonly presentState = presentState;
  protected readonly formatDateTime = formatDateTime;

  constructor() {
    // New checks arrive as status pushes; only the first page shows them, so only it refreshes.
    inject(RealtimeService)
      .consoleSaved.pipe(debounceTime(1_000), takeUntilDestroyed())
      .subscribe(() => {
        if ((this.page()?.page ?? 1) === 1) {
          void this.reload(1);
        }
      });
    void this.reload(1);
  }

  protected setPeriod(period: Period): void {
    this.period.set(period);
    void this.reload(1);
  }

  protected describe(entry: ConnectionEvent): string {
    switch (entry.kind) {
      case 'check':
        return 'Verificação';
      case 'wakeRequested':
        return 'Pedido para despertar';
      case 'wakeSucceeded':
        return 'Console despertado';
      case 'wakeFailed':
        return 'Falha ao despertar';
    }
    const from = entry.previousState ? presentState(entry.previousState).label : 'Desconhecido';
    return `${from} → ${presentState(entry.state).label}`;
  }

  protected reachability(entry: ConnectionEvent): string {
    return reachabilityText[entry.reachability];
  }

  async reload(pageNumber: number): Promise<void> {
    const range = this.range();
    if (!range) {
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    try {
      this.page.set(
        await firstValueFrom(
          this.api.getConnectionHistory({
            ...range,
            consoleId: this.consoleId(),
            includeChecks: this.includeChecks(),
            page: pageNumber,
            pageSize,
          }),
        ),
      );
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível carregar o histórico.'));
    } finally {
      this.loading.set(false);
    }
  }

  /** Null while a custom range is still incomplete. */
  private range(): { from: string | null; to: string | null } | null {
    const period = this.period();
    if (period !== 'custom') {
      return { from: new Date(Date.now() - periodHours[period] * 3_600_000).toISOString(), to: null };
    }
    const from = this.customFrom();
    const to = this.customTo();
    if (!from && !to) {
      return null;
    }
    return { from: from ? new Date(from).toISOString() : null, to: to ? new Date(to).toISOString() : null };
  }
}
