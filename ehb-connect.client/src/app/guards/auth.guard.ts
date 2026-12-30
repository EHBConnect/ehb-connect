import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router, UrlTree } from '@angular/router';
import { catchError, map, Observable, of, timeout } from 'rxjs';

// The server, not a local flag or token, decides whether the session is valid.
// Used as canActivateChild for every protected frontend route.
export function authGuard(): Observable<boolean | UrlTree> {
  const http = inject(HttpClient);
  const router = inject(Router);

  return http.get('/api/auth/session', {
    observe: 'response',
    responseType: 'text'
  }).pipe(
    timeout(10_000),
    map(response => response.status === 204
      ? true
      : router.createUrlTree(['/login'], {
          queryParams: { reason: 'session-unavailable' }
        })),
    catchError((error: unknown) => of(router.createUrlTree(['/login'], {
      queryParams: {
        reason: error instanceof HttpErrorResponse && error.status === 401
          ? 'session-required'
          : 'session-unavailable'
      }
    })))
  );
}
