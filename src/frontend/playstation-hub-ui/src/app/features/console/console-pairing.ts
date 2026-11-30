import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { LucideFileUp, LucideLink, LucideLoaderCircle, LucideSearch, LucideX } from '@lucide/angular';
import { ChiakiHost, ChiakiHosts, GameConsole } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError, fieldError } from '../../core/api/problem';
import { ConsoleStore } from '../../core/consoles/console.store';
import { StatusPill } from '../../shared/ui/status-pill';

/** Guided import of the Remote Play registration that Chiaki-ng created for a console. */
@Component({
  selector: 'hub-console-pairing',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [StatusPill, LucideLink, LucideSearch, LucideFileUp, LucideLoaderCircle, LucideX],
  template: `
    <div class="rounded-xl bg-white/[0.02] p-5 ring-1 ring-line">
      <div class="flex items-start justify-between gap-4">
        <h3 class="flex items-center gap-2 text-sm font-semibold text-fg"><svg lucideLink [size]="16" class="text-accent"></svg>Parear {{ console().name }}</h3>
        <button type="button" class="btn-ghost -my-1" aria-label="Fechar pareamento" (click)="closed.emit()"><svg lucideX [size]="16"></svg></button>
      </div>

      <ol class="mt-4 space-y-4 text-sm text-fg-muted">
        <li>
          <p class="font-medium text-fg">1. Registre o console no Chiaki-ng</p>
          <p class="mt-1">
            Abra o Chiaki-ng, escolha o console e informe o ID da sua conta PSN e o PIN exibido no PS5 em
            Configurações → Sistema → Uso remoto → Vincular dispositivo. O hub reutiliza esse registro.
          </p>
        </li>
        <li>
          <p class="font-medium text-fg">2. Traga o registro para o hub</p>
          <div class="mt-2 flex flex-wrap gap-2">
            <button type="button" class="btn-secondary" [disabled]="busy()" (click)="searchLocal()">
              <svg lucideSearch [size]="15"></svg>Procurar no Chiaki-ng deste computador
            </button>
            <label class="btn-secondary cursor-pointer" [class.opacity-50]="busy()">
              <svg lucideFileUp [size]="15"></svg>Enviar arquivo Chiaki.conf
              <input type="file" class="sr-only" accept=".conf,.ini,text/plain" [disabled]="busy()" (change)="upload($event)" />
            </label>
          </div>
          <p class="mt-2 text-xs text-fg-subtle">
            No Linux o arquivo fica em ~/.config/Chiaki/Chiaki.conf. As chaves são cifradas pelo hub e nunca são exibidas.
          </p>
        </li>

        @if (result(); as current) {
          <li>
            <p class="font-medium text-fg">3. Escolha o registro deste console</p>
            @if (!current.found) {
              <p class="mt-1">Nenhuma configuração do Chiaki-ng foi encontrada neste computador. Envie o arquivo Chiaki.conf.</p>
            } @else if (current.hosts.length === 0) {
              <p class="mt-1">O Chiaki-ng ainda não tem consoles registrados.</p>
            } @else {
              @if (current.location) {
                <p class="mt-1 text-xs text-fg-subtle">Lido de {{ current.location }}</p>
              }
              <ul class="mt-2 space-y-2">
                @for (host of current.hosts; track host.macAddress) {
                  <li class="flex flex-wrap items-center justify-between gap-3 rounded-lg bg-surface px-3 py-2 ring-1 ring-line">
                    <div class="min-w-0">
                      <p class="truncate text-sm text-fg">{{ host.nickname ?? 'Console sem nome' }}</p>
                      <p class="font-mono text-xs text-fg-subtle">{{ host.macAddress ?? 'MAC desconhecido' }}</p>
                    </div>
                    <div class="flex items-center gap-2">
                      @if (host.matchedConsoleId === console().id) {
                        <hub-status-pill label="Este console" tone="accent" [dot]="false" />
                      } @else if (host.matchedConsoleName) {
                        <hub-status-pill [label]="host.matchedConsoleName" [dot]="false" />
                      }
                      @if (unusableReason(host); as reason) {
                        <span class="text-xs text-fg-subtle">{{ reason }}</span>
                      } @else {
                        <button type="button" class="btn-primary" [disabled]="busy()" (click)="import(host)">
                          @if (importing() === host.macAddress) { <svg lucideLoaderCircle [size]="15" class="animate-spin"></svg> }
                          Importar
                        </button>
                      }
                    </div>
                  </li>
                }
              </ul>
            }
          </li>
        }
      </ol>

      @if (error(); as message) {
        <p class="alert alert-danger mt-4" role="alert">{{ message }}</p>
      }
    </div>
  `,
})
export class ConsolePairing {
  private readonly api = inject(HubApi);
  private readonly store = inject(ConsoleStore);

  readonly console = input.required<GameConsole>();
  readonly closed = output<void>();

  protected readonly result = signal<ChiakiHosts | null>(null);
  protected readonly busy = signal(false);
  protected readonly importing = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  /** Uploaded content is sent again on import; the hub keeps nothing between requests. */
  private readonly uploaded = signal<string | null>(null);

  protected unusableReason(host: ChiakiHost): string | null {
    if (!host.isPs5) {
      return 'Não é um PS5';
    }
    if (!host.hasKeys || !host.canWake || !host.macAddress) {
      return 'Registro incompleto';
    }
    if (host.matchedConsoleId && host.matchedConsoleId !== this.console().id) {
      return 'Pertence a outro console';
    }
    return null;
  }

  protected async searchLocal(): Promise<void> {
    this.uploaded.set(null);
    await this.list(null);
  }

  protected async upload(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }
    const content = await file.text();
    this.uploaded.set(content);
    await this.list(content);
  }

  protected async import(host: ChiakiHost): Promise<void> {
    this.busy.set(true);
    this.importing.set(host.macAddress);
    this.error.set(null);
    try {
      await this.store.importChiakiPairing(this.console().id, host.macAddress!, this.uploaded());
      this.closed.emit();
    } catch (error) {
      this.error.set(fieldError(error, 'macAddress') ?? describeError(error, 'Não foi possível importar o pareamento.'));
    } finally {
      this.busy.set(false);
      this.importing.set(null);
    }
  }

  private async list(content: string | null): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.result.set(await firstValueFrom(this.api.listChiakiHosts(content)));
    } catch (error) {
      this.result.set(null);
      this.error.set(fieldError(error, 'content') ?? describeError(error, 'Não foi possível ler a configuração do Chiaki-ng.'));
    } finally {
      this.busy.set(false);
    }
  }
}
