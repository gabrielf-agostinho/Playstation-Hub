import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { LucideLoaderCircle, LucideRotateCw } from '@lucide/angular';
import { HostSettings } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError, fieldError } from '../../core/api/problem';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { ToggleSwitch } from '../../shared/ui/toggle-switch';

type AccessMode = 'local' | 'lan' | 'custom';

@Component({
  selector: 'hub-network-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ToggleSwitch, LucideLoaderCircle, LucideRotateCw],
  template: `
    @if (settings(); as current) {
      @if (current.restartRequired) {
        <div class="alert alert-warning mb-6" role="status">
          <svg lucideRotateCw [size]="18" class="mt-0.5 shrink-0 text-warning"></svg>
          <p>
            As configurações salvas só entram em vigor após reiniciar o PlayStation Hub. Em execução agora:
            <strong class="font-medium">{{ current.activeUseHttps ? 'https' : 'http' }}://{{ current.activeListenAddress }}:{{ current.activePort }}</strong>.
          </p>
        </div>
      }

      <form [formGroup]="form" (ngSubmit)="save()" class="space-y-6">
        <fieldset>
          <legend class="field-label">Quem pode acessar</legend>
          <div class="grid gap-2 sm:grid-cols-3">
            @for (option of accessOptions; track option.value) {
              <label
                class="cursor-pointer rounded-xl px-4 py-3 ring-1 transition"
                [class]="form.controls.mode.value === option.value ? 'bg-accent/10 ring-accent/40' : 'bg-white/[0.02] ring-line hover:ring-line-strong'"
              >
                <input type="radio" class="sr-only" formControlName="mode" [value]="option.value" (change)="onModeChange()" />
                <span class="block text-sm font-medium text-fg">{{ option.label }}</span>
                <span class="mt-0.5 block text-xs text-fg-subtle">{{ option.hint }}</span>
              </label>
            }
          </div>
        </fieldset>

        <div class="grid gap-4 sm:grid-cols-[1fr_10rem]">
          <div>
            <label for="listenAddress" class="field-label">Endereço de escuta</label>
            <input id="listenAddress" class="input font-mono" formControlName="listenAddress" [readonly]="form.controls.mode.value !== 'custom'" />
            @if (addressError(); as message) {
              <p class="field-error">{{ message }}</p>
            }
          </div>
          <div>
            <label for="port" class="field-label">Porta</label>
            <input id="port" type="number" class="input font-mono" formControlName="port" min="1024" max="65535" />
            @if (portError(); as message) {
              <p class="field-error">{{ message }}</p>
            }
          </div>
        </div>

        <div class="flex items-center justify-between gap-6 rounded-xl bg-white/[0.02] px-4 py-3 ring-1 ring-line">
          <div>
            <p class="text-sm font-medium text-fg">HTTPS</p>
            <p class="text-xs text-fg-subtle">Criptografa o tráfego na rede com um certificado autoassinado gerado pelo hub. Navegadores exibirão um aviso até que o certificado seja confiado.</p>
          </div>
          <hub-toggle-switch formControlName="useHttps" label="HTTPS" />
        </div>

        @if (exposesNetwork()) {
          <p class="alert alert-info">
            Outros dispositivos da rede poderão abrir o hub e precisarão da senha de administrador para entrar.
          </p>
        }

        @if (error(); as message) {
          <p class="alert alert-danger" role="alert">{{ message }}</p>
        }

        <div class="flex items-center gap-3">
          <button type="submit" class="btn-primary" [disabled]="form.invalid || form.pristine || busy()">
            @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
            Salvar rede
          </button>
          @if (saved()) {
            <span class="text-sm text-success">Salvo. Reinicie o hub para aplicar.</span>
          }
        </div>
      </form>
    } @else if (error(); as message) {
      <p class="alert alert-danger" role="alert">{{ message }}</p>
    } @else {
      <p class="text-sm text-fg-subtle">Carregando…</p>
    }
  `,
})
export class NetworkSettings {
  private readonly api = inject(HubApi);

  protected readonly accessOptions: { value: AccessMode; label: string; hint: string }[] = [
    { value: 'local', label: 'Somente este computador', hint: '127.0.0.1' },
    { value: 'lan', label: 'Rede local', hint: 'Todas as interfaces (0.0.0.0)' },
    { value: 'custom', label: 'Personalizado', hint: 'Um endereço específico' },
  ];

  protected readonly form = inject(NonNullableFormBuilder).group({
    mode: ['local' as AccessMode],
    listenAddress: ['127.0.0.1', Validators.required],
    port: [5280, [Validators.required, Validators.min(1024), Validators.max(65535)]],
    useHttps: [false],
  });

  protected readonly settings = signal<HostSettings | null>(null);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly addressError = signal<string | null>(null);
  protected readonly portError = signal<string | null>(null);
  private readonly mode = signal<AccessMode>('local');
  protected readonly exposesNetwork = computed(() => this.mode() !== 'local');

  constructor() {
    inject(RealtimeService)
      .hostSettingsChanged.pipe(takeUntilDestroyed())
      .subscribe((settings) => {
        this.settings.set(settings);
        if (this.form.pristine) {
          this.resetForm(settings);
        }
      });
    void this.load();
  }

  protected onModeChange(): void {
    const mode = this.form.controls.mode.value;
    this.mode.set(mode);
    if (mode === 'local') {
      this.form.controls.listenAddress.setValue('127.0.0.1');
    } else if (mode === 'lan') {
      this.form.controls.listenAddress.setValue('0.0.0.0');
    }
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    this.saved.set(false);
    this.error.set(null);
    this.addressError.set(null);
    this.portError.set(null);
    try {
      const { listenAddress, port, useHttps } = this.form.getRawValue();
      const updated = await firstValueFrom(this.api.updateHostSettings({ listenAddress, port: Number(port), useHttps }));
      this.settings.set(updated);
      this.resetForm(updated);
      this.saved.set(updated.restartRequired);
    } catch (error) {
      this.addressError.set(fieldError(error, 'listenAddress'));
      this.portError.set(fieldError(error, 'port'));
      if (!this.addressError() && !this.portError()) {
        this.error.set(describeError(error));
      }
    } finally {
      this.busy.set(false);
    }
  }

  private async load(): Promise<void> {
    try {
      const settings = await firstValueFrom(this.api.getHostSettings());
      this.settings.set(settings);
      this.resetForm(settings);
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível carregar as configurações de rede.'));
    }
  }

  private resetForm(settings: HostSettings): void {
    const mode: AccessMode =
      settings.listenAddress === '127.0.0.1' ? 'local' : settings.listenAddress === '0.0.0.0' ? 'lan' : 'custom';
    this.mode.set(mode);
    this.form.reset({ mode, listenAddress: settings.listenAddress, port: settings.port, useHttps: settings.useHttps });
  }
}
