import { ConsoleStatus } from '../api/api.models';
import { effectiveState, presentReachability, statusFreshness } from './console-status';

const now = Date.parse('2026-11-30T12:00:00Z');

const status = (overrides: Partial<ConsoleStatus> = {}): ConsoleStatus => ({
  state: 'online',
  lastKnownState: 'online',
  reachability: 'reachable',
  identityMismatch: false,
  lastCheckedAt: '2026-11-30T11:59:50Z',
  lastSeenAt: '2026-11-30T11:59:50Z',
  stateChangedAt: '2026-11-30T11:00:00Z',
  expiresAt: '2026-11-30T12:00:50Z',
  runningAppName: null,
  lastActivityName: null,
  lastActivityAt: null,
  ...overrides,
});

describe('console status presentation', () => {
  it('is confirmed while fresh and connected', () => {
    expect(effectiveState(status(), now)).toBe('online');
    expect(statusFreshness(status(), now, 'connected')).toBe('confirmed');
  });

  it('turns stale locally when the evidence expires', () => {
    const expired = status({ expiresAt: '2026-11-30T11:59:59Z' });
    expect(effectiveState(expired, now)).toBe('stale');
    expect(statusFreshness(expired, now, 'connected')).toBe('stale');
    expect(presentReachability(expired, now)).toBe('Desatualizada');
  });

  it('is never confirmed without a realtime channel', () => {
    expect(statusFreshness(status(), now, 'reconnecting')).toBe('stale');
  });

  it('reports nothing for a console never checked', () => {
    const never = status({ state: 'unknown', lastKnownState: 'unknown', reachability: 'unknown', lastCheckedAt: null, expiresAt: null });
    expect(effectiveState(never, now)).toBe('unknown');
    expect(statusFreshness(never, now, 'connected')).toBe('unavailable');
    expect(presentReachability(never, now)).toBe('Não verificada');
  });
});
