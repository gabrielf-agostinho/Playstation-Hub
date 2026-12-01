import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideExternalLink, LucideLoaderCircle, LucideRefreshCw, LucideShieldAlert, LucideTrophy } from '@lucide/angular';
import { describeError, fieldError } from '../../core/api/problem';
import { PsnStore } from '../../core/psn/psn.store';
import { consoleClock } from '../../shared/console/console-clock';
import { formatDateTime, formatRelative } from '../../shared/time';
import { FreshnessBadge } from '../../shared/ui/freshness-badge';
import { StatusPill } from '../../shared/ui/status-pill';

/** Connects the PSN account without ever asking for its password (see docs/psn-integration.md). */
@Component({
  selector: 'hub-psn-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, StatusPill, FreshnessBadge, LucideLoaderCircle, LucideRefreshCw, LucideShieldAlert, LucideExternalLink, LucideTrophy],
  template: `
    @if (store.status(); as status) {
      @if (status.account; as account) {
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div class="flex items-center gap-4">
            @if (account.avatarImageId) {
              <img [src]="'/api/images/' + account.avatarImageId" alt="" class="size-14 rounded-2xl ring-1 ring-line-strong" />
            } @else {
              <div class="grid size-14 place-items-center rounded-2xl bg-white/[0.04] text-lg font-semibold text-fg-muted ring-1 ring-line-strong">{{ account.onlineId.charAt(0) }}</div>
            }
            <div>
              <p class="flex items-center gap-2 text-base font-semibold text-fg">
                {{ account.onlineId }}
                @if (account.isPlus) { <hub-status-pill label="PS Plus" tone="accent" [dot]="false" /> }
              </p>
              @if (account.trophyLevel !== null) {
                <p class="flex items-center gap-1.5 text-sm text-fg-muted"><svg lucideTrophy [size]="14" class="text-warning"></svg>Nível {{ account.trophyLevel }} · {{ account.trophyProgress }}% para o próximo</p>
              }
            </div>
          </div>
          <div class="flex items-center gap-2">
            @if (account.status === 'reconnectRequired') {
              <hub-status-pill label="Reconexão necessária" tone="warning" />
            } @else {
              <hub-status-pill label="Conectada" tone="success" />
            }
            <hub-freshness-badge [state]="store.freshness(now())" />
          </div>
        </div>

        @if (account.earnedTrophies; as trophies) {
          <dl class="mt-5 grid grid-cols-4 gap-px overflow-hidden rounded-xl bg-line text-center">
            @for (item of [['Platina', trophies.platinum], ['Ouro', trophies.gold], ['Prata', trophies.silver], ['Bronze', trophies.bronze]]; track item[0]) {
              <div class="bg-surface px-3 py-2.5"><dt class="text-xs text-fg-subtle">{{ item[0] }}</dt><dd class="text-sm font-semibold tabular-nums text-fg">{{ item[1] }}</dd></div>
            }
          </dl>
        }

        <p class="mt-4 text-xs text-fg-subtle">
          Perfil atualizado {{ relative(account.profileSyncedAt) }}.
          @if (account.refreshTokenExpiresAt) { A conexão vale até {{ formatDateTime(account.refreshTokenExpiresAt) }}; depois será preciso um novo NPSSO. }
        </p>

        @if (account.status === 'reconnectRequired') {
          <p class="alert alert-warning mt-4" role="status">{{ account.lastError ?? 'A PSN não aceita mais a conexão salva.' }} Os dados já sincronizados continuam disponíveis.</p>
        }

        <div class="mt-5 flex flex-wrap items-center gap-3">
          @if (account.status === 'connected') {
            <button type="button" class="btn-secondary" [disabled]="busy()" (click)="refresh()">
              <svg lucideRefreshCw [size]="15" [class.animate-spin]="busy() === 'refresh'"></svg>Atualizar perfil
            </button>
          }
          @if (confirmDisconnect()) {
            <span class="text-sm text-fg">Desconectar a conta? Jogos e troféus já sincronizados são mantidos.</span>
            <button type="button" class="btn-secondary text-danger" [disabled]="busy()" (click)="disconnect()">Desconectar</button>
            <button type="button" class="btn-ghost" (click)="confirmDisconnect.set(false)">Cancelar</button>
          } @else {
            <button type="button" class="btn-ghost" (click)="confirmDisconnect.set(true)">Desconectar</button>
          }
        </div>
      }

      @if (!status.account || status.account.status === 'reconnectRequired') {
        <div [class.mt-6]="!!status.account" class="space-y-5">
          <div class="alert alert-warning" role="note">
            <svg lucideShieldAlert [size]="18" class="mt-0.5 shrink-0 text-warning"></svg>
            <div class="space-y-1.5">
              <p class="font-medium text-fg">A integração com a PSN não é oficial.</p>
              <p>A Sony não oferece API pública: o hub usa os mesmos serviços do aplicativo oficial, descobertos pela comunidade. Eles podem mudar sem aviso, e o uso excessivo pode levar ao bloqueio da conta. O hub faz poucas requisições para reduzir esse risco, mas não pode eliminá-lo.</p>
            </div>
          </div>

          <ol class="space-y-2 text-sm text-fg-muted">
            <li>1. Entre na sua conta em <a href="https://www.playstation.com" target="_blank" rel="noopener noreferrer" class="text-accent hover:underline">playstation.com</a>.</li>
            <li>
              2. No mesmo navegador, abra
              <a href="https://ca.account.sony.com/api/v1/ssocookie" target="_blank" rel="noopener noreferrer" class="inline-flex items-center gap-1 text-accent hover:underline">ca.account.sony.com/api/v1/ssocookie<svg lucideExternalLink [size]="12"></svg></a>
              e copie o texto exibido.
            </li>
            <li>3. Cole abaixo. Sua senha nunca é pedida; o código é usado uma vez e descartado.</li>
          </ol>

          <div>
            <label for="npsso" class="field-label">NPSSO</label>
            <input id="npsso" type="password" class="input font-mono" autocomplete="off" spellcheck="false" [(ngModel)]="npsso" placeholder='{"npsso":"…"}' />
            @if (npssoError(); as message) {
              <p class="field-error">{{ message }}</p>
            } @else {
              <p class="field-hint">Trate este código como uma senha: não o compartilhe.</p>
            }
          </div>

          <label class="flex items-start gap-3 text-sm text-fg-muted">
            <input type="checkbox" class="mt-1 size-4 accent-[var(--hub-accent)]" [(ngModel)]="acceptRisks" />
            <span>Entendo que a integração não é oficial e que o uso pode trazer riscos à minha conta da PSN.</span>
          </label>

          <button type="button" class="btn-primary" [disabled]="!npsso.trim() || !acceptRisks || busy()" (click)="connect()">
            @if (busy() === 'connect') { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
            {{ status.account ? 'Reconectar conta' : 'Conectar conta' }}
          </button>
        </div>
      }

      @if (error(); as message) {
        <p class="alert alert-danger mt-4" role="alert">{{ message }}</p>
      }

      <p class="mt-5 text-xs" [class]="status.secretStorageKind === 'encryptedFile' ? 'text-warning' : 'text-fg-subtle'">
        Credenciais guardadas em: {{ status.secretStorage }}.
      </p>
    } @else if (error(); as message) {
      <p class="alert alert-danger" role="alert">{{ message }}</p>
    } @else {
      <p class="text-sm text-fg-subtle">Carregando…</p>
    }
  `,
})
export class PsnSettings {
  protected readonly store = inject(PsnStore);
  protected readonly now = consoleClock(30_000);

