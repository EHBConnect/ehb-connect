import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { authGuard } from './auth.guard';

describe('authGuard', () => {
  let http: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])]
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  function check() {
    return firstValueFrom(TestBed.runInInjectionContext(authGuard));
  }

  it('allows the route only when the server confirms the session (204)', async () => {
    const decision = check();
    const request = http.expectOne('/api/auth/session');
    expect(request.request.method).toBe('GET');
    request.flush(null, { status: 204, statusText: 'No Content' });
    expect(await decision).toBeTrue();
  });

  it('redirects an unauthenticated user to login', async () => {
    const decision = check();
    http.expectOne('/api/auth/session').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(router.serializeUrl(await decision as UrlTree)).toBe('/login?reason=session-required');
  });

  for (const status of [403, 500, 503]) {
    it(`blocks access without claiming the session expired on HTTP ${status}`, async () => {
      const decision = check();
      http.expectOne('/api/auth/session').flush(null, { status, statusText: 'Error' });
      expect(router.serializeUrl(await decision as UrlTree)).toBe('/login?reason=session-unavailable');
    });
  }

  it('blocks access on network failure', async () => {
    const decision = check();
    http.expectOne('/api/auth/session').error(new ProgressEvent('error'));
    expect(router.serializeUrl(await decision as UrlTree)).toBe('/login?reason=session-unavailable');
  });

  it('does not trust an unexpected successful response, e.g. a SPA fallback page', async () => {
    const decision = check();
    http.expectOne('/api/auth/session').flush('<html>index</html>');
    expect(router.serializeUrl(await decision as UrlTree)).toBe('/login?reason=session-unavailable');
  });
});
