import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subject, debounceTime, firstValueFrom } from 'rxjs';
import {
  LucideChevronLeft,
  LucideChevronRight,
  LucideClock,
  LucideGamepad2,
  LucideLoaderCircle,
  LucidePencil,
  LucidePlus,
  LucideRefreshCw,
  LucideSearch,
  LucideTrash2,
} from '@lucide/angular';
import { Game, GamePage, GamePlatform, GameSort } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError } from '../../core/api/problem';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { PageHeader } from '../../shared/ui/page-header';
import { StatusPill } from '../../shared/ui/status-pill';
import { PsnStore } from '../../core/psn/psn.store';
import { PsnSyncStore, describeSync } from '../../core/psn/psn-sync.store';
import { formatPlayTime } from '../../shared/format-duration';
import { formatRelative } from '../../shared/time';
import { GameForm } from './game-form';
import { GameHistory } from './game-history';
import { platformLabel, platformOptions } from './platforms';

const pageSize = 48;

@Component({
  selector: 'hub-games-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    PageHeader,
    StatusPill,
    GameForm,
    GameHistory,
    LucideClock,
    LucideRefreshCw,
    LucideGamepad2,
    LucidePlus,
    LucideSearch,
    LucidePencil,
    LucideTrash2,
    LucideLoaderCircle,
    LucideChevronLeft,
    LucideChevronRight,
  ],
  template: `
    <div class="space-y-6 fade-up">
      <hub-page-header title="Games" description="Sua biblioteca de jogos. Funciona com ou sem a PlayStation Network.">
        @if (psn.account()?.status === 'connected') {
          <button type="button" class="btn-secondary" [disabled]="sync.running()" (click)="startSync()">
            <svg lucideRefreshCw [size]="16" [class.animate-spin]="sync.running()"></svg>Sincronizar com a PSN
          </button>
        }
        @if (editing() !== 'new') {
          <button type="button" class="btn-primary" (click)="editing.set('new')"><svg lucidePlus [size]="16"></svg>Adicionar jogo</button>
        }
      </hub-page-header>

      @if (syncText(); as text) {
        <p class="text-sm" [class]="sync.sync()?.status === 'failed' ? 'text-danger' : 'text-fg-muted'" role="status">{{ text }}</p>
      }

      @if (selectedGame(); as game) {
        <hub-game-history [game]="game" (closed)="selected.set(null)" />
      }

      @if (editing() === 'new') {
        <section class="panel p-6" aria-labelledby="new-game-title">
          <h2 id="new-game-title" class="mb-6 panel-title">Adicionar jogo</h2>
          <hub-game-form [categories]="page()?.categories ?? []" (saved)="editing.set(null)" (cancelled)="editing.set(null)" />
        </section>
      } @else if (editingGame(); as game) {
        <section class="panel p-6" aria-labelledby="edit-game-title">
          <h2 id="edit-game-title" class="mb-6 panel-title">Editar {{ game.title }}</h2>
          <hub-game-form [game]="game" [categories]="page()?.categories ?? []" (saved)="editing.set(null)" (cancelled)="editing.set(null)" />
        </section>
      }

      <section class="panel flex flex-wrap items-end gap-4 p-4" aria-label="Filtros">
        <div class="min-w-56 flex-1">
          <label for="games-search" class="field-label">Buscar</label>
          <div class="relative">
            <svg lucideSearch [size]="16" class="pointer-events-none absolute top-1/2 left-3 -translate-y-1/2 text-fg-subtle"></svg>
            <input id="games-search" class="input pl-9" [ngModel]="search()" (ngModelChange)="onSearch($event)" placeholder="Nome do jogo" autocomplete="off" />
          </div>
        </div>
        <div>
          <label for="games-platform" class="field-label">Plataforma</label>
          <select id="games-platform" class="input w-36" [ngModel]="platform()" (ngModelChange)="platform.set($event); reload(1)">
            <option [ngValue]="null">Todas</option>
            @for (option of platforms; track option.value) { <option [ngValue]="option.value">{{ option.label }}</option> }
          </select>
        </div>
        <div>
          <label for="games-category" class="field-label">Categoria</label>
          <select id="games-category" class="input w-44" [ngModel]="category()" (ngModelChange)="category.set($event); reload(1)">
            <option [ngValue]="null">Todas</option>
            @for (item of page()?.categories ?? []; track item) { <option [ngValue]="item">{{ item }}</option> }
          </select>
        </div>
        <div>
          <label for="games-sort" class="field-label">Ordenar por</label>
          <select id="games-sort" class="input w-44" [ngModel]="sort()" (ngModelChange)="sort.set($event); reload(1)">
            <option value="title">Nome</option>
            <option value="recentlyAdded">Adicionados recentemente</option>
            <option value="recentlyPlayed">Jogados recentemente</option>
          </select>
        </div>
      </section>

      @if (error(); as message) {
        <div class="alert alert-danger" role="alert"><span class="flex-1">{{ message }}</span><button type="button" class="btn-ghost -my-1" (click)="reload(currentPage())">Tentar novamente</button></div>
      }

      @if (page(); as current) {
        @if (current.items.length === 0) {
          <section class="panel flex flex-col items-center px-6 py-14 text-center">
            <div class="grid size-16 place-items-center rounded-2xl bg-accent/10 ring-1 ring-accent/25"><svg lucideGamepad2 [size]="28" class="text-accent"></svg></div>
            @if (filtered()) {
              <h2 class="mt-5 text-lg font-semibold text-fg">Nenhum jogo encontrado</h2>
              <p class="mt-2 text-sm text-fg-muted">Ajuste a busca ou os filtros.</p>
            } @else {
              <h2 class="mt-5 text-lg font-semibold text-fg">Biblioteca vazia</h2>
              <p class="mt-2 max-w-md text-sm text-fg-muted">Adicione jogos manualmente. Com a conta da PSN conectada, a sincronização poderá importá-los.</p>
            }
          </section>
        } @else {
          <p class="text-sm text-fg-muted">{{ current.total === 1 ? '1 jogo' : current.total + ' jogos' }}</p>
          <ul class="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-4 2xl:grid-cols-6">
            @for (game of current.items; track game.id) {
              <li class="panel group flex flex-col overflow-hidden">
                <div class="relative aspect-square bg-white/[0.03]">
                  @if (game.coverImageId) {
                    <img [src]="'/api/images/' + game.coverImageId" [alt]="'Capa de ' + game.title" class="size-full object-cover" loading="lazy" />
                  } @else {
                    <div class="grid size-full place-items-center"><svg lucideGamepad2 [size]="36" class="text-fg-subtle"></svg></div>
                  }
                  <span class="absolute top-2 left-2 rounded-full bg-canvas/75 backdrop-blur-sm"><hub-status-pill [label]="platformLabel(game.platform)" [dot]="false" /></span>
                </div>
                <div class="flex flex-1 flex-col gap-1 p-3">
                  <button type="button" class="line-clamp-2 text-left text-sm font-medium text-fg hover:text-accent" [title]="'Ver histórico de ' + game.title" (click)="selected.set(game.id)">{{ game.title }}</button>
                  <p class="text-xs text-fg-subtle">
                    {{ game.category ?? 'Sem categoria' }}
                    @if (game.titleId) { · <span class="font-mono">{{ game.titleId }}</span> }
                  </p>
                  @if (game.psnPlayTimeSeconds !== null || game.lastPlayedAt) {
                    <p class="flex items-center gap-1.5 text-xs text-fg-muted">
                      <svg lucideClock [size]="12"></svg>
                      @if (game.psnPlayTimeSeconds !== null) { {{ playTime(game.psnPlayTimeSeconds) }} }
                      @if (game.lastPlayedAt) { · {{ relative(game.lastPlayedAt) }} }
                    </p>
                  }
                  <div class="mt-auto flex items-center gap-1 pt-2">
                    @if (confirming() === game.id) {
                      <button type="button" class="btn-ghost text-danger" [disabled]="removing()" (click)="remove(game)">Remover?</button>
                      <button type="button" class="btn-ghost" (click)="confirming.set(null)">Não</button>
                    } @else {
                      <button type="button" class="btn-ghost" [attr.aria-label]="'Editar ' + game.title" (click)="editing.set(game.id)"><svg lucidePencil [size]="15"></svg></button>
                      <button type="button" class="btn-ghost" [attr.aria-label]="'Remover ' + game.title" (click)="confirming.set(game.id)"><svg lucideTrash2 [size]="15"></svg></button>
                    }
                  </div>
                </div>
              </li>
            }
          </ul>
          @if (current.total > current.pageSize) {
            <div class="flex items-center justify-end gap-2">
              <button type="button" class="btn-ghost" aria-label="Página anterior" [disabled]="current.page <= 1" (click)="reload(current.page - 1)"><svg lucideChevronLeft [size]="16"></svg></button>
              <span class="text-sm text-fg-muted">Página {{ current.page }} de {{ pages() }}</span>
              <button type="button" class="btn-ghost" aria-label="Próxima página" [disabled]="current.page >= pages()" (click)="reload(current.page + 1)"><svg lucideChevronRight [size]="16"></svg></button>
            </div>
          }
        }
      } @else if (!error()) {
        <p class="flex items-center gap-2 text-sm text-fg-muted"><svg lucideLoaderCircle [size]="16" class="animate-spin"></svg>Carregando biblioteca…</p>
      }
    </div>
  `,
})
export class GamesPage {
  private readonly api = inject(HubApi);
  private readonly searches = new Subject<void>();
  protected readonly psn = inject(PsnStore);
  protected readonly sync = inject(PsnSyncStore);
  protected readonly syncText = computed(() => describeSync(this.sync.sync()));
  protected readonly selected = signal<string | null>(null);
  protected readonly selectedGame = computed(() => this.page()?.items.find((game) => game.id === this.selected()) ?? null);
  protected readonly playTime = formatPlayTime;

