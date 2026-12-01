import { ChangeDetectionStrategy, Component, effect, inject, input, output, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { LucideLoaderCircle } from '@lucide/angular';
import { RemotePlaySettings, RemotePlayWindowMode } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError, fieldError } from '../../core/api/problem';

/** Executable and window options used when the hub starts Chiaki-ng. */
@Component({
  selector: 'hub-remote-play-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, LucideLoaderCircle],
  template: `
    <form [formGroup]="form" (ngSubmit)="save()" class="space-y-5">
      <div>
        <label for="chiaki-path" class="field-label">Executável do Chiaki-ng <span class="font-normal text-fg-subtle">(opcional)</span></label>
        <input id="chiaki-path" class="input font-mono" formControlName="customExecutablePath" autocomplete="off" placeholder="/home/usuario/Aplicativos/chiaki-ng.AppImage" />
        @if (pathError(); as message) {
          <p class="field-error">{{ message }}</p>
        } @else {
          <p class="field-hint">Deixe em branco para detectar automaticamente (instalação nativa ou Flatpak). Use para um AppImage.</p>
        }
      </div>

      <div>
        <label for="chiaki-window" class="field-label">Janela da sessão</label>
        <select id="chiaki-window" class="input max-w-xs" formControlName="windowMode">
          @for (option of windowModes; track option.value) {
            <option [value]="option.value">{{ option.label }}</option>
          }
        </select>
      </div>

      @if (error(); as message) {
        <p class="alert alert-danger" role="alert">{{ message }}</p>
      }

      <div class="flex items-center gap-3">
        <button type="submit" class="btn-primary" [disabled]="form.pristine || busy()">
          @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
          Salvar
        </button>
        @if (saved()) {
          <span class="text-sm text-success">Configuração salva.</span>
        }
      </div>
    </form>
  `,
})
export class RemotePlaySettingsForm {
  private readonly api = inject(HubApi);

  readonly settings = input.required<RemotePlaySettings>();
  readonly changed = output<void>();

  protected readonly windowModes: { value: RemotePlayWindowMode; label: string }[] = [
    { value: 'window', label: 'Janela' },
    { value: 'fullscreen', label: 'Tela cheia (mantém proporção)' },
    { value: 'zoom', label: 'Tela cheia com zoom (corta bordas)' },
    { value: 'stretch', label: 'Tela cheia esticada' },
  ];

  protected readonly form = inject(NonNullableFormBuilder).group({
    customExecutablePath: [''],
    windowMode: ['window' as RemotePlayWindowMode],
  });

  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly pathError = signal<string | null>(null);

  constructor() {
    // Follows changes saved on other devices unless the user is editing.
    effect(() => {
      const settings = this.settings();
      if (this.form.pristine) {
        this.form.reset({ customExecutablePath: settings.customExecutablePath ?? '', windowMode: settings.windowMode });
      }
    });
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    this.saved.set(false);
    this.error.set(null);
    this.pathError.set(null);
    const value = this.form.getRawValue();
    try {
      await firstValueFrom(
        this.api.updateRemotePlaySettings({ customExecutablePath: value.customExecutablePath.trim() || null, windowMode: value.windowMode }),
      );
      this.form.markAsPristine();
      this.saved.set(true);
      this.changed.emit();
    } catch (error) {
      this.pathError.set(fieldError(error, 'customExecutablePath'));
      this.error.set(this.pathError() ? null : describeError(error, 'Não foi possível salvar a configuração.'));
    } finally {
      this.busy.set(false);
    }
  }
}
