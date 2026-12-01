import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { LucideActivity, LucideGamepad2, LucideGlobe, LucideInfo, LucidePalette, LucideShieldCheck } from '@lucide/angular';
import { SystemStatus } from '../../core/api/api.models';
import { HubApi } from '../../core/api/hub-api';
import { PageHeader } from '../../shared/ui/page-header';
import { formatDateTime } from '../../shared/time';
import { AppearanceSettings } from './appearance-settings';
import { MonitoringSettingsForm } from './monitoring-settings';
import { NetworkSettings } from './network-settings';
import { PsnSettings } from './psn-settings';
import { SecuritySettings } from './security-settings';

@Component({
  selector: 'hub-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    PageHeader,
    AppearanceSettings,
    NetworkSettings,
    MonitoringSettingsForm,
    PsnSettings,
    LucideGamepad2,
    LucideActivity,
    SecuritySettings,
    LucidePalette,
    LucideGlobe,
    LucideShieldCheck,
    LucideInfo,
  ],
  template: `
    <div class="space-y-6 fade-up">
      <hub-page-header title="Settings" description="Preferências, acesso pela rede e segurança do PlayStation Hub." />

      <section class="panel p-6" aria-labelledby="appearance-title">
        <h2 id="appearance-title" class="mb-6 flex items-center gap-2.5 panel-title"><svg lucidePalette [size]="17" class="text-accent"></svg>Aparência</h2>
        <hub-appearance-settings />
      </section>

      <section class="panel p-6" aria-labelledby="network-title">
        <h2 id="network-title" class="mb-6 flex items-center gap-2.5 panel-title"><svg lucideGlobe [size]="17" class="text-accent"></svg>Rede e acesso</h2>
        <hub-network-settings />
      </section>

      <section class="panel p-6" aria-labelledby="monitoring-title">
        <h2 id="monitoring-title" class="mb-6 flex items-center gap-2.5 panel-title"><svg lucideActivity [size]="17" class="text-accent"></svg>Monitoramento do console</h2>
        <hub-monitoring-settings />
      </section>

      <section class="panel p-6" aria-labelledby="psn-title">
        <h2 id="psn-title" class="mb-6 flex items-center gap-2.5 panel-title"><svg lucideGamepad2 [size]="17" class="text-accent"></svg>PlayStation Network</h2>
        <hub-psn-settings />
      </section>

      <section class="panel p-6" aria-labelledby="security-title">
        <h2 id="security-title" class="mb-6 flex items-center gap-2.5 panel-title"><svg lucideShieldCheck [size]="17" class="text-accent"></svg>Segurança</h2>
        <hub-security-settings />
      </section>

      <section class="panel p-6" aria-labelledby="about-title">
        <h2 id="about-title" class="mb-4 flex items-center gap-2.5 panel-title"><svg lucideInfo [size]="17" class="text-accent"></svg>Sobre</h2>
        @if (system(); as s) {
          <dl class="grid gap-x-8 gap-y-3 text-sm sm:grid-cols-2">
            <div class="flex justify-between gap-4 sm:block"><dt class="text-fg-subtle">Versão</dt><dd class="text-fg">{{ s.version }}</dd></div>
            <div class="flex justify-between gap-4 sm:block"><dt class="text-fg-subtle">Modo</dt><dd class="text-fg">{{ s.mode === 'desktop' ? 'Aplicativo desktop' : 'Servidor web' }}</dd></div>
            <div class="flex justify-between gap-4 sm:block"><dt class="text-fg-subtle">Sistema operacional</dt><dd class="text-fg">{{ s.operatingSystem }}</dd></div>
            <div class="flex justify-between gap-4 sm:block"><dt class="text-fg-subtle">Iniciado em</dt><dd class="text-fg">{{ formatDateTime(s.startedAt) }}</dd></div>
          </dl>
        } @else {
          <p class="text-sm text-fg-subtle">Informações indisponíveis.</p>
        }
      </section>
    </div>
  `,
})
export class Settings {
  protected readonly system = signal<SystemStatus | null>(null);
  protected readonly formatDateTime = formatDateTime;

  constructor() {
    void firstValueFrom(inject(HubApi).getSystemStatus()).then(
      (status) => this.system.set(status.system),
      () => this.system.set(null),
    );
  }
}
