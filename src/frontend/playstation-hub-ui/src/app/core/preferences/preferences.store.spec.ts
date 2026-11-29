import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { DOCUMENT } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Preferences } from '../api/api.models';
import { RealtimeService } from '../realtime/realtime.service';
import { PreferencesStore } from './preferences.store';

const preferences: Preferences = {
  hubName: 'Sala',
  accentColor: 'violet',
  reduceMotion: true,
  sidebarCollapsed: false,
  updatedAt: '2026-01-01T00:00:00Z',
};

describe('PreferencesStore', () => {
  let store: PreferencesStore;
  let http: HttpTestingController;
  let realtime: RealtimeService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    store = TestBed.inject(PreferencesStore);
    http = TestBed.inject(HttpTestingController);
    realtime = TestBed.inject(RealtimeService);
  });

  afterEach(() => http.verify());

  it('applies accent and motion preferences to the document', async () => {
    const load = store.load();
    http.expectOne('/api/settings/preferences').flush(preferences);
    await load;
    TestBed.tick();

    const root = TestBed.inject(DOCUMENT).documentElement;
    expect(root.dataset['accent']).toBe('violet');
    expect(root.hasAttribute('data-reduce-motion')).toBe(true);
    expect(store.hubName()).toBe('Sala');
  });

  it('follows changes pushed by other devices', () => {
    realtime.preferencesChanged.next({ ...preferences, hubName: 'Quarto' });
    expect(store.hubName()).toBe('Quarto');
  });

  it('sends a complete update based on current values', async () => {
    realtime.preferencesChanged.next(preferences);

    const update = store.update({ sidebarCollapsed: true });
    const request = http.expectOne('/api/settings/preferences');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ hubName: 'Sala', accentColor: 'violet', reduceMotion: true, sidebarCollapsed: true });
    request.flush({ ...preferences, sidebarCollapsed: true });

    expect((await update).sidebarCollapsed).toBe(true);
  });
});
