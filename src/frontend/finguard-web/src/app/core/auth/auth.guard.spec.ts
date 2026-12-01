import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  convertToParamMap,
  provideRouter,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { AuthProvider } from './auth-provider';
import { authGuard, guestGuard } from './auth.guard';
import { AuthService } from './auth.service';
import { FakeAuthProvider } from './fake-auth-provider';

describe('authGuard', () => {
  let provider: FakeAuthProvider;

  beforeEach(() => {
    provider = new FakeAuthProvider();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthProvider, useValue: provider }],
    });
  });

  const run = () =>
    TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    );

  it('redirects to /login when signed out', async () => {
    const result = await run();

    expect(result).toBeInstanceOf(UrlTree);
    expect(String(result)).toBe('/login');
  });

  it('keeps the requested page as returnUrl when signed out', async () => {
    const result = await TestBed.runInInjectionContext(() =>
      authGuard({} as ActivatedRouteSnapshot, { url: '/submissions/42' } as RouterStateSnapshot),
    );

    expect(String(result)).toBe('/login?returnUrl=%2Fsubmissions%2F42');
  });

  it('allows navigation when signed in', async () => {
    provider.stored = { accessToken: 't', expiresAt: '2999-01-01T00:00:00Z' };

    expect(await run()).toBe(true);
  });

  it('renews an expired session silently and allows navigation', async () => {
    provider.stored = { accessToken: 'old', expiresAt: '2000-01-01T00:00:00Z' };
    provider.refreshed = { accessToken: 'new', expiresAt: '2999-01-01T00:00:00Z' };

    expect(await run()).toBe(true);
    expect(TestBed.inject(AuthService).accessToken()).toBe('new');
  });

  it('redirects to /login when an expired session cannot be renewed', async () => {
    provider.stored = { accessToken: 'old', expiresAt: '2000-01-01T00:00:00Z' };

    const result = await run();

    expect(String(result)).toBe('/login');
    expect(TestBed.inject(AuthService).isAuthenticated()).toBe(false);
  });
});

describe('guestGuard', () => {
  let provider: FakeAuthProvider;

  beforeEach(() => {
    provider = new FakeAuthProvider();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthProvider, useValue: provider }],
    });
  });

  const signedIn = { accessToken: 't', expiresAt: '2999-01-01T00:00:00Z' };

  const run = (returnUrl?: string) =>
    TestBed.runInInjectionContext(() =>
      guestGuard(
        {
          queryParamMap: convertToParamMap(returnUrl ? { returnUrl } : {}),
        } as ActivatedRouteSnapshot,
        {} as RouterStateSnapshot,
      ),
    );

  it('shows the sign-in page when signed out', async () => {
    expect(await run('/submissions/42')).toBe(true);
  });

  it('sends a signed-in session home', async () => {
    provider.stored = signedIn;

    expect(String(await run())).toBe('/');
  });

  it('sends a signed-in session to the returnUrl', async () => {
    provider.stored = signedIn;

    expect(String(await run('/submissions/42'))).toBe('/submissions/42');
  });

  it('sends a signed-in session home when the returnUrl leaves the app', async () => {
    provider.stored = signedIn;

    expect(String(await run('https://evil.example/'))).toBe('/');
  });

  it('renews an expired session silently, then leaves the sign-in page', async () => {
    provider.stored = { accessToken: 'old', expiresAt: '2000-01-01T00:00:00Z' };
    provider.refreshed = signedIn;

    expect(String(await run())).toBe('/');
  });
});
