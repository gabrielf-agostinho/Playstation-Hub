import { ChangeDetectionStrategy, Component, effect, inject, input, output, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { LucideLoaderCircle } from '@lucide/angular';
import { GameConsole, SaveConsole } from '../../core/api/api.models';
import { ConsoleStore } from '../../core/consoles/console.store';
import { describeError, fieldError } from '../../core/api/problem';

type Field = keyof SaveConsole;
const fields: Field[] = ['name', 'ipAddress', 'macAddress', 'hostId'];

/** Mirrors the backend rules only to give early feedback; the backend remains the authority. */
const ipv4Pattern = /^((25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)\.){3}(25[0-5]|2[0-4]\d|1\d\d|[1-9]?\d)$/;
const macPattern = /^([0-9a-fA-F]{2}([:-]?)){5}[0-9a-fA-F]{2}$/;
const hostIdPattern = /^[0-9a-fA-F]{12}$/;

@Component({
  selector: 'hub-console-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, LucideLoaderCircle],
  template: `
    <form [formGroup]="form" (ngSubmit)="save()" class="space-y-5" novalidate>
      <div class="grid gap-5 sm:grid-cols-2">
        <div>
          <label for="console-name" class="field-label">Nome</label>
          <input id="console-name" class="input" formControlName="name" maxlength="40" autocomplete="off" placeholder="PS5 da sala" />
          @if (errors().name; as message) {
            <p class="field-error">{{ message }}</p>
          } @else if (invalid('name')) {
            <p class="field-error">Informe um nome com até 40 caracteres.</p>
          }
        </div>

        <div>
          <label for="console-ip" class="field-label">Endereço IP</label>
          <input id="console-ip" class="input font-mono" formControlName="ipAddress" inputmode="decimal" autocomplete="off" placeholder="192.168.0.10" />
          @if (errors().ipAddress; as message) {
            <p class="field-error">{{ message }}</p>
          } @else if (invalid('ipAddress')) {
            <p class="field-error">Informe um endereço IPv4, como 192.168.0.10.</p>
          } @else {
            <p class="field-hint">Reserve este IP no roteador para que ele não mude.</p>
          }
        </div>

        <div>
          <label for="console-mac" class="field-label">Endereço MAC <span class="font-normal text-fg-subtle">(opcional)</span></label>
          <input id="console-mac" class="input font-mono" formControlName="macAddress" autocomplete="off" placeholder="00:1A:2B:3C:4D:5E" />
          @if (errors().macAddress; as message) {
            <p class="field-error">{{ message }}</p>
          } @else if (invalid('macAddress')) {
            <p class="field-error">Use o formato 00:1A:2B:3C:4D:5E.</p>
          } @else {
            <p class="field-hint">Em Configurações → Sistema → Informações do sistema, no console.</p>
          }
        </div>

        <div>
          <label for="console-host-id" class="field-label">Identificador do console <span class="font-normal text-fg-subtle">(opcional)</span></label>
          <input id="console-host-id" class="input font-mono" formControlName="hostId" maxlength="12" autocomplete="off" placeholder="1A2B3C4D5E6F" />
          @if (errors().hostId; as message) {
            <p class="field-error">{{ message }}</p>
          } @else if (invalid('hostId')) {
            <p class="field-error">São 12 dígitos hexadecimais.</p>
          } @else {
            <p class="field-hint">Preenchido pela descoberta na rede; garante que o IP é deste console.</p>
          }
        </div>
      </div>

      @if (error(); as message) {
        <p class="alert alert-danger" role="alert">{{ message }}</p>
      }

      <div class="flex flex-wrap items-center gap-3">
        <button type="submit" class="btn-primary" [disabled]="form.invalid || busy() || (console() && form.pristine)">
          @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
          {{ console() ? 'Salvar alterações' : 'Cadastrar console' }}
        </button>
        <button type="button" class="btn-ghost" [disabled]="busy()" (click)="cancelled.emit()">Cancelar</button>
      </div>
    </form>
  `,
})
export class ConsoleForm {
  private readonly store = inject(ConsoleStore);

  /** The console being edited; absent when registering a new one. */
  readonly console = input<GameConsole | null>(null);
  /** Values to start a new registration from, such as a discovery result. */
  readonly draft = input<SaveConsole | null>(null);
  readonly saved = output<GameConsole>();
  readonly cancelled = output<void>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(40)]],
    ipAddress: ['', [Validators.required, Validators.pattern(ipv4Pattern)]],
    macAddress: ['', Validators.pattern(macPattern)],
    hostId: ['', Validators.pattern(hostIdPattern)],
  });

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errors = signal<Partial<Record<Field, string>>>({});

  constructor() {
    effect(() => {
      const console = this.console() ?? this.draft();
      this.form.reset({
        name: console?.name ?? '',
        ipAddress: console?.ipAddress ?? '',
        macAddress: console?.macAddress ?? '',
        hostId: console?.hostId ?? '',
      });
    });
  }

  protected invalid(field: Field): boolean {
    const control = this.form.controls[field];
    return control.invalid && (control.dirty || control.touched);
  }

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    this.errors.set({});
    const value = this.form.getRawValue();
    const request: SaveConsole = {
      name: value.name,
      ipAddress: value.ipAddress.trim(),
      macAddress: value.macAddress.trim() || null,
      hostId: value.hostId.trim() || null,
    };

    try {
      const existing = this.console();
      const result = existing ? await this.store.update(existing.id, request) : await this.store.create(request);
      this.saved.emit(result);
    } catch (error) {
      const perField = Object.fromEntries(
        fields.map((field) => [field, fieldError(error, field)]).filter(([, message]) => message !== null),
      ) as Partial<Record<Field, string>>;
      this.errors.set(perField);
      this.error.set(Object.keys(perField).length > 0 ? null : describeError(error, 'Não foi possível salvar o console.'));
    } finally {
      this.busy.set(false);
    }
  }
}
