import { ConsoleState, ConsoleStatus, NetworkReachability } from '../api/api.models';
import { RealtimeState } from '../realtime/realtime.service';
import { DataFreshness } from '../../shared/ui/freshness-badge';
import { StatusTone } from '../../shared/ui/status-pill';

const statePresentation: Record<ConsoleState, { label: string; tone: StatusTone }> = {
  online: { label: 'Online', tone: 'success' },
  standby: { label: 'Em repouso', tone: 'warning' },
  offline: { label: 'Sem resposta', tone: 'danger' },
  unknown: { label: 'Desconhecido', tone: 'neutral' },
  stale: { label: 'Desatualizado', tone: 'neutral' },
};

const reachabilityLabel: Record<NetworkReachability, string> = {
  reachable: 'Acessível',
  unreachable: 'Sem resposta',
  unknown: 'Não determinada',
};

/** The backend's state can be minutes old; once the evidence expires locally it is stale, without waiting for a push. */
export function effectiveState(status: ConsoleStatus, now: number): ConsoleState {
  if (status.expiresAt && new Date(status.expiresAt).getTime() < now) {
    return 'stale';
  }
  return status.state === 'stale' ? 'stale' : status.lastCheckedAt ? status.lastKnownState : 'unknown';
}

export function presentState(state: ConsoleState): { label: string; tone: StatusTone } {
  return statePresentation[state];
}

export function presentReachability(status: ConsoleStatus, now: number): string {
  if (!status.lastCheckedAt) {
    return 'Não verificada';
  }
  return effectiveState(status, now) === 'stale' ? 'Desatualizada' : reachabilityLabel[status.reachability];
}

/** A check is "confirmed" only while it is fresh and the realtime channel can report newer ones. */
export function statusFreshness(status: ConsoleStatus, now: number, realtime: RealtimeState): DataFreshness {
  if (!status.lastCheckedAt) {
    return 'unavailable';
  }
  return effectiveState(status, now) === 'stale' || realtime !== 'connected' ? 'stale' : 'confirmed';
}
