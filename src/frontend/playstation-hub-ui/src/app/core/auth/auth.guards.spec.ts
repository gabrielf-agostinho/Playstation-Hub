import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { SessionState } from '../api/api.models';
import { authGuard } from './auth.guards';
import { SessionStore } from './session.store';

describe('authGuard', () => {
  const session = signal<SessionState>({
    authenticated: false,
    method: null,
    setupRequired: false,
    setupAllowed: false,
    desktopMode: false,
  });

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SessionStore, useValue: { session } }],
    });
  });

  const run = () =>
    TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    ) as boolean | UrlTree;

  const urlOf = (result: boolean | UrlTree) => TestBed.inject(Router).serializeUrl(result as UrlTree);

  it('allows authenticated users', () => {
    session.set({ ...session(), authenticated: true });
    expect(run()).toBe(true);
  });

  it('sends local users to the first-run setup', () => {
    session.set({ ...session(), authenticated: false, setupRequired: true, setupAllowed: true });
    expect(urlOf(run())).toBe('/setup');
  });

  it('sends remote users to sign-in even when setup is pending', () => {
    session.set({ ...session(), authenticated: false, setupRequired: true, setupAllowed: false });
    expect(urlOf(run())).toBe('/login');
  });
});
