import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import { LucideChevronLeft, LucideChevronRight, LucideEyeOff, LucideLoaderCircle, LucideRefreshCw, LucideSearch, LucideTrophy, LucideX } from '@lucide/angular';
import { EarnedTrophy, Paged, Trophy, TrophySummary, TrophyTitle, TrophyType } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError } from '../../core/api/problem';
import { PsnStore } from '../../core/psn/psn.store';
import { PsnSyncStore, describeSync } from '../../core/psn/psn-sync.store';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { formatDateTime, formatRelative } from '../../shared/time';
import { TrophyBadge, trophyTypeLabel } from '../../shared/trophies/trophy-badge';
import { PageHeader } from '../../shared/ui/page-header';

const types: TrophyType[] = ['platinum', 'gold', 'silver', 'bronze'];

@Component({
  selector: 'hub-achievements-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    DecimalPipe,
    FormsModule,
    RouterLink,
    PageHeader,
    TrophyBadge,
    LucideTrophy,
    LucideSearch,
    LucideRefreshCw,
    LucideLoaderCircle,
    LucideChevronLeft,
    LucideChevronRight,
    LucideX,
    LucideEyeOff,
  ],
  template: `
    <div class="space-y-6 fade-up">
      <hub-page-header title="Achievements" description="Troféus sincronizados da PlayStation Network, guardados no hub.">
        @if (summary()?.lastSyncAt; as last) {
          <span class="text-xs text-fg-subtle">Sincronizado {{ relative(last) }}</span>
        }
        @if (psn.account()?.status === 'connected') {
          <button type="button" class="btn-secondary" [disabled]="sync.running()" (click)="startSync()">
            <svg lucideRefreshCw [size]="16" [class.animate-spin]="sync.running()"></svg>Sincronizar
          </button>
        }
      </hub-page-header>

      @if (syncText(); as text) {
        <p class="text-sm text-fg-muted" role="status">{{ text }}</p>
      }
      @if (error(); as message) {
        <p class="alert alert-danger" role="alert">{{ message }}</p>
      }

      @if (summary(); as s) {
        @if (s.titles === 0) {
          <section class="panel flex flex-col items-center px-6 py-14 text-center">
            <div class="grid size-16 place-items-center rounded-2xl bg-accent/10 ring-1 ring-accent/25"><svg lucideTrophy [size]="28" class="text-accent"></svg></div>
            <h2 class="mt-5 text-lg font-semibold text-fg">Nenhum troféu sincronizado</h2>
            <p class="mt-2 max-w-md text-sm text-fg-muted">
              @if (psn.account()) {
                Use “Sincronizar” para trazer seus troféus da PSN. A primeira sincronização de uma biblioteca grande acontece em etapas.
              } @else {
                <a routerLink="/settings" class="text-accent hover:underline">Conecte sua conta da PSN</a> para sincronizar seus troféus.
              }
            </p>
          </section>
        } @else {
          <!-- Statistics -->
          <section class="panel grid gap-6 p-6 md:grid-cols-[auto_1fr]" aria-label="Estatísticas">
            <div class="flex items-center gap-4">
              <div class="grid size-16 place-items-center rounded-2xl bg-accent/10 ring-1 ring-accent/25">
                <span class="text-xl font-semibold tabular-nums text-accent">{{ s.level ?? '—' }}</span>
              </div>
              <div>
                <p class="text-sm font-medium text-fg">Nível de troféus</p>
                @if (s.levelProgress !== null) {
                  <div class="mt-1.5 h-1.5 w-40 overflow-hidden rounded-full bg-white/[0.06]"><div class="h-full rounded-full bg-accent" [style.width.%]="s.levelProgress"></div></div>
                  <p class="mt-1 text-xs text-fg-subtle">{{ s.levelProgress }}% para o próximo nível</p>
                }
              </div>
            </div>
            <dl class="grid grid-cols-2 gap-px overflow-hidden rounded-xl bg-line sm:grid-cols-4 lg:grid-cols-7">
              @for (type of types; track type) {
                <div class="bg-surface px-4 py-3">
                  <dt class="flex items-center gap-1.5 text-xs text-fg-subtle"><hub-trophy-badge [type]="type" [size]="13" />{{ typeLabel[type] }}</dt>
                  <dd class="mt-1 text-lg font-semibold tabular-nums text-fg">{{ s.earned[type] }}</dd>
                </div>
              }
              <div class="bg-surface px-4 py-3"><dt class="text-xs text-fg-subtle">Jogos</dt><dd class="mt-1 text-lg font-semibold tabular-nums text-fg">{{ s.titles }}</dd></div>
              <div class="bg-surface px-4 py-3"><dt class="text-xs text-fg-subtle">Concluídos</dt><dd class="mt-1 text-lg font-semibold tabular-nums text-fg">{{ s.completedTitles }}</dd></div>
              <div class="bg-surface px-4 py-3"><dt class="text-xs text-fg-subtle">Conclusão média</dt><dd class="mt-1 text-lg font-semibold tabular-nums text-fg">{{ s.averageProgress | number: '1.0-0' }}%</dd></div>
            </dl>
          </section>

          @if (selected(); as detail) {
            <section class="panel p-6" aria-labelledby="title-detail">
              <div class="flex items-start justify-between gap-4">
                <div class="flex items-center gap-4">
                  @if (detail.title.iconImageId) { <img [src]="'/api/images/' + detail.title.iconImageId" alt="" class="size-14 rounded-xl object-cover ring-1 ring-line" /> }
                  <div>
                    <h2 id="title-detail" class="panel-title">{{ detail.title.name }}</h2>
                    <p class="text-sm text-fg-muted">{{ detail.title.platform }} · {{ detail.title.progress }}% · {{ earnedCount(detail.trophies) }} de {{ detail.trophies.length }} troféus</p>
                  </div>
                </div>
                <button type="button" class="btn-ghost -my-1" aria-label="Fechar" (click)="selected.set(null)"><svg lucideX [size]="16"></svg></button>
              </div>
              @if (detail.trophies.length === 0) {
                <p class="mt-5 text-sm text-fg-subtle">Os troféus deste jogo ainda não foram sincronizados.</p>
              }
              <ul class="mt-5 divide-y divide-line">
                @for (trophy of detail.trophies; track trophy.id) {
                  <li class="flex items-center gap-4 py-3" [class.opacity-60]="!trophy.earned">
                    <div class="grid size-11 shrink-0 place-items-center overflow-hidden rounded-lg bg-white/[0.04] ring-1 ring-line">
                      @if (trophy.hasIcon) {
                        <img [src]="'/api/trophies/' + trophy.id + '/icon'" alt="" class="size-full object-cover" loading="lazy" />
                      } @else if (trophy.name === null) {
                        <svg lucideEyeOff [size]="18" class="text-fg-subtle"></svg>
                      } @else {
                        <hub-trophy-badge [type]="trophy.type" [size]="20" />
                      }
                    </div>
                    <div class="min-w-0 flex-1">
                      <p class="flex items-center gap-2 text-sm text-fg"><hub-trophy-badge [type]="trophy.type" [size]="13" />{{ trophy.name ?? 'Troféu oculto' }}</p>
                      <p class="text-xs text-fg-subtle">{{ trophy.detail ?? (trophy.name === null ? 'A descrição aparece quando o troféu for obtido.' : '') }}</p>
                    </div>
                    <div class="shrink-0 text-right text-xs">
                      <p [class]="trophy.earned ? 'text-success' : 'text-fg-subtle'">{{ trophy.earned ? (trophy.earnedAt ? formatDateTime(trophy.earnedAt) : 'Obtido') : 'Não obtido' }}</p>
                      @if (trophy.earnedRate !== null) { <p class="text-fg-subtle">{{ trophy.earnedRate }}% dos jogadores</p> }
                    </div>
                  </li>
                }
              </ul>
            </section>
          }

          <div class="grid gap-6 xl:grid-cols-3">
            <!-- Titles -->
            <section class="panel p-6 xl:col-span-2" aria-labelledby="titles-title">
              <div class="flex flex-wrap items-center justify-between gap-3">
                <h2 id="titles-title" class="panel-title">Jogos</h2>
                <div class="relative w-64">
                  <svg lucideSearch [size]="15" class="pointer-events-none absolute top-1/2 left-3 -translate-y-1/2 text-fg-subtle"></svg>
                  <input class="input pl-9" placeholder="Buscar jogo" aria-label="Buscar jogo" [ngModel]="search()" (ngModelChange)="onSearch($event)" />
                </div>
              </div>
              @if (titles(); as page) {
                <ul class="mt-4 space-y-2">
                  @for (title of page.items; track title.id) {
                    <li>
                      <button type="button" class="flex w-full items-center gap-4 rounded-xl bg-white/[0.02] p-3 text-left ring-1 ring-line transition hover:ring-line-strong" (click)="open(title)">
                        <div class="size-12 shrink-0 overflow-hidden rounded-lg bg-white/[0.04]">
                          @if (title.iconImageId) { <img [src]="'/api/images/' + title.iconImageId" alt="" class="size-full object-cover" loading="lazy" /> }
                        </div>
                        <div class="min-w-0 flex-1">
                          <p class="truncate text-sm font-medium text-fg">{{ title.name }}</p>
                          <div class="mt-1.5 flex items-center gap-3">
                            <div class="h-1.5 flex-1 overflow-hidden rounded-full bg-white/[0.06]"><div class="h-full rounded-full" [class]="title.progress === 100 ? 'bg-success' : 'bg-accent'" [style.width.%]="title.progress"></div></div>
                            <span class="w-10 text-right text-xs tabular-nums text-fg-muted">{{ title.progress }}%</span>
                          </div>
                        </div>
                        <div class="hidden shrink-0 items-center gap-2 text-xs tabular-nums text-fg-muted sm:flex">
                          @for (type of types; track type) {
                            <span class="flex items-center gap-1"><hub-trophy-badge [type]="type" [size]="12" />{{ title.earned[type] }}/{{ title.defined[type] }}</span>
                          }
                        </div>
                      </button>
                    </li>
                  } @empty {
                    <li class="text-sm text-fg-subtle">Nenhum jogo encontrado.</li>
                  }
                </ul>
                @if (page.total > page.pageSize) {
                  <div class="mt-4 flex items-center justify-end gap-2">
                    <button type="button" class="btn-ghost" aria-label="Página anterior" [disabled]="page.pageNumber <= 1" (click)="loadTitles(page.pageNumber - 1)"><svg lucideChevronLeft [size]="16"></svg></button>
                    <span class="text-sm text-fg-muted">{{ page.pageNumber }} / {{ pages(page) }}</span>
                    <button type="button" class="btn-ghost" aria-label="Próxima página" [disabled]="page.pageNumber >= pages(page)" (click)="loadTitles(page.pageNumber + 1)"><svg lucideChevronRight [size]="16"></svg></button>
                  </div>
                }
              }
            </section>

            <!-- Recent and history -->
            <section class="panel p-6" aria-labelledby="recent-title">
              <h2 id="recent-title" class="panel-title">{{ history() ? 'Histórico de conquistas' : 'Conquistas recentes' }}</h2>
              <ul class="mt-4 space-y-3">
                @for (item of history()?.items ?? s.recent; track item.trophy.id) {
                  <li class="flex items-start gap-3">
                    <hub-trophy-badge [type]="item.trophy.type" [size]="18" />
                    <div class="min-w-0">
                      <p class="truncate text-sm text-fg">{{ item.trophy.name }}</p>
                      <p class="truncate text-xs text-fg-subtle">{{ item.titleName }} · {{ item.trophy.earnedAt ? relative(item.trophy.earnedAt) : '' }}</p>
                    </div>
                  </li>
                } @empty {
                  <li class="text-sm text-fg-subtle">Nenhum troféu obtido ainda.</li>
                }
              </ul>
              @if (history(); as page) {
                <div class="mt-4 flex items-center justify-between gap-2">
                  <button type="button" class="btn-ghost" (click)="history.set(null)">Voltar</button>
                  <div class="flex items-center gap-1">
                    <button type="button" class="btn-ghost" aria-label="Página anterior" [disabled]="page.pageNumber <= 1" (click)="loadHistory(page.pageNumber - 1)"><svg lucideChevronLeft [size]="16"></svg></button>
                    <button type="button" class="btn-ghost" aria-label="Próxima página" [disabled]="page.pageNumber * page.pageSize >= page.total" (click)="loadHistory(page.pageNumber + 1)"><svg lucideChevronRight [size]="16"></svg></button>
                  </div>
                </div>
              } @else if (s.recent.length > 0) {
                <button type="button" class="btn-ghost mt-4" (click)="loadHistory(1)">Ver histórico completo</button>
              }
            </section>
          </div>
        }
      } @else if (!error()) {
        <p class="flex items-center gap-2 text-sm text-fg-muted"><svg lucideLoaderCircle [size]="16" class="animate-spin"></svg>Carregando troféus…</p>
      }
    </div>
  `,
})
export class AchievementsPage {
  private readonly api = inject(HubApi);
  private readonly searches = new Subject<void>();
  protected readonly psn = inject(PsnStore);
  protected readonly sync = inject(PsnSyncStore);

