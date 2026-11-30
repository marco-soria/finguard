import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  provideRouter,
  RouterStateSnapshot,
  UrlTree,
} from '@angular/router';
import { AuthProvider } from './auth-provider';
import { authGuard } from './auth.guard';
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
