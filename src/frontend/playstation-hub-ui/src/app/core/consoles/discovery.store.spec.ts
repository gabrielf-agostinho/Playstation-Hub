import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { DiscoveredConsole, DiscoverySnapshot, GameConsole } from '../api/api.models';
import { RealtimeService } from '../realtime/realtime.service';
import { DiscoveryStore, matchRegistered } from './discovery.store';

const found: DiscoveredConsole = {
  ipAddress: '192.168.1.40',
  hostId: '1A2B3C4D5E6F',
  hostName: 'PS5-123',
  hostType: 'PS5',
  powerState: 'standby',
  systemVersion: null,
};

const snapshot = (status: DiscoverySnapshot['status'], consoles: DiscoveredConsole[] = []): DiscoverySnapshot => ({
  status,
  startedAt: '2026-11-30T12:00:00Z',
  finishedAt: status === 'running' ? null : '2026-11-30T12:00:06Z',
  durationSeconds: 6,
  consoles,
  error: null,
});

const registered = (overrides: Partial<GameConsole>): GameConsole => ({
  id: 'c1',
  name: 'Sala',
  ipAddress: '192.168.1.99',
  macAddress: null,
  hostId: null,
  status: {
    state: 'unknown',
    lastKnownState: 'unknown',
    reachability: 'unknown',
    identityMismatch: false,
    lastCheckedAt: null,
    lastSeenAt: null,
    stateChangedAt: null,
    expiresAt: null,
    runningAppName: null,
    lastActivityName: null,
    lastActivityAt: null,
  },
  pairing: null,
  createdAt: '',
  updatedAt: '',
  ...overrides,
});

describe('DiscoveryStore', () => {
  let store: DiscoveryStore;
  let http: HttpTestingController;
  let realtime: RealtimeService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    store = TestBed.inject(DiscoveryStore);
    http = TestBed.inject(HttpTestingController);
    realtime = TestBed.inject(RealtimeService);
  });

  afterEach(() => http.verify());

  it('follows the scan pushed over realtime', () => {
    realtime.discoveryChanged.next(snapshot('running'));
    expect(store.running()).toBe(true);

    realtime.discoveryChanged.next(snapshot('completed', [found]));
    expect(store.running()).toBe(false);
    expect(store.snapshot()?.consoles).toEqual([found]);
  });

  it('ignores a late "running" response once the same scan has finished', async () => {
    const start = store.start();
    realtime.discoveryChanged.next(snapshot('completed', [found]));
    http.expectOne('/api/consoles/discovery').flush(snapshot('running'));
    await start;

    expect(store.snapshot()?.status).toBe('completed');
  });
});

describe('matchRegistered', () => {
  it('prefers the host id over the address', () => {
    const byHostId = registered({ id: 'a', hostId: '1A2B3C4D5E6F', ipAddress: '10.0.0.2' });
    const byAddress = registered({ id: 'b', ipAddress: '192.168.1.40' });

    expect(matchRegistered(found, [byAddress, byHostId])?.id).toBe('a');
    expect(matchRegistered(found, [byAddress])?.id).toBe('b');
    expect(matchRegistered(found, [registered({})])).toBeNull();
  });
});
