import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RealtimeService, RealtimeState } from '../core/realtime/realtime.service';

const labels: Record<RealtimeState, string> = {
  connected: 'Conectado',
  connecting: 'Conectando…',
  reconnecting: 'Reconectando…',
  disconnected: 'Desconectado',
  'server-stopped': 'Servidor encerrado',
};

@Component({
  selector: 'hub-realtime-indicator',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex items-center gap-2 text-xs text-fg-muted', '[attr.title]': '"Tempo real: " + label()' },
  template: `
    <span class="relative flex size-2">
      @if (state() === 'connected') {
        <span class="absolute inline-flex size-full rounded-full bg-success/60 motion-safe:animate-ping [animation-duration:2.5s]"></span>
      }
      <span class="relative inline-flex size-2 rounded-full" [class]="dotClass()"></span>
    </span>
    @if (!compact()) {
      <span>{{ label() }}</span>
    }
  `,
})
export class RealtimeIndicator {
  readonly compact = input(false);
  protected readonly state = inject(RealtimeService).state;
  protected readonly label = computed(() => labels[this.state()]);
  protected readonly dotClass = computed(() => {
    switch (this.state()) {
      case 'connected':
        return 'bg-success';
      case 'connecting':
      case 'reconnecting':
        return 'bg-warning';
      default:
        return 'bg-danger';
    }
  });
}
