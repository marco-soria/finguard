import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthProvider } from '../auth/auth-provider';
import { AuthService } from '../auth/auth.service';
import { FakeAuthProvider } from '../auth/fake-auth-provider';
import { RUNTIME_CONFIG } from '../config/runtime-config';
import { ApiError } from './api-error';
import { authInterceptor } from './auth.interceptor';
import { problemDetailsInterceptor } from './problem-details.interceptor';

describe('authInterceptor', () => {
  let provider: FakeAuthProvider;
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    provider = new FakeAuthProvider();
    provider.stored = { accessToken: 'secret-token', expiresAt: '2999-01-01T00:00:00Z' };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthProvider, useValue: provider },
        // Same order as app.config.ts.
        provideHttpClient(withInterceptors([authInterceptor, problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  afterEach(() => backend.verify());

  it('adds the bearer token to /api/ calls', () => {
    http.get('/api/v1/tenancy/me').subscribe();

    const request = backend.expectOne('/api/v1/tenancy/me');
    expect(request.request.headers.get('Authorization')).toBe('Bearer secret-token');
    request.flush({});
  });

  it.each(['/dev/token', 'https://example.com/api/tenancy/me', '/apix/other'])(
    'does not add the token to %s',
    (url) => {
      http.get(url).subscribe();

      const request = backend.expectOne(url);
      expect(request.request.headers.has('Authorization')).toBe(false);
      request.flush({});
    },
  );

  it('signs out on a 401 from /api/', async () => {
    const auth = TestBed.inject(AuthService);
    const call = firstValueFrom(http.get('/api/v1/tenancy/me'));

    backend
      .expectOne('/api/v1/tenancy/me')
      .flush(null, { status: 401, statusText: 'Unauthorized' });

    await expect(call).rejects.toBeInstanceOf(ApiError);
    expect(auth.isAuthenticated()).toBe(false);
    expect(provider.signOutCalls).toBe(1);
  });

  it('keeps the session on other errors', async () => {
    const auth = TestBed.inject(AuthService);
    const call = firstValueFrom(http.get('/api/v1/tenancy/me'));

    backend.expectOne('/api/v1/tenancy/me').flush(null, { status: 403, statusText: 'Forbidden' });

    await expect(call).rejects.toBeInstanceOf(ApiError);
    expect(auth.isAuthenticated()).toBe(true);
  });

  it('routes to onboarding on Tenancy.NotProvisioned and keeps the session', async () => {
    const navigate = vi.mocked(TestBed.inject(Router).navigateByUrl);
    const result = firstValueFrom(http.get('/api/v1/portfolio/submissions'));

    backend
      .expectOne('/api/v1/portfolio/submissions')
      .flush(
        { title: 'Forbidden', status: 403, code: 'Tenancy.NotProvisioned' },
        { status: 403, statusText: 'Forbidden' },
      );

    await expect(result).rejects.toBeInstanceOf(ApiError);
    expect(navigate).toHaveBeenCalledWith('/onboarding');
    expect(provider.signOutCalls).toBe(0);
  });

  it('does not route to onboarding for other 403s', async () => {
    const navigate = vi.mocked(TestBed.inject(Router).navigateByUrl);
    const result = firstValueFrom(http.get('/api/v1/portfolio/submissions'));

    backend
      .expectOne('/api/v1/portfolio/submissions')
      .flush({ title: 'Forbidden', status: 403 }, { status: 403, statusText: 'Forbidden' });

    await expect(result).rejects.toBeInstanceOf(ApiError);
    expect(navigate).not.toHaveBeenCalled();
  });
});

describe('authInterceptor with an Api on another origin', () => {
  const apiOrigin = 'https://api.finguard.example';
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    const provider = new FakeAuthProvider();
    provider.stored = { accessToken: 'secret-token', expiresAt: '2999-01-01T00:00:00Z' };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthProvider, useValue: provider },
        { provide: RUNTIME_CONFIG, useValue: { apiBaseUrl: apiOrigin, auth: { mode: 'dev' } } },
        provideHttpClient(withInterceptors([authInterceptor, problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('adds the bearer token to calls under the Api origin', () => {
    http.get(`${apiOrigin}/api/v1/tenancy/me`).subscribe();

    const request = backend.expectOne(`${apiOrigin}/api/v1/tenancy/me`);
    expect(request.request.headers.get('Authorization')).toBe('Bearer secret-token');
    request.flush({});
  });

  it.each([
    'https://finguard.ciamlogin.com/tenant/oauth2/v2.0/token',
    'https://api.finguard.example.evil.test/api/v1/tenancy/me',
    'https://evil.test/api/v1/tenancy/me',
    'http://api.finguard.example/api/v1/tenancy/me',
    '/api/v1/tenancy/me',
  ])('does not add the token to %s', (url) => {
    http.get(url).subscribe();

    const request = backend.expectOne(url);
    expect(request.request.headers.has('Authorization')).toBe(false);
    request.flush({});
  });
});
