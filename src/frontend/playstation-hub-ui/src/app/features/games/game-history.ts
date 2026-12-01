import { ChangeDetectionStrategy, Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { LucideLoaderCircle, LucidePlus, LucideX } from '@lucide/angular';
import { Game, PlaySessionPage, PlaySource } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { describeError, fieldError } from '../../core/api/problem';
import { formatPlayTime } from '../../shared/format-duration';
import { formatDateTime } from '../../shared/time';
import { StatusPill, StatusTone } from '../../shared/ui/status-pill';

const sourcePresentation: Record<PlaySource, { label: string; tone: StatusTone; hint: string }> = {
  psn: { label: 'PSN', tone: 'accent', hint: 'tempo acrescido entre sincronizações' },
  console: { label: 'Console', tone: 'success', hint: 'observado nas verificações do console' },
  remotePlay: { label: 'Remote Play', tone: 'success', hint: 'observado durante uma sessão de Remote Play' },
  manual: { label: 'Manual', tone: 'neutral', hint: 'registrado por você' },
};

/** Play time and history of one game, with the origin of every entry. */
@Component({
  selector: 'hub-game-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, StatusPill, LucideX, LucidePlus, LucideLoaderCircle],
  template: `
    <section class="panel p-6" aria-labelledby="history-title">
      <div class="flex items-start justify-between gap-4">
        <div>
          <h2 id="history-title" class="panel-title">{{ game().title }}</h2>
          <p class="mt-1 text-sm text-fg-muted">
            @if (game().psnPlayTimeSeconds !== null) {
              {{ playTime(game().psnPlayTimeSeconds) }} de jogo segundo a PSN
              @if (game().psnPlayCount) { · {{ game().psnPlayCount }} vezes }
            } @else {
              Tempo total indisponível (o jogo não veio da PSN).
            }
            @if (game().lastPlayedAt) { · última utilização {{ formatDateTime(game().lastPlayedAt!) }} }
          </p>
        </div>
        <button type="button" class="btn-ghost -my-1" aria-label="Fechar histórico" (click)="closed.emit()"><svg lucideX [size]="16"></svg></button>
      </div>

      @if (sessions(); as page) {
        @if (page.items.length === 0) {
          <p class="mt-5 text-sm text-fg-subtle">Nenhuma sessão registrada para este jogo.</p>
        } @else {
          <ol class="mt-5 divide-y divide-line">
            @for (session of page.items; track session.id) {
              <li class="flex flex-wrap items-center justify-between gap-3 py-3">
                <div>
                  <p class="text-sm text-fg">
                    {{ session.durationSeconds !== null ? playTime(session.durationSeconds) : 'Duração desconhecida' }}
                    @if (session.isOpen) { <span class="text-success">· jogando agora</span> }
                  </p>
                  <p class="text-xs text-fg-subtle">
                    @if (session.startedAt) { {{ formatDateTime(session.startedAt) }} } @else if (session.endedAt) { até {{ formatDateTime(session.endedAt) }} }
                    · {{ source(session.source).hint }}
                  </p>
                </div>
                <hub-status-pill [label]="source(session.source).label" [tone]="source(session.source).tone" [dot]="false" />
              </li>
            }
          </ol>
          @if (page.total > page.items.length) {
            <p class="mt-2 text-xs text-fg-subtle">Mostrando as {{ page.items.length }} mais recentes de {{ page.total }}.</p>
          }
        }
      } @else {
        <p class="mt-5 flex items-center gap-2 text-sm text-fg-muted"><svg lucideLoaderCircle [size]="16" class="animate-spin"></svg>Carregando histórico…</p>
      }

      <form class="mt-6 flex flex-wrap items-end gap-3 border-t border-line pt-5" (ngSubmit)="add()">
        <div>
          <label for="session-start" class="field-label">Registrar sessão: início</label>
          <input id="session-start" type="datetime-local" class="input" name="start" [(ngModel)]="start" required />
        </div>
        <div>
          <label for="session-minutes" class="field-label">Duração (min)</label>
          <input id="session-minutes" type="number" class="input w-28" name="minutes" min="1" max="1440" [(ngModel)]="minutes" required />
        </div>
        <button type="submit" class="btn-secondary" [disabled]="!start || !minutes || busy()"><svg lucidePlus [size]="15"></svg>Adicionar</button>
      </form>
      @if (error(); as message) {
        <p class="field-error">{{ message }}</p>
      }
    </section>
  `,
})
export class GameHistory {
  private readonly api = inject(HubApi);

  readonly game = input.required<Game>();
  readonly closed = output<void>();

  protected readonly sessions = signal<PlaySessionPage | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected start = '';
  protected minutes = 60;
  protected readonly formatDateTime = formatDateTime;
  protected readonly playTime = formatPlayTime;

  constructor() {
    effect(() => {
      // Reloads when another game is selected or the game changes (e.g. after a sync).
      void this.load(this.game().id);
    });
  }

  protected source(source: PlaySource) {
    return sourcePresentation[source];
  }

  protected async add(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.api.addGameSession(this.game().id, new Date(this.start).toISOString(), this.minutes));
      this.start = '';
      await this.load(this.game().id);
    } catch (error) {
      this.error.set(fieldError(error, 'duration') ?? fieldError(error, 'startedAt') ?? describeError(error, 'Não foi possível registrar a sessão.'));
    } finally {
      this.busy.set(false);
    }
  }

  private async load(gameId: string): Promise<void> {
    try {
      this.sessions.set(await firstValueFrom(this.api.listGameSessions(gameId, 1)));
    } catch (error) {
      this.error.set(describeError(error, 'Não foi possível carregar o histórico.'));
    }
  }
}
