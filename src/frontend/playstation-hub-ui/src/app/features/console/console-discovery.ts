import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { LucideCheck, LucideLoaderCircle, LucidePlus, LucideRadar, LucideX } from '@lucide/angular';
import { DiscoveredConsole, SaveConsole } from '../../core/api/api.models';
import { describeError } from '../../core/api/problem';
import { ConsoleStore } from '../../core/consoles/console.store';
import { DiscoveryStore, matchRegistered } from '../../core/consoles/discovery.store';
import { StatusPill } from '../../shared/ui/status-pill';

@Component({
  selector: 'hub-console-discovery',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [StatusPill, LucideRadar, LucideLoaderCircle, LucideX, LucidePlus, LucideCheck],
  template: `
    <section class="panel p-6" aria-labelledby="discovery-title" aria-live="polite">
      <div class="flex flex-wrap items-start justify-between gap-4">
        <div>
          <h2 id="discovery-title" class="flex items-center gap-2.5 panel-title">
            <svg lucideRadar [size]="17" class="text-accent"></svg>Procurar na rede
          </h2>
          <p class="mt-1 text-sm text-fg-muted">
            @switch (snapshot()?.status) {
              @case ('running') { Procurando consoles PS5 na rede local por até {{ snapshot()!.durationSeconds }} segundos… }
              @case ('completed') { Busca concluída {{ results().length === 1 ? 'com 1 console encontrado' : 'com ' + results().length + ' consoles encontrados' }}. }
              @case ('cancelled') { Busca cancelada. }
              @case ('failed') { A busca não pôde ser concluída. }
              @default { Encontra consoles PS5 ligados ou em repouso na rede local. }
            }
          </p>
        </div>
        <div class="flex items-center gap-2">
          @if (discovery.running()) {
            <button type="button" class="btn-secondary" [disabled]="busy()" (click)="cancel()">
              <svg lucideX [size]="15"></svg>Cancelar
            </button>
          } @else {
            <button type="button" class="btn-secondary" [disabled]="busy()" (click)="start()">
              @if (busy()) { <svg lucideLoaderCircle [size]="15" class="animate-spin"></svg> } @else { <svg lucideRadar [size]="15"></svg> }
              {{ snapshot() && snapshot()!.status !== 'idle' ? 'Procurar novamente' : 'Procurar' }}
            </button>
          }
          <button type="button" class="btn-ghost" aria-label="Fechar busca" (click)="closed.emit()"><svg lucideX [size]="16"></svg></button>
        </div>
      </div>

      @if (discovery.running()) {
        <div class="mt-5 h-1 overflow-hidden rounded-full bg-white/[0.05]">
          <div class="h-full w-1/3 animate-pulse rounded-full bg-accent/60"></div>
        </div>
      }

      @if (error() ?? snapshot()?.error; as message) {
        <p class="alert alert-danger mt-5" role="alert">{{ message }}</p>
      }

      @if (results().length > 0) {
        <ul class="mt-5 space-y-2">
          @for (result of results(); track result.found.ipAddress + result.found.hostId) {
            <li class="flex flex-wrap items-center justify-between gap-3 rounded-xl bg-white/[0.02] px-4 py-3 ring-1 ring-line">
              <div class="min-w-0">
                <p class="truncate text-sm font-medium text-fg">{{ result.found.hostName ?? 'Console sem nome' }}</p>
                <p class="font-mono text-xs text-fg-muted">
                  {{ result.found.ipAddress }}@if (result.found.hostId) { · {{ result.found.hostId }} }
                </p>
              </div>
              <div class="flex items-center gap-2">
                @if (result.found.powerState === 'on') {
                  <hub-status-pill label="Ligado" tone="success" />
                } @else {
                  <hub-status-pill label="Em repouso" tone="warning" />
                }
                @if (result.registered; as registered) {
                  <span class="inline-flex items-center gap-1.5 text-xs text-fg-subtle"><svg lucideCheck [size]="14"></svg>Cadastrado como {{ registered.name }}</span>
                } @else {
                  <button type="button" class="btn-primary" (click)="register.emit(draftFrom(result.found))">
                    <svg lucidePlus [size]="15"></svg>Cadastrar
                  </button>
                }
              </div>
            </li>
          }
        </ul>
      } @else if (snapshot()?.status === 'completed') {
        <div class="mt-5 rounded-xl bg-white/[0.02] px-4 py-4 text-sm text-fg-muted ring-1 ring-line">
          <p class="font-medium text-fg">Nenhum console respondeu.</p>
          <ul class="mt-2 list-disc space-y-1 pl-5">
            <li>Em repouso, o PS5 só responde com “Permanecer conectado à internet” ativado nas opções de economia de energia.</li>
            <li>O console e este computador precisam estar na mesma rede (sem isolamento de clientes no Wi-Fi).</li>
            <li>O firewall deste computador precisa permitir respostas UDP.</li>
          </ul>
          <p class="mt-2">Você ainda pode cadastrar o console manualmente pelo endereço IP.</p>
        </div>
      }
    </section>
  `,
})
export class ConsoleDiscovery implements OnInit {
  protected readonly discovery = inject(DiscoveryStore);
  private readonly consoles = inject(ConsoleStore);

  /** Starts a scan as soon as the panel opens, unless one is already running. */
  readonly autoStart = input(false);
  readonly register = output<SaveConsole>();
  readonly closed = output<void>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly snapshot = this.discovery.snapshot;

  protected readonly results = computed(() => {
    const registered = this.consoles.consoles() ?? [];
    return (this.snapshot()?.consoles ?? []).map((found) => ({ found, registered: matchRegistered(found, registered) }));
  });

  protected draftFrom(found: DiscoveredConsole): SaveConsole {
    return { name: (found.hostName ?? 'PS5').slice(0, 40), ipAddress: found.ipAddress, macAddress: null, hostId: found.hostId };
  }

  ngOnInit(): void {
    if (this.autoStart() && !this.discovery.running()) {
      void this.start();
    }
  }

  protected async start(): Promise<void> {
    await this.run(() => this.discovery.start(), 'Não foi possível iniciar a busca.');
  }

  protected async cancel(): Promise<void> {
    await this.run(() => this.discovery.cancel(), 'Não foi possível cancelar a busca.');
  }

  private async run(action: () => Promise<void>, fallback: string): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await action();
    } catch (error) {
      this.error.set(describeError(error, fallback));
    } finally {
      this.busy.set(false);
    }
  }
}
