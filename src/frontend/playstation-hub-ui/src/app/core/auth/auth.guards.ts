import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionStore } from './session.store';

export const authGuard: CanActivateFn = () => {
  const store = inject(SessionStore);
  const router = inject(Router);
  const session = store.session();

  if (session.authenticated) {
    return true;
  }

  return router.createUrlTree([session.setupRequired && session.setupAllowed ? '/setup' : '/login']);
};

export const guestGuard: CanActivateFn = () => {
  const store = inject(SessionStore);
  return store.authenticated() ? inject(Router).createUrlTree(['/']) : true;
};

export const setupGuard: CanActivateFn = () => {
  const session = inject(SessionStore).session();
  return session.setupRequired && session.setupAllowed && !session.authenticated
    ? true
    : inject(Router).createUrlTree(['/']);
};
