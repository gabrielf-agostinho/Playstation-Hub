import { ChangeDetectionStrategy, Component, effect, inject, input, output, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { LucideImagePlus, LucideLoaderCircle } from '@lucide/angular';
import { Game, GamePlatform, SaveGame } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError, fieldError } from '../../core/api/problem';
import { platformOptions } from './platforms';

type Field = keyof SaveGame;
const fields: Field[] = ['title', 'titleId', 'platform', 'category'];

@Component({
  selector: 'hub-game-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, LucideLoaderCircle, LucideImagePlus],
  template: `
    <form [formGroup]="form" (ngSubmit)="save()" class="space-y-5" novalidate>
      <div class="grid gap-5 sm:grid-cols-2">
        <div class="sm:col-span-2">
          <label for="game-title" class="field-label">Nome</label>
          <input id="game-title" class="input" formControlName="title" maxlength="120" autocomplete="off" />
          @if (errors().title; as message) { <p class="field-error">{{ message }}</p> }
        </div>
        <div>
          <label for="game-platform" class="field-label">Plataforma</label>
          <select id="game-platform" class="input" formControlName="platform">
            @for (option of platforms; track option.value) { <option [value]="option.value">{{ option.label }}</option> }
          </select>
        </div>
        <div>
          <label for="game-category" class="field-label">Categoria <span class="font-normal text-fg-subtle">(opcional)</span></label>
          <input id="game-category" class="input" formControlName="category" maxlength="40" [attr.list]="'game-categories'" placeholder="RPG, Ação, Coleção…" />
          <datalist id="game-categories">
            @for (category of categories(); track category) { <option [value]="category"></option> }
          </datalist>
          @if (errors().category; as message) { <p class="field-error">{{ message }}</p> }
        </div>
        <div>
          <label for="game-title-id" class="field-label">Identificador <span class="font-normal text-fg-subtle">(opcional)</span></label>
          <input id="game-title-id" class="input font-mono" formControlName="titleId" maxlength="12" autocomplete="off" placeholder="PPSA01234_00" />
          @if (errors().titleId; as message) {
            <p class="field-error">{{ message }}</p>
          } @else {
            <p class="field-hint">Código da PlayStation Store; evita duplicar o jogo na sincronização com a PSN.</p>
          }
        </div>
        <div>
          <span class="field-label">Capa <span class="font-normal text-fg-subtle">(opcional)</span></span>
          <label class="btn-secondary cursor-pointer">
            <svg lucideImagePlus [size]="15"></svg>{{ cover() ? cover()!.name : 'Escolher imagem' }}
            <input type="file" class="sr-only" accept="image/png,image/jpeg,image/webp,image/gif" (change)="pickCover($event)" />
          </label>
          @if (coverError(); as message) { <p class="field-error">{{ message }}</p> } @else { <p class="field-hint">PNG, JPEG, WebP ou GIF, até 5 MB.</p> }
        </div>
      </div>

      @if (error(); as message) {
        <p class="alert alert-danger" role="alert">{{ message }}</p>
      }

      <div class="flex items-center gap-3">
        <button type="submit" class="btn-primary" [disabled]="form.invalid || busy()">
          @if (busy()) { <svg lucideLoaderCircle [size]="16" class="animate-spin"></svg> }
          {{ game() ? 'Salvar alterações' : 'Adicionar jogo' }}
        </button>
        <button type="button" class="btn-ghost" [disabled]="busy()" (click)="cancelled.emit()">Cancelar</button>
      </div>
    </form>
  `,
})
export class GameForm {
  private readonly api = inject(HubApi);

  readonly game = input<Game | null>(null);
  readonly categories = input<string[]>([]);
  readonly saved = output<Game>();
  readonly cancelled = output<void>();

  protected readonly platforms = platformOptions;
  protected readonly form = inject(NonNullableFormBuilder).group({
    title: ['', [Validators.required, Validators.maxLength(120)]],
    titleId: [''],
    platform: ['ps5' as GamePlatform],
    category: [''],
  });

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly coverError = signal<string | null>(null);
  protected readonly errors = signal<Partial<Record<Field, string>>>({});
  protected readonly cover = signal<File | null>(null);

  constructor() {
    effect(() => {
      const game = this.game();
      this.form.reset({
        title: game?.title ?? '',
        titleId: game?.titleId ?? '',
        platform: game?.platform ?? 'ps5',
        category: game?.category ?? '',
      });
    });
  }

  protected pickCover(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    this.coverError.set(file && file.size > 5 * 1024 * 1024 ? 'A imagem deve ter no máximo 5 MB.' : null);
    this.cover.set(this.coverError() ? null : file);
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.errors.set({});
    const value = this.form.getRawValue();
    const request: SaveGame = {
      title: value.title,
      titleId: value.titleId.trim() || null,
      platform: value.platform,
      category: value.category.trim() || null,
    };

    try {
      const existing = this.game();
      let saved = await firstValueFrom(existing ? this.api.updateGame(existing.id, request) : this.api.addGame(request));
      const cover = this.cover();
      if (cover) {
        try {
          saved = await firstValueFrom(this.api.uploadGameCover(saved.id, cover));
        } catch (error) {
          // The game itself was saved; only the cover failed.
          this.coverError.set(fieldError(error, 'file') ?? describeError(error, 'A capa não pôde ser enviada.'));
          return;
        }
      }
      this.saved.emit(saved);
    } catch (error) {
      const perField = Object.fromEntries(
        fields.map((field) => [field, fieldError(error, field)]).filter(([, message]) => message !== null),
      ) as Partial<Record<Field, string>>;
      this.errors.set(perField);
      this.error.set(Object.keys(perField).length > 0 ? null : describeError(error, 'Não foi possível salvar o jogo.'));
    } finally {
      this.busy.set(false);
    }
  }
}