  protected readonly types = types;
  protected readonly typeLabel = trophyTypeLabel;
  protected readonly summary = signal<TrophySummary | null>(null);
  protected readonly titles = signal<Paged<TrophyTitle> | null>(null);
  protected readonly history = signal<Paged<EarnedTrophy> | null>(null);
  protected readonly selected = signal<{ title: TrophyTitle; trophies: Trophy[] } | null>(null);
  protected readonly search = signal('');
  protected readonly error = signal<string | null>(null);
  protected readonly syncText = computed(() => describeSync(this.sync.sync()));
  protected readonly formatDateTime = formatDateTime;

  constructor() {
    const realtime = inject(RealtimeService);
    realtime.trophiesChanged.pipe(debounceTime(500), takeUntilDestroyed()).subscribe(() => void this.refresh());
    realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.refresh());
    this.searches.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => void this.loadTitles(1));
    void this.psn.load().catch(() => undefined);
    void this.sync.load().catch(() => undefined);
    void this.refresh();
  }

  protected relative(iso: string): string {
    return formatRelative(iso, Date.now());
  }

  protected pages(page: Paged<unknown>): number {
    return Math.max(1, Math.ceil(page.total / page.pageSize));
  }

  protected earnedCount(trophies: Trophy[]): number {
    return trophies.filter((t) => t.earned).length;
  }

  protected onSearch(value: string): void {
    this.search.set(value);
    this.searches.next();
  }

  protected async startSync(): Promise<void> {
    try {
      await this.sync.start();
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível iniciar a sincronização.'));
    }
  }

  protected async open(title: TrophyTitle): Promise<void> {
    try {
      this.selected.set(await firstValueFrom(this.api.getTrophyTitle(title.id)));
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível carregar os troféus do jogo.'));
    }
  }

  async loadTitles(page: number): Promise<void> {
    this.titles.set(await firstValueFrom(this.api.listTrophyTitles(this.search().trim(), page)));
  }

  async loadHistory(page: number): Promise<void> {
    this.history.set(await firstValueFrom(this.api.listEarnedTrophies(page)));
  }

  private async refresh(): Promise<void> {
    try {
      this.summary.set(await firstValueFrom(this.api.getTrophySummary()));
      await this.loadTitles(this.titles()?.pageNumber ?? 1);
      this.error.set(null);
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível carregar os troféus.'));
    }
  }
}
