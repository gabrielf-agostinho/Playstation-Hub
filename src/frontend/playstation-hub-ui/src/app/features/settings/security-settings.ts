import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { LucideLoaderCircle, LucideShieldCheck } from '@lucide/angular';
import { HubApi } from '../../core/api/hub-api';
import { describeError, fieldError } from '../../core/api/problem';
import { SessionStore } from '../../core/auth/session.store';
import { matchingPasswords, passwordMinLength } from '../../shared/password-validators';

@Component({
  selector: 'hub-security-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, LucideLoaderCircle, LucideShieldCheck],
  template: `
    <div class="mb-6 flex items-start gap-3 rounded-xl bg-white/[0.02] px-4 py-3 ring-1 ring-line">
      <svg lucideShieldCheck [size]="18" class="mt-0.5 shrink-0 text-accent"></svg>
      <p class="text-sm text-fg-muted">
        Sessão atual: <span class="text-fg">{{ sessionLabel() }}</span>.
        @if (session().method === 'desktop') {
          Sessões do aplicativo desktop são válidas apenas neste computador e enquanto o hub estiver em execução.
        }
      </p>
    </div>

    @if (session().setupRequired) {
      <form [formGroup]="setupForm" (ngSubmit)="setup()" class="space-y-5">
        <p class="text-sm text-fg-muted">
          Nenhuma senha de administrador foi definida. Ela é necessária para permitir acesso a partir de outros dispositivos.
        </p>
        <div class="grid gap-4 sm:grid-cols-2">
          <div>
            <label for="newPasswordSetup" class="field-label">Nova senha</label>
            <input id="newPasswordSetup" type="password" class="input" formControlName="password" autocomplete="new-password" />
            <p class="field-hint">Mínimo de {{ minLength }} caracteres.</p>
          </div>
          <div>
            <label for="confirmSetup" class="field-label">Confirmar senha</label>
            <input id="confirmSetup" type="password" class="input" formControlName="confirmation" autocomplete="new-password" />
            @if (setupForm.hasError('passwordMismatch')) {
              <p class="field-error">As senhas não coincidem.</p>
            }
          </div>
        </div>
        @if (error(); as message) {
          <p class="alert alert-danger" role="alert">{{ message }}</p>
        }
        <button type="submit" class="btn-primary" [disabled]="setupForm.invalid || busy()">
          @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
          Definir senha
        </button>
      </form>
    } @else {
      <form [formGroup]="changeForm" (ngSubmit)="change()" class="space-y-5">
        <div class="max-w-sm">
          <label for="currentPassword" class="field-label">Senha atual</label>
          <input id="currentPassword" type="password" class="input" formControlName="currentPassword" autocomplete="current-password" />
          @if (currentPasswordError(); as message) {
            <p class="field-error">{{ message }}</p>
          }
        </div>
        <div class="grid gap-4 sm:grid-cols-2">
          <div>
            <label for="newPassword" class="field-label">Nova senha</label>
            <input id="newPassword" type="password" class="input" formControlName="newPassword" autocomplete="new-password" />
            <p class="field-hint">Mínimo de {{ minLength }} caracteres. Outras sessões serão encerradas.</p>
          </div>
          <div>
            <label for="confirmPassword" class="field-label">Confirmar nova senha</label>
            <input id="confirmPassword" type="password" class="input" formControlName="confirmation" autocomplete="new-password" />
            @if (changeForm.hasError('passwordMismatch')) {
              <p class="field-error">As senhas não coincidem.</p>
            }
          </div>
        </div>
        @if (error(); as message) {
          <p class="alert alert-danger" role="alert">{{ message }}</p>
        }
        <div class="flex items-center gap-3">
          <button type="submit" class="btn-primary" [disabled]="changeForm.invalid || busy()">
            @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
            Alterar senha
          </button>
          @if (done()) {
            <span class="text-sm text-success">Senha atualizada.</span>
          }
        </div>
      </form>
    }
  `,
})
export class SecuritySettings {
  private readonly api = inject(HubApi);
  private readonly sessionStore = inject(SessionStore);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly minLength = passwordMinLength;
  protected readonly session = this.sessionStore.session;
  protected readonly sessionLabel = computed(() =>
    this.session().method === 'desktop' ? 'aplicativo desktop' : 'autenticada por senha',
  );

  protected readonly setupForm = this.formBuilder.group(
    {
      password: ['', [Validators.required, Validators.minLength(passwordMinLength)]],
      confirmation: ['', Validators.required],
    },
    { validators: matchingPasswords('password', 'confirmation') },
  );

  protected readonly changeForm = this.formBuilder.group(
    {
      currentPassword: ['', Validators.required],
      newPassword: ['', [Validators.required, Validators.minLength(passwordMinLength)]],
      confirmation: ['', Validators.required],
    },
    { validators: matchingPasswords('newPassword', 'confirmation') },
  );

  protected readonly busy = signal(false);
  protected readonly done = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly currentPasswordError = signal<string | null>(null);

  protected async setup(): Promise<void> {
    await this.run(async () => {
      await this.sessionStore.setup(this.setupForm.getRawValue().password);
      this.setupForm.reset();
    });
  }

  protected async change(): Promise<void> {
    await this.run(async () => {
      const { currentPassword, newPassword } = this.changeForm.getRawValue();
      await firstValueFrom(this.api.changePassword(currentPassword, newPassword));
      this.changeForm.reset();
    });
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.done.set(false);
    this.error.set(null);
    this.currentPasswordError.set(null);
    try {
      await action();
      this.done.set(true);
    } catch (error) {
      this.currentPasswordError.set(fieldError(error, 'currentPassword'));
      if (!this.currentPasswordError()) {
        this.error.set(describeError(error));
      }
    } finally {
      this.busy.set(false);
    }
  }
}
