import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { SessionStore } from './session.store';

/** Sends the user back to sign-in when the backend stops accepting the session. */
export const sessionExpiredInterceptor: HttpInterceptorFn = (request, next) => {
  const store = inject(SessionStore);
  const router = inject(Router);

  return next(request).pipe(
    catchError((error: unknown) => {
      const isAuthEndpoint = request.url.startsWith('/api/auth/');
      if (error instanceof HttpErrorResponse && error.status === 401 && !isAuthEndpoint && store.authenticated()) {
        store.markSignedOut();
        void router.navigate(['/login']);
      }
      return throwError(() => error);
    }),
  );
};
