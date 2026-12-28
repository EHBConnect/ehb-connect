import { HTTP_INTERCEPTORS, HttpClient, HttpErrorResponse, provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { SessionInterceptor } from './session.interceptor';

describe('SessionInterceptor', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let router: { url: string; navigate: jasmine.Spy };

  beforeEach(() => {
    router = { url: '/overview', navigate: jasmine.createSpy('navigate').and.resolveTo(true) };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting(),
        { provide: Router, useValue: router },
        { provide: HTTP_INTERCEPTORS, useClass: SessionInterceptor, multi: true }
      ]
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function fail(url: string, status = 401) {
    let failure: HttpErrorResponse | undefined;
    client.get(url).subscribe({ error: error => { failure = error; } });
    http.expectOne(url).flush(null, { status, statusText: 'Error' });
    expect(failure?.status).toBe(status);
  }

  it('passes through successful API responses without a redirect', () => {
    let result: unknown;
    client.get('/api/skills').subscribe(value => { result = value; });
    http.expectOne('/api/skills').flush([{ id: 1 }]);
    expect(result).toEqual([{ id: 1 }]);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('redirects a protected API 401 and propagates the original error', () => {
    fail('/api/projects?limit=10');
    expect(router.navigate).toHaveBeenCalledOnceWith(['/login'], {
      queryParams: { reason: 'session-required' },
      replaceUrl: true
    });
  });

  it('redirects only once for multiple simultaneous 401s', () => {
    fail('/api/projects');
    fail('/api/skills');
    expect(router.navigate).toHaveBeenCalledTimes(1);
  });

  it('does not redirect for 403, 400 or 500', () => {
    fail('/api/projects', 403);
    fail('/api/projects', 400);
    fail('/api/projects', 500);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('does not redirect for a network failure', () => {
    let failure: HttpErrorResponse | undefined;
    client.get('/api/projects').subscribe({ error: error => { failure = error; } });
    http.expectOne('/api/projects').error(new ProgressEvent('error'));
    expect(failure?.status).toBe(0);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  for (const url of ['/login?useCookies=true', '/api/auth/login', '/api/auth/register', '/api/auth/logout']) {
    it(`leaves ${url} errors to the auth component`, () => {
      let failure: HttpErrorResponse | undefined;
      client.post(url, {}).subscribe({ error: error => { failure = error; } });
      http.expectOne(url).flush(null, { status: 401, statusText: 'Unauthorized' });
      expect(failure?.status).toBe(401);
      expect(router.navigate).not.toHaveBeenCalled();
    });
  }

  it('leaves the session probe 401 to the guard', () => {
    fail('/api/auth/session');
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('does not redirect for external API errors', () => {
    fail('https://example.invalid/api/projects');
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('does not redirect again when already on a public page', () => {
    router.url = '/login?reason=session-required';
    fail('/api/projects');
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('does not retry a failed write', () => {
    client.post('/api/projects', {}).subscribe({ error: () => {} });
    http.expectOne('/api/projects').flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectNone('/api/projects');
  });
});
