import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { LucideLoaderCircle } from '@lucide/angular';
import { SessionStore } from '../../core/auth/session.store';
import { describeError } from '../../core/api/problem';
import { matchingPasswords, passwordMinLength } from '../../shared/password-validators';
import { AuthLayout } from './auth-layout';

@Component({
  selector: 'hub-setup',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, AuthLayout, LucideLoaderCircle],
  template: `
    <hub-auth-layout title="Bem-vindo ao PlayStation Hub" subtitle="Defina a senha de administrador. Ela protege o acesso ao hub a partir de outros dispositivos.">
      <form [formGroup]="form" (ngSubmit)="submit()" class="space-y-5">
        <div>
          <label for="password" class="field-label">Senha</label>
          <input id="password" type="password" class="input" formControlName="password" autocomplete="new-password" autofocus />
          <p class="field-hint">Mínimo de {{ minLength }} caracteres.</p>
        </div>
        <div>
          <label for="confirmation" class="field-label">Confirmar senha</label>
          <input id="confirmation" type="password" class="input" formControlName="confirmation" autocomplete="new-password" />
          @if (form.hasError('passwordMismatch')) {
            <p class="field-error">As senhas não coincidem.</p>
          }
        </div>
        @if (error(); as message) {
          <p class="alert alert-danger" role="alert">{{ message }}</p>
        }
        <button type="submit" class="btn-primary w-full" [disabled]="form.invalid || busy()">
          @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
          Definir senha e continuar
        </button>
      </form>
    </hub-auth-layout>
  `,
})
export class Setup {
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);

  protected readonly minLength = passwordMinLength;
  protected readonly form = inject(NonNullableFormBuilder).group(
    {
      password: ['', [Validators.required, Validators.minLength(passwordMinLength)]],
      confirmation: ['', Validators.required],
    },
    { validators: matchingPasswords('password', 'confirmation') },
  );
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async submit(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.session.setup(this.form.getRawValue().password);
      await this.router.navigate(['/']);
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível definir a senha.'));
    } finally {
      this.busy.set(false);
    }
  }
}
