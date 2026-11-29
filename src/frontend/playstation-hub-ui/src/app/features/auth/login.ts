import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { LucideLoaderCircle } from '@lucide/angular';
import { SessionStore } from '../../core/auth/session.store';
import { describeError } from '../../core/api/problem';
import { AuthLayout } from './auth-layout';

@Component({
  selector: 'hub-login',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, AuthLayout, LucideLoaderCircle],
  template: `
    <hub-auth-layout title="Entrar no hub" subtitle="Informe a senha de administrador do PlayStation Hub.">
      @if (setupPending()) {
        <div class="alert alert-info">
          A senha de administrador ainda não foi definida. Abra o PlayStation Hub no computador onde ele está
          instalado para concluir a configuração inicial.
        </div>
      } @else {
        <form [formGroup]="form" (ngSubmit)="submit()" class="space-y-5">
          <div>
            <label for="password" class="field-label">Senha</label>
            <input id="password" type="password" class="input" formControlName="password" autocomplete="current-password" autofocus />
          </div>
          @if (error(); as message) {
            <p class="alert alert-danger" role="alert">{{ message }}</p>
          }
          <button type="submit" class="btn-primary w-full" [disabled]="form.invalid || busy()">
            @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
            Entrar
          </button>
        </form>
      }
    </hub-auth-layout>
  `,
})
export class Login {
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({ password: ['', Validators.required] });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly setupPending = computed(() => this.session.session().setupRequired);

  protected async submit(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.session.login(this.form.getRawValue().password);
      await this.router.navigate(['/']);
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível entrar.'));
      this.form.reset();
    } finally {
      this.busy.set(false);
    }
  }
}
