import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { LucideLoaderCircle, LucidePencil, LucidePlus, LucideRadar, LucideTrash2, LucideTv } from '@lucide/angular';
import { GameConsole, SaveConsole } from '../../core/api/api.models';
import { describeError } from '../../core/api/problem';
import { ConsoleStore } from '../../core/consoles/console.store';
import { DiscoveryStore } from '../../core/consoles/discovery.store';
import { FreshnessBadge } from '../../shared/ui/freshness-badge';
import { PageHeader } from '../../shared/ui/page-header';
import { StatusPill } from '../../shared/ui/status-pill';
import { ConsoleDiscovery } from './console-discovery';
import { ConsoleForm } from './console-form';

/** `'new'` while registering, a console id while editing it. */
type Editing = 'new' | string | null;

@Component({
  selector: 'hub-console-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PageHeader, StatusPill, FreshnessBadge, ConsoleForm, ConsoleDiscovery, LucideTv, LucidePlus, LucidePencil, LucideTrash2, LucideLoaderCircle, LucideRadar],
  template: `
    <div class="space-y-6 fade-up">
      <hub-page-header title="Console" description="Consoles PlayStation 5 que o hub conhece na rede local.">
        @if (store.loaded()) {
          @if (!discoveryVisible()) {
            <button type="button" class="btn-secondary" (click)="discoveryOpen.set(true)">
              <svg lucideRadar [size]="16"></svg>Procurar na rede
            </button>
          }
          @if (editing() !== 'new') {
            <button type="button" class="btn-primary" (click)="startRegistration(null)">
              <svg lucidePlus [size]="16"></svg>Cadastrar console
            </button>
          }
        }
      </hub-page-header>

      @if (discoveryVisible()) {
        <hub-console-discovery [autoStart]="discoveryOpen()" (register)="startRegistration($event)" (closed)="discoveryOpen.set(false)" />
      }

      @if (loadError(); as message) {
        <div class="alert alert-danger" role="alert">
          <span class="flex-1">{{ message }}</span>
          <button type="button" class="btn-ghost -my-1" (click)="load()">Tentar novamente</button>
        </div>
      }

      @if (editing() === 'new') {
        <section class="panel p-6" aria-labelledby="new-console-title">
          <h2 id="new-console-title" class="mb-6 panel-title">Cadastrar console</h2>
          <hub-console-form [draft]="draft()" (saved)="editing.set(null)" (cancelled)="editing.set(null)" />
        </section>
      }

      @if (store.consoles(); as consoles) {
        @for (console of consoles; track console.id) {
          <section class="panel p-6" [attr.aria-labelledby]="'console-' + console.id">
            @if (editing() === console.id) {
              <h2 [id]="'console-' + console.id" class="mb-6 panel-title">Editar {{ console.name }}</h2>
              <hub-console-form [console]="console" (saved)="editing.set(null)" (cancelled)="editing.set(null)" />
            } @else {
              <div class="flex flex-wrap items-start justify-between gap-4">
                <div class="flex min-w-0 items-center gap-4">
                  <div class="grid size-12 shrink-0 place-items-center rounded-2xl bg-white/[0.04] ring-1 ring-line-strong">
                    <svg lucideTv [size]="22" class="text-fg-muted"></svg>
                  </div>
                  <div class="min-w-0">
                    <h2 [id]="'console-' + console.id" class="truncate text-lg font-semibold text-fg">{{ console.name }}</h2>
                    <p class="font-mono text-sm text-fg-muted">{{ console.ipAddress }}</p>
                  </div>
                </div>
                <div class="flex items-center gap-2">
                  <hub-status-pill label="Não verificado" tone="neutral" />
                  <hub-freshness-badge state="unavailable" />
                </div>
              </div>

              <dl class="mt-6 grid gap-px overflow-hidden rounded-xl bg-line sm:grid-cols-2">
                <div class="bg-surface px-4 py-3">
                  <dt class="text-xs text-fg-subtle">Endereço MAC</dt>
                  <dd class="mt-1 text-sm" [class]="console.macAddress ? 'font-mono text-fg' : 'text-fg-subtle'">{{ console.macAddress ?? 'Não informado' }}</dd>
                </div>
                <div class="bg-surface px-4 py-3">
                  <dt class="text-xs text-fg-subtle">Identificador do console</dt>
                  <dd class="mt-1 text-sm" [class]="console.hostId ? 'font-mono text-fg' : 'text-fg-subtle'">{{ console.hostId ?? 'Não informado' }}</dd>
                </div>
              </dl>

              <div class="mt-5 flex flex-wrap items-center gap-3">
                @if (confirmingRemoval() === console.id) {
                  <span class="text-sm text-fg">Remover {{ console.name }} do hub?</span>
                  <button type="button" class="btn-secondary text-danger" [disabled]="removing()" (click)="remove(console)">
                    @if (removing()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
                    Remover
                  </button>
                  <button type="button" class="btn-ghost" [disabled]="removing()" (click)="confirmingRemoval.set(null)">Cancelar</button>
                } @else {
                  <button type="button" class="btn-secondary" (click)="startEditing(console)"><svg lucidePencil [size]="15"></svg>Editar</button>
                  <button type="button" class="btn-ghost" (click)="confirmingRemoval.set(console.id)"><svg lucideTrash2 [size]="15"></svg>Remover</button>
                }
              </div>
              @if (removeError(); as error) {
                @if (error.id === console.id) {
                  <p class="alert alert-danger mt-4" role="alert">{{ error.message }}</p>
                }
              }
            }
          </section>
        } @empty {
          @if (editing() !== 'new') {
            <section class="panel flex flex-col items-center px-6 py-14 text-center">
              <div class="grid size-16 place-items-center rounded-2xl bg-accent/10 ring-1 ring-accent/25">
                <svg lucideTv [size]="28" class="text-accent"></svg>
              </div>
              <h2 class="mt-5 text-lg font-semibold text-fg">Nenhum console cadastrado</h2>
              <p class="mt-2 max-w-md text-sm text-fg-muted">
                Procure o PS5 na rede local ou cadastre-o informando o endereço IP.
              </p>
              <button type="button" class="btn-primary mt-6" (click)="startRegistration(null)">
                <svg lucidePlus [size]="16"></svg>Cadastrar console
              </button>
            </section>
          }
        }
      } @else if (!loadError()) {
        <p class="flex items-center gap-2 text-sm text-fg-muted"><svg lucideLoaderCircle [size]="16" class="animate-spin"></svg>Carregando consoles…</p>
      }

      @if (store.consoles()?.length) {
        <p class="text-xs text-fg-subtle">
          O hub ainda não verifica o estado dos consoles: a conectividade e o monitoramento chegam nas próximas etapas desta fase.
        </p>
      }
    </div>
  `,
})
export class ConsolePage {
  protected readonly store = inject(ConsoleStore);
  private readonly discovery = inject(DiscoveryStore);