  protected readonly platforms = platformOptions;
  protected readonly platformLabel = platformLabel;
  protected readonly search = signal('');
  protected readonly platform = signal<GamePlatform | null>(null);
  protected readonly category = signal<string | null>(null);
  protected readonly sort = signal<GameSort>('title');
  protected readonly page = signal<GamePage | null>(null);
  protected readonly error = signal<string | null>(null);
  /** `'new'` while adding, a game id while editing. */
  protected readonly editing = signal<'new' | string | null>(null);
  protected readonly confirming = signal<string | null>(null);
  protected readonly removing = signal(false);

  protected readonly currentPage = computed(() => this.page()?.page ?? 1);
  protected readonly pages = computed(() => {
    const page = this.page();
    return page ? Math.max(1, Math.ceil(page.total / page.pageSize)) : 1;
  });
  protected readonly filtered = computed(() => !!this.search().trim() || this.platform() !== null || this.category() !== null);
  protected readonly editingGame = computed(() => {
    const id = this.editing();
    return id && id !== 'new' ? (this.page()?.items.find((game) => game.id === id) ?? null) : null;
  });

  constructor() {
    this.searches.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => void this.reload(1));
    const realtime = inject(RealtimeService);
    realtime.gamesChanged.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => void this.reload(this.currentPage()));
    realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.reload(this.currentPage()));
    void this.psn.load().catch(() => undefined);
    void this.sync.load().catch(() => undefined);
    void this.reload(1);
  }

  protected relative(iso: string): string {
    return formatRelative(iso, Date.now());
  }

  protected async startSync(): Promise<void> {
    try {
      await this.sync.start();
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível iniciar a sincronização.'));
    }
  }

  protected onSearch(value: string): void {
    this.search.set(value);
    this.searches.next();
  }

  async reload(page: number): Promise<void> {
    try {
      this.page.set(
        await firstValueFrom(
          this.api.listGames({ search: this.search().trim(), platform: this.platform(), category: this.category(), sort: this.sort(), page, pageSize }),
        ),
      );
      this.error.set(null);
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível carregar a biblioteca.'));
    }
  }

  protected async remove(game: Game): Promise<void> {
    this.removing.set(true);
    try {
      await firstValueFrom(this.api.deleteGame(game.id));
      this.confirming.set(null);
      await this.reload(this.currentPage());
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível remover o jogo.'));
    } finally {
      this.removing.set(false);
    }
  }
}
