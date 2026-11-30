import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { GameConsole } from '../api/api.models';
import { RealtimeService } from '../realtime/realtime.service';
import { ConsoleStore } from './console.store';

const console = (id: string, name: string): GameConsole => ({
  id,
  name,
  ipAddress: '192.168.1.20',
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
  createdAt: '2026-01-01T00:00:00Z',
  updatedAt: '2026-01-01T00:00:00Z',
});

describe('ConsoleStore', () => {
  let store: ConsoleStore;
  let http: HttpTestingController;
  let realtime: RealtimeService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    store = TestBed.inject(ConsoleStore);
    http = TestBed.inject(HttpTestingController);
    realtime = TestBed.inject(RealtimeService);
  });

  afterEach(() => http.verify());

  it('is not loaded until the first response arrives', async () => {
    expect(store.loaded()).toBe(false);

    const load = store.load();
    http.expectOne('/api/consoles').flush([console('b', 'Quarto'), console('a', 'Sala')]);
    await load;

    expect(store.consoles()?.map((c) => c.name)).toEqual(['Quarto', 'Sala']);
  });

  it('applies changes broadcast by other devices', async () => {
    const load = store.load();
    http.expectOne('/api/consoles').flush([console('a', 'Sala')]);
    await load;

    realtime.consoleSaved.next(console('b', 'Escritório'));
    realtime.consoleSaved.next({ ...console('a', 'Sala de estar') });
    expect(store.consoles()?.map((c) => c.name)).toEqual(['Escritório', 'Sala de estar']);

    realtime.consoleRemoved.next('b');
    expect(store.consoles()?.map((c) => c.id)).toEqual(['a']);
  });

  it('removes a console after the backend confirms', async () => {
    const load = store.load();
    http.expectOne('/api/consoles').flush([console('a', 'Sala')]);
    await load;

    const removal = store.remove('a');
    const request = http.expectOne('/api/consoles/a');
    expect(request.request.method).toBe('DELETE');
    expect(store.consoles()?.length).toBe(1);
    request.flush(null, { status: 204, statusText: 'No Content' });
    await removal;

    expect(store.consoles()).toEqual([]);
  });
});
