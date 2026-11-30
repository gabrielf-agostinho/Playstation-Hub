import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { LucideLink, LucideLoaderCircle, LucidePower, LucidePencil, LucidePlus, LucideRadar, LucideRefreshCw, LucideTrash2, LucideTriangleAlert, LucideTv } from '@lucide/angular';
import { GameConsole, SaveConsole } from '../../core/api/api.models';
import { describeError } from '../../core/api/problem';
import { ConsoleStore } from '../../core/consoles/console.store';
import { DiscoveryStore } from '../../core/consoles/discovery.store';
import { PageHeader } from '../../shared/ui/page-header';
import { consoleClock } from '../../shared/console/console-clock';
import { ConsoleStateBadges } from '../../shared/console/console-state-badges';
import { effectiveState, presentReachability } from '../../core/consoles/console-status';
import { formatDateTime, formatRelative } from '../../shared/time';
import { ConnectionHistory } from './connection-history';
import { ConsolePairing } from './console-pairing';
import { ConsoleDiscovery } from './console-discovery';
import { ConsoleForm } from './console-form';

/** `'new'` while registering, a console id while editing it. */
type Editing = 'new' | string | null;

@Component({
  selector: 'hub-console-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    PageHeader,
    ConsoleStateBadges,
    ConsoleForm,
    ConsoleDiscovery,
    ConnectionHistory,
    ConsolePairing,
    LucideLink,
    LucidePower,
    LucideTv,
    LucidePlus,
    LucidePencil,
    LucideTrash2,
    LucideLoaderCircle,
    LucideRadar,
    LucideRefreshCw,
    LucideTriangleAlert,
  ],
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
                <hub-console-state-badges [status]="console.status" [now]="now()" />
              </div>

              @if (console.status.identityMismatch) {
                <div class="alert alert-warning mt-5" role="status">
                  <svg lucideTriangleAlert [size]="18" class="mt-0.5 shrink-0 text-warning"></svg>
                  <p>Outro console responde em {{ console.ipAddress }}. O endereço provavelmente mudou; procure o console na rede e atualize o cadastro.</p>
                </div>
              }

              <dl class="mt-6 grid gap-px overflow-hidden rounded-xl bg-line sm:grid-cols-2 lg:grid-cols-4">
                <div class="bg-surface px-4 py-3">
                  <dt class="text-xs text-fg-subtle">Rede</dt>
                  <dd class="mt-1 text-sm text-fg">{{ reachability(console) }}</dd>
                </div>
                <div class="bg-surface px-4 py-3">
                  <dt class="text-xs text-fg-subtle">Última resposta do console</dt>
                  <dd class="mt-1 text-sm" [class]="console.status.lastSeenAt ? 'text-fg' : 'text-fg-subtle'">
                    {{ console.status.lastSeenAt ? relative(console.status.lastSeenAt) : 'Nunca' }}
                  </dd>
                </div>
                <div class="bg-surface px-4 py-3">
                  <dt class="text-xs text-fg-subtle">Endereço MAC</dt>
                  <dd class="mt-1 text-sm" [class]="console.macAddress ? 'font-mono text-fg' : 'text-fg-subtle'">{{ console.macAddress ?? 'Não informado' }}</dd>
                </div>
                <div class="bg-surface px-4 py-3">
                  <dt class="text-xs text-fg-subtle">Identificador do console</dt>
                  <dd class="mt-1 text-sm" [class]="console.hostId ? 'font-mono text-fg' : 'text-fg-subtle'">{{ console.hostId ?? 'Não informado' }}</dd>
                </div>
              </dl>

              <div class="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-xl bg-white/[0.02] px-4 py-3 ring-1 ring-line">
                <p class="flex items-center gap-2 text-sm">
                  <svg lucideLink [size]="15" [class]="console.pairing ? 'text-success' : 'text-fg-subtle'"></svg>
                  @if (console.pairing; as pairing) {
                    <span class="text-fg">Pareado via Chiaki-ng</span>
                    <span class="text-xs text-fg-subtle">desde {{ dateTime(pairing.pairedAt) }}</span>
                  } @else {
                    <span class="text-fg-muted">Não pareado — necessário para despertar o console</span>
                  }
                </p>
                @if (confirmingUnpair() === console.id) {
                  <span class="flex items-center gap-2">
                    <span class="text-sm text-fg">Remover o pareamento?</span>
                    <button type="button" class="btn-secondary text-danger" [disabled]="unpairing()" (click)="unpair(console)">Remover</button>
                    <button type="button" class="btn-ghost" [disabled]="unpairing()" (click)="confirmingUnpair.set(null)">Cancelar</button>
                  </span>
                } @else if (console.pairing) {
                  <button type="button" class="btn-ghost" (click)="confirmingUnpair.set(console.id)">Remover pareamento</button>
                } @else if (pairingFor() !== console.id) {
                  <button type="button" class="btn-secondary" (click)="pairingFor.set(console.id)">Parear</button>
                }
              </div>

              @if (pairingFor() === console.id && !console.pairing) {
                <div class="mt-4">
                  <hub-console-pairing [console]="console" (closed)="pairingFor.set(null)" />
                </div>
              }

              <div class="mt-5 flex flex-wrap items-center gap-3">
                @if (confirmingRemoval() === console.id) {
                  <span class="text-sm text-fg">Remover {{ console.name }} do hub?</span>
                  <button type="button" class="btn-secondary text-danger" [disabled]="removing()" (click)="remove(console)">
                    @if (removing()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
                    Remover
                  </button>
                  <button type="button" class="btn-ghost" [disabled]="removing()" (click)="confirmingRemoval.set(null)">Cancelar</button>
                } @else {
                  <button
                    type="button"
                    class="btn-primary"
                    [disabled]="!!wakeBlocker(console) || waking().has(console.id)"
                    [attr.aria-describedby]="wakeBlocker(console) ? 'wake-hint-' + console.id : null"
                    (click)="wake(console)"
                  >
                    @if (waking().has(console.id)) { <svg lucideLoaderCircle [size]="15" class="animate-spin"></svg>Despertando… } @else { <svg lucidePower [size]="15"></svg>Despertar }
                  </button>
                  <button type="button" class="btn-secondary" [disabled]="checking().has(console.id)" (click)="check(console)">
                    <svg lucideRefreshCw [size]="15" [class.animate-spin]="checking().has(console.id)"></svg>Verificar agora
                  </button>
                  <button type="button" class="btn-ghost" (click)="startEditing(console)"><svg lucidePencil [size]="15"></svg>Editar</button>
                  <button type="button" class="btn-ghost" (click)="confirmingRemoval.set(console.id)"><svg lucideTrash2 [size]="15"></svg>Remover</button>
                }
              </div>
              @if (wakeBlocker(console); as reason) {
                <p class="mt-3 text-xs text-fg-subtle" [id]="'wake-hint-' + console.id">{{ reason }}</p>
              }
              @if (console.status.lastCheckedAt) {
                <p class="mt-1 text-xs text-fg-subtle">Verificado {{ relative(console.status.lastCheckedAt) }}.</p>
              }
              @if (wakeResult(); as result) {
                @if (result.id === console.id) {
                  <p class="alert mt-4" [class]="result.ok ? 'alert-info' : 'alert-danger'" role="status">{{ result.message }}</p>
                }
              }
              @if (actionError(); as error) {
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
        <hub-connection-history />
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
  protected readonly actionError = signal<{ id: string; message: string } | null>(null);
  protected readonly checking = signal<ReadonlySet<string>>(new Set());
  protected readonly now = consoleClock();
  protected readonly pairingFor = signal<string | null>(null);
  protected readonly waking = signal<ReadonlySet<string>>(new Set());
  protected readonly wakeResult = signal<{ id: string; ok: boolean; message: string } | null>(null);

  /** Why waking is not possible right now, shown next to the disabled button; null when it is. */
  protected wakeBlocker(console: GameConsole): string | null {
    if (!console.pairing) {
      return 'Para despertar o console, pareie-o primeiro.';
    }
    if (effectiveState(console.status, this.now()) === 'online') {
      return 'O console já está ligado.';
    }
    return null;
  }

  protected async wake(console: GameConsole): Promise<void> {
    this.waking.update((ids) => new Set(ids).add(console.id));
    this.wakeResult.set(null);
    try {
      const result = await this.store.wake(console.id);
      this.wakeResult.set({ id: console.id, ok: result.outcome === 'succeeded' || result.outcome === 'alreadyOn', message: result.message });
    } catch (error) {
      this.wakeResult.set({ id: console.id, ok: false, message: describeError(error, 'Não foi possível despertar o console.') });
    } finally {
      this.waking.update((ids) => {
        const next = new Set(ids);
        next.delete(console.id);
        return next;
      });
    }
  }
  protected readonly confirmingUnpair = signal<string | null>(null);
  protected readonly unpairing = signal(false);

  protected dateTime(iso: string): string {
    return formatDateTime(iso);
  }

  protected async unpair(console: GameConsole): Promise<void> {
    this.unpairing.set(true);
    this.actionError.set(null);
    try {
      await this.store.removePairing(console.id);
      this.confirmingUnpair.set(null);
    } catch (error) {
      this.actionError.set({ id: console.id, message: describeError(error, 'Não foi possível remover o pareamento.') });
    } finally {
      this.unpairing.set(false);
    }
  }

  protected reachability(console: GameConsole): string {
    return presentReachability(console.status, this.now());
  }

  protected relative(iso: string): string {
    return formatRelative(iso, this.now());
  }

  protected async check(console: GameConsole): Promise<void> {
    this.checking.update((ids) => new Set(ids).add(console.id));
    this.actionError.set(null);
    try {
      await this.store.check(console.id);
    } catch (error) {
      this.actionError.set({ id: console.id, message: describeError(error, 'Não foi possível verificar o console.') });
    } finally {
      this.checking.update((ids) => {
        const next = new Set(ids);
        next.delete(console.id);
        return next;
      });
    }
  }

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
    this.actionError.set(null);
    this.editing.set(console.id);
  }

  protected async remove(console: GameConsole): Promise<void> {
    this.removing.set(true);
    this.actionError.set(null);
    try {
      await this.store.remove(console.id);
      this.confirmingRemoval.set(null);
    } catch (error) {
      this.actionError.set({ id: console.id, message: describeError(error, 'Não foi possível remover o console.') });
    } finally {
      this.removing.set(false);
    }
  }
}