  /** Opened by this user; a scan started on another device also shows the panel while it runs. */
  protected readonly discoveryOpen = signal(false);
  protected readonly discoveryVisible = computed(() => this.discoveryOpen() || this.discovery.running());
  protected readonly draft = signal<SaveConsole | null>(null);

  protected readonly editing = signal<Editing>(null);
  protected readonly confirmingRemoval = signal<string | null>(null);
  protected readonly removing = signal(false);
  protected readonly loadError = signal<string | null>(null);
  protected readonly removeError = signal<{ id: string; message: string } | null>(null);

  constructor() {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loadError.set(null);
    void this.discovery.load().catch(() => undefined);
    try {
      await this.store.load();
    } catch (error) {
      this.loadError.set(describeError(error, 'Não foi possível carregar os consoles.'));
    }
  }

  protected startRegistration(draft: SaveConsole | null): void {
    this.draft.set(draft);
    this.editing.set('new');
  }

  protected startEditing(console: GameConsole): void {
    this.confirmingRemoval.set(null);
    this.removeError.set(null);
    this.editing.set(console.id);
  }

  protected async remove(console: GameConsole): Promise<void> {
    this.removing.set(true);
    this.removeError.set(null);
    try {
      await this.store.remove(console.id);
      this.confirmingRemoval.set(null);
    } catch (error) {
      this.removeError.set({ id: console.id, message: describeError(error, 'Não foi possível remover o console.') });
    } finally {
      this.removing.set(false);
    }
  }
}
