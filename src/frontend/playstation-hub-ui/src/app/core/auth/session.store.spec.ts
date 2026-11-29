import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SessionStore } from './session.store';

describe('SessionStore', () => {
  let store: SessionStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    store = TestBed.inject(SessionStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads the session from the backend', async () => {
    const refresh = store.refresh();
    http.expectOne('/api/auth/session').flush({
      authenticated: true,
      method: 'desktop',
      setupRequired: true,
      setupAllowed: true,
      desktopMode: true,
    });
    await refresh;

    expect(store.authenticated()).toBe(true);
    expect(store.session().method).toBe('desktop');
    expect(store.error()).toBeNull();
  });

  it('reports an unreachable server instead of pretending to be signed out', async () => {
    const refresh = store.refresh();
    http.expectOne('/api/auth/session').error(new ProgressEvent('error'), { status: 0 });
    await refresh;

    expect(store.authenticated()).toBe(false);
    expect(store.error()).toContain('Não foi possível contactar');
  });

  it('signs in and refreshes the session', async () => {
    const login = store.login('secret-password');
    const request = http.expectOne('/api/auth/login');
    expect(request.request.body).toEqual({ password: 'secret-password' });
    request.flush(null, { status: 204, statusText: 'No Content' });
    await Promise.resolve();
    await Promise.resolve();
    http.expectOne('/api/auth/session').flush({
      authenticated: true,
      method: 'password',
      setupRequired: false,
      setupAllowed: false,
      desktopMode: false,
    });
    await login;

    expect(store.authenticated()).toBe(true);
  });
});
