import { Injectable } from '@angular/core';
import {
  HttpErrorResponse, HttpEvent, HttpHandler, HttpInterceptor, HttpRequest
} from '@angular/common/http';
import { Router } from '@angular/router';
import { catchError, Observable, throwError } from 'rxjs';

// Auth operations have their own error handling. In particular, a failed login
// must not be interpreted as a previously authenticated session expiring.
const authenticationPaths = new Set([
  '/api/auth/login',
  '/api/auth/register',
  '/api/auth/logout',
  '/api/auth/session'
]);

const publicPages = new Set(['/', '/welcome', '/login', '/register']);

@Injectable()
export class SessionInterceptor implements HttpInterceptor {
  private redirectPending = false;

  constructor(private readonly router: Router) {}

  intercept(request: HttpRequest<unknown>, next: HttpHandler): Observable<HttpEvent<unknown>> {
    // All EhB Connect API calls use root-relative URLs. Never react to an
    // external API's 401, and never modify requests, headers or cookies.
    const path = request.url.split(/[?#]/, 1)[0].toLowerCase().replace(/\/+$/, '');
    const isProtectedApi = path.startsWith('/api/') && !authenticationPaths.has(path);

    if (!isProtectedApi) {
      return next.handle(request);
    }

    return next.handle(request).pipe(
      catchError((error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.redirectToLogin();
        }

        // Preserve the original HTTP failure; components still handle their
        // own 403, validation, network and server errors. Never retry writes.
        return throwError(() => error);
      })
    );
  }

  private redirectToLogin(): void {
    const currentPage = this.router.url.split(/[?#]/, 1)[0];
    if (this.redirectPending || publicPages.has(currentPage)) {
      return;
    }

    this.redirectPending = true;
    void this.router.navigate(['/login'], {
      queryParams: { reason: 'session-required' },
      replaceUrl: true
    }).then(
      () => { this.redirectPending = false; },
      () => { this.redirectPending = false; }
    );
  }
}
