import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { LucideLoaderCircle } from '@lucide/angular';
import { MonitoringSettings } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError, fieldError } from '../../core/api/problem';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { ToggleSwitch } from '../../shared/ui/toggle-switch';

const intervalOptions = [
  { seconds: 15, label: '15 segundos' },
  { seconds: 30, label: '30 segundos' },
  { seconds: 60, label: '1 minuto' },
  { seconds: 120, label: '2 minutos' },
  { seconds: 300, label: '5 minutos' },
  { seconds: 900, label: '15 minutos' },
  { seconds: 3600, label: '1 hora' },
];

@Component({
  selector: 'hub-monitoring-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ToggleSwitch, LucideLoaderCircle],
  template: `
    @if (settings()) {
      <form [formGroup]="form" (ngSubmit)="save()" class="space-y-6">
        <div class="flex items-center justify-between gap-6 rounded-xl bg-white/[0.02] px-4 py-3 ring-1 ring-line">
          <div>
            <p class="text-sm font-medium text-fg">Verificar periodicamente</p>
            <p class="text-xs text-fg-subtle">Pausa sozinho quando nenhum dispositivo está com o hub aberto.</p>
          </div>
          <hub-toggle-switch formControlName="enabled" label="Verificar periodicamente" />
        </div>

        <div>
          <label for="monitoring-interval" class="field-label">Intervalo entre verificações</label>
          <select id="monitoring-interval" class="input max-w-xs" formControlName="intervalSeconds">
            @for (option of intervalOptions; track option.seconds) {
              <option [ngValue]="option.seconds">{{ option.label }}</option>
            }
          </select>
          @if (intervalError(); as message) {
            <p class="field-error">{{ message }}</p>
          } @else {
            <p class="field-hint">
              Sem verificação recente, o estado é exibido como desatualizado após
              {{ freshnessLabel() }}.
            </p>
          }
        </div>

        <div>
          <label for="history-retention" class="field-label">Manter histórico de conexões por</label>
          <div class="flex items-center gap-2">
            <input id="history-retention" type="number" class="input w-28" formControlName="historyRetentionDays" min="1" max="365" />
            <span class="text-sm text-fg-muted">dias</span>
          </div>
          @if (retentionError(); as message) {
            <p class="field-error">{{ message }}</p>
          } @else {
            <p class="field-hint">Eventos mais antigos são apagados automaticamente (de 1 a 365 dias).</p>
          }
        </div>

        @if (error(); as message) {
          <p class="alert alert-danger" role="alert">{{ message }}</p>
        }

        <div class="flex items-center gap-3">
          <button type="submit" class="btn-primary" [disabled]="form.pristine || form.invalid || busy()">
            @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
            Salvar monitoramento
          </button>
          @if (saved()) {
            <span class="text-sm text-success">Monitoramento salvo.</span>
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
export class MonitoringSettingsForm {
  private readonly api = inject(HubApi);

  protected readonly intervalOptions = intervalOptions;
  protected readonly settings = signal<MonitoringSettings | null>(null);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly intervalError = signal<string | null>(null);
  protected readonly retentionError = signal<string | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    enabled: [true],
    intervalSeconds: [30],
    historyRetentionDays: [30, [Validators.required, Validators.min(1), Validators.max(365)]],
  });

  constructor() {
    const realtime = inject(RealtimeService);
    realtime.monitoringSettingsChanged.pipe(takeUntilDestroyed()).subscribe((settings) => this.apply(settings));
    void firstValueFrom(this.api.getMonitoringSettings()).then(
      (settings) => this.apply(settings),
      (error: unknown) => this.error.set(describeError(error, 'Não foi possível carregar o monitoramento.')),
    );
  }

  protected freshnessLabel(): string {
    const seconds = this.settings()?.freshnessWindowSeconds ?? 60;
    return seconds < 120 ? `${seconds} segundos` : `${Math.round(seconds / 60)} minutos`;
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    this.saved.set(false);
    this.error.set(null);
    this.intervalError.set(null);
    this.retentionError.set(null);
    try {
      const updated = await firstValueFrom(this.api.updateMonitoringSettings(this.form.getRawValue()));
      this.form.markAsPristine();
      this.apply(updated);
      this.saved.set(true);
    } catch (error) {
      this.intervalError.set(fieldError(error, 'intervalSeconds'));
      this.retentionError.set(fieldError(error, 'historyRetentionDays'));
      this.error.set(this.intervalError() || this.retentionError() ? null : describeError(error));
    } finally {
      this.busy.set(false);
    }
  }

  /** Changes made on other devices replace the form only while the user is not editing it. */
  private apply(settings: MonitoringSettings): void {
    this.settings.set(settings);
    if (this.form.pristine) {
      this.form.reset({
        enabled: settings.enabled,
        intervalSeconds: settings.intervalSeconds,
        historyRetentionDays: settings.historyRetentionDays,
      });
    }
  }
}
