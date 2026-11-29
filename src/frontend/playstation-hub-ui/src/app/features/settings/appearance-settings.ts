import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { LucideCheck, LucideLoaderCircle } from '@lucide/angular';
import { AccentColor } from '../../core/api/api.models';
import { describeError, fieldError } from '../../core/api/problem';
import { PreferencesStore } from '../../core/preferences/preferences.store';
import { ToggleSwitch } from '../../shared/ui/toggle-switch';

@Component({
  selector: 'hub-appearance-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, ToggleSwitch, LucideCheck, LucideLoaderCircle],
  template: `
    <form [formGroup]="form" (ngSubmit)="save()" class="space-y-6">
      <div>
        <label for="hubName" class="field-label">Nome do hub</label>
        <input id="hubName" class="input max-w-md" formControlName="hubName" maxlength="40" />
        @if (hubNameError(); as message) {
          <p class="field-error">{{ message }}</p>
        } @else {
          <p class="field-hint">Exibido no menu e no dashboard de todos os dispositivos.</p>
        }
      </div>

      <fieldset>
        <legend class="field-label">Cor de destaque</legend>
        <div class="flex gap-3">
          @for (option of accentOptions; track option.value) {
            <button
              type="button"
              class="flex items-center gap-2.5 rounded-xl px-3.5 py-2 text-sm ring-1 transition"
              [class]="form.controls.accentColor.value === option.value ? 'bg-white/[0.06] text-fg ring-line-strong' : 'text-fg-muted ring-line hover:text-fg'"
              [attr.aria-pressed]="form.controls.accentColor.value === option.value"
              (click)="selectAccent(option.value)"
            >
              <span class="grid size-4 place-items-center rounded-full" [style.background]="option.swatch">
                @if (form.controls.accentColor.value === option.value) {
                  <svg lucideCheck [size]="11" class="text-white"></svg>
                }
              </span>
              {{ option.label }}
            </button>
          }
        </div>
      </fieldset>

      <div class="flex items-center justify-between gap-6 rounded-xl bg-white/[0.02] px-4 py-3 ring-1 ring-line">
        <div>
          <p class="text-sm font-medium text-fg">Reduzir animações</p>
          <p class="text-xs text-fg-subtle">Desativa transições e efeitos de movimento.</p>
        </div>
        <hub-toggle-switch formControlName="reduceMotion" label="Reduzir animações" />
      </div>

      <div class="flex items-center justify-between gap-6 rounded-xl bg-white/[0.02] px-4 py-3 ring-1 ring-line">
        <div>
          <p class="text-sm font-medium text-fg">Menu lateral recolhido</p>
          <p class="text-xs text-fg-subtle">Mostra apenas ícones no menu do modo desktop.</p>
        </div>
        <hub-toggle-switch formControlName="sidebarCollapsed" label="Menu lateral recolhido" />
      </div>

      @if (error(); as message) {
        <p class="alert alert-danger" role="alert">{{ message }}</p>
      }

      <div class="flex items-center gap-3">
        <button type="submit" class="btn-primary" [disabled]="form.invalid || form.pristine || busy()">
          @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
          Salvar aparência
        </button>
        @if (saved()) {
          <span class="text-sm text-success">Preferências salvas.</span>
        }
      </div>
    </form>
  `,
})
export class AppearanceSettings {
  private readonly store = inject(PreferencesStore);

  protected readonly accentOptions: { value: AccentColor; label: string; swatch: string }[] = [
    { value: 'blue', label: 'Azul', swatch: '#4c84ff' },
    { value: 'violet', label: 'Violeta', swatch: '#9b7bff' },
  ];

  protected readonly form = inject(NonNullableFormBuilder).group({
    hubName: ['', [Validators.required, Validators.maxLength(40)]],
    accentColor: ['blue' as AccentColor],
    reduceMotion: [false],
    sidebarCollapsed: [false],
  });

  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly hubNameError = signal<string | null>(null);

  constructor() {
    // Keeps the form in sync with changes made on other devices, unless the user is editing it.
    effect(() => {
      const preferences = this.store.preferences();
      if (preferences && this.form.pristine) {
        this.form.reset({
          hubName: preferences.hubName,
          accentColor: preferences.accentColor,
          reduceMotion: preferences.reduceMotion,
          sidebarCollapsed: preferences.sidebarCollapsed,
        });
      }
    });
  }

  protected selectAccent(value: AccentColor): void {
    this.form.controls.accentColor.setValue(value);
    this.form.markAsDirty();
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    this.saved.set(false);
    this.error.set(null);
    this.hubNameError.set(null);
    try {
      const updated = await this.store.update(this.form.getRawValue());
      this.form.reset(
        {
          hubName: updated.hubName,
          accentColor: updated.accentColor,
          reduceMotion: updated.reduceMotion,
          sidebarCollapsed: updated.sidebarCollapsed,
        },
      );
      this.saved.set(true);
    } catch (error) {
      this.hubNameError.set(fieldError(error, 'hubName'));
      this.error.set(this.hubNameError() ? null : describeError(error));
    } finally {
      this.busy.set(false);
    }
  }
}