  protected npsso = '';
  protected acceptRisks = false;
  protected readonly busy = signal<'connect' | 'refresh' | 'disconnect' | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly npssoError = signal<string | null>(null);
  protected readonly confirmDisconnect = signal(false);
  protected readonly formatDateTime = formatDateTime;

  constructor() {
    void this.store.load().catch((error: unknown) => this.error.set(describeError(error, 'Não foi possível carregar a conta da PSN.')));
  }

  protected relative(iso: string): string {
    return formatRelative(iso, this.now());
  }

  protected async connect(): Promise<void> {
    await this.run('connect', async () => {
      await this.store.connect(this.npsso, this.acceptRisks);
      this.npsso = '';
      this.acceptRisks = false;
    });
  }

  protected async refresh(): Promise<void> {
    await this.run('refresh', () => this.store.refresh().then(() => undefined));
  }

  protected async disconnect(): Promise<void> {
    await this.run('disconnect', async () => {
      await this.store.disconnect();
      this.confirmDisconnect.set(false);
    });
  }

  private async run(kind: 'connect' | 'refresh' | 'disconnect', action: () => Promise<void>): Promise<void> {
    this.busy.set(kind);
    this.error.set(null);
    this.npssoError.set(null);
    try {
      await action();
    } catch (error) {
      this.npssoError.set(fieldError(error, 'npsso'));
      this.error.set(this.npssoError() ? null : (fieldError(error, 'acceptRisks') ?? describeError(error, 'A operação com a PSN falhou.')));
    } finally {
      this.busy.set(null);
    }
  }
}
