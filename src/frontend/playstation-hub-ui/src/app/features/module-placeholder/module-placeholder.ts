import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { LucideConstruction, LucideDynamicIcon, LucideIconInput } from '@lucide/angular';
import { ModuleStatus } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { PageHeader } from '../../shared/ui/page-header';
import { StatusPill } from '../../shared/ui/status-pill';

export interface ModulePlaceholderData {
  moduleKey: string;
  title: string;
  description: string;
  icon: LucideIconInput;
  capabilities: string[];
}

/**
 * Shown for sections whose backend module does not exist yet. It states that plainly instead of
 * rendering an empty interface that could be mistaken for a working feature.
 */
@Component({
  selector: 'hub-module-placeholder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, PageHeader, StatusPill, LucideDynamicIcon, LucideConstruction],
  template: `
    <div class="space-y-6 fade-up">
      <hub-page-header [title]="title()" [description]="description()">
        <hub-status-pill [label]="phaseLabel()" [dot]="false" />
      </hub-page-header>

      <section class="panel flex flex-col items-center px-6 py-14 text-center">
        <div class="relative grid size-16 place-items-center rounded-2xl bg-accent/10 ring-1 ring-accent/25">
          <svg [lucideIcon]="icon()" [size]="28" class="text-accent"></svg>
          <span class="absolute -right-2 -bottom-2 grid size-7 place-items-center rounded-full bg-surface-raised ring-1 ring-line-strong">
            <svg lucideConstruction [size]="14" class="text-warning"></svg>
          </span>
        </div>
        <h2 class="mt-5 text-lg font-semibold text-fg">Módulo ainda não disponível</h2>
        <p class="mt-2 max-w-md text-sm text-fg-muted">
          Esta seção ainda não possui implementação no backend, por isso não exibe dados nem executa ações.
          {{ module() ? 'Ela faz parte da fase ' + module()!.plannedPhase + ' do desenvolvimento.' : '' }}
        </p>

        @if (capabilities().length > 0) {
          <ul class="mt-8 grid w-full max-w-xl gap-2 text-left sm:grid-cols-2">
            @for (capability of capabilities(); track capability) {
              <li class="rounded-xl bg-white/[0.02] px-4 py-2.5 text-sm text-fg-muted ring-1 ring-line">{{ capability }}</li>
            }
          </ul>
        }

        <a routerLink="/dashboard" class="btn-secondary mt-8">Voltar ao dashboard</a>
      </section>
    </div>
  `,
})
export class ModulePlaceholder {
  readonly moduleKey = input.required<string>();
  readonly title = input.required<string>();
  readonly description = input.required<string>();
  readonly icon = input.required<LucideIconInput>();
  readonly capabilities = input<string[]>([]);

  private readonly modules = signal<ModuleStatus[]>([]);
  protected readonly module = computed(() => this.modules().find((m) => m.key === this.moduleKey()));
  protected readonly phaseLabel = computed(() => {
    const module = this.module();
    return module ? `Planejado · fase ${module.plannedPhase}` : 'Planejado';
  });

  constructor() {
    void firstValueFrom(inject(HubApi).getSystemStatus()).then(
      (status) => this.modules.set(status.system.modules),
      () => this.modules.set([]),
    );
  }
}
