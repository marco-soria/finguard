import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButton, MatIconButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatToolbar } from '@angular/material/toolbar';
import { MatTooltip } from '@angular/material/tooltip';
import {
  NavigationCancel,
  NavigationEnd,
  NavigationError,
  NavigationSkipped,
  NavigationStart,
  Router,
  RouterLink,
  RouterOutlet,
} from '@angular/router';
import { catchError, filter, map, Observable, of, startWith, switchMap } from 'rxjs';
import { NOT_PROVISIONED, TenancyApi } from './core/api/tenancy-api';
import { ApiError } from './core/http/api-error';
import { AuthService } from './core/auth/auth.service';
import { ThemeService } from './core/theme/theme.service';
import { SiteFooter } from './shared/site-footer/site-footer';

type TenantState = { status: 'idle' | 'loading' | 'error' } | { status: 'loaded'; name: string };

@Component({
  selector: 'app-root',
  imports: [
    RouterLink,
    RouterOutlet,
    MatButton,
    MatIcon,
    MatIconButton,
    MatProgressBar,
    MatToolbar,
    MatTooltip,
    SiteFooter,
  ],
  templateUrl: './app.html',
  styleUrl: './app.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  private readonly tenancy = inject(TenancyApi);
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);

  /**
   * True while a navigation resolves, for example while `provisionedGuard` waits for `/me`: in Azure the Api scales to
   * zero, so the first call can take several seconds.
   */
  protected readonly navigating = toSignal(
    inject(Router).events.pipe(
      filter(
        (e) =>
          e instanceof NavigationStart ||
          e instanceof NavigationEnd ||
          e instanceof NavigationCancel ||
          e instanceof NavigationError ||
          e instanceof NavigationSkipped,
      ),
      map((e) => e instanceof NavigationStart),
    ),
    { initialValue: false },
  );

  /** Reloads the tenant on every sign-in; a 401 signs out through the interceptor and resets it. */
  protected readonly tenant = toSignal(
    toObservable(this.auth.isAuthenticated).pipe(
      switchMap((signedIn) => (signedIn ? this.loadTenant() : of<TenantState>({ status: 'idle' }))),
    ),
    { initialValue: { status: 'idle' } as TenantState },
  );

  protected readonly themeLabel = computed(() =>
    this.theme.effective() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme',
  );

  protected signOut(): void {
    this.auth.signOut();
  }

  private loadTenant(): Observable<TenantState> {
    return this.tenancy.currentTenant().pipe(
      map((t): TenantState => ({ status: 'loaded', name: t.tenantName })),
      // No organization yet: the interceptor routes to onboarding, so the toolbar shows nothing.
      catchError((error: unknown) =>
        of<TenantState>({
          status: error instanceof ApiError && error.code === NOT_PROVISIONED ? 'idle' : 'error',
        }),
      ),
      startWith<TenantState>({ status: 'loading' }),
    );
  }
}
