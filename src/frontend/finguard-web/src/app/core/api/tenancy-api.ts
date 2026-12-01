import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, dematerialize, materialize, Observable, shareReplay, throwError } from 'rxjs';
import { AuthSession } from '../auth/auth-provider';
import { AuthService } from '../auth/auth.service';
import { ApiError } from '../http/api-error';
import { API_BASE } from './api-base';

/** The API's code for a signed-in user without an organization (D-374): the SPA routes to onboarding. */
export const NOT_PROVISIONED = 'Tenancy.NotProvisioned';

/** The API's code for a repeated onboarding; the SPA treats it as success. */
export const ALREADY_ONBOARDED = 'Tenancy.AlreadyOnboarded';

export interface CurrentTenant {
  tenantId: string;
  tenantName: string;
}

@Injectable({ providedIn: 'root' })
export class TenancyApi {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(API_BASE);
  private readonly auth = inject(AuthService);
  private cached: { session: AuthSession | null; tenant: Observable<CurrentTenant> } | null = null;

  getCurrentTenant(): Observable<CurrentTenant> {
    return this.http.get<CurrentTenant>(`${this.apiBase}/tenancy/me`);
  }

  /**
   * The signed-in user's organization, fetched once per session and shared by `provisionedGuard` and the toolbar.
   * Keyed by the session, so a sign-out or another account in this tab fetches again (a silent renewal does too).
   * `Tenancy.NotProvisioned` is cached like a success; any other error is not, so the next caller tries again.
   */
  currentTenant(): Observable<CurrentTenant> {
    const session = this.auth.session();
    if (this.cached?.session !== session) {
      const entry = {
        session,
        tenant: this.getCurrentTenant().pipe(
          catchError((error: unknown) => {
            if (
              !(error instanceof ApiError && error.code === NOT_PROVISIONED) &&
              this.cached === entry
            ) {
              this.cached = null;
            }
            return throwError(() => error);
          }),
          materialize(),
          shareReplay(1),
          dematerialize(),
        ),
      };
      this.cached = entry;
    }
    return this.cached.tenant;
  }

  /** Forgets the cached organization, for example after onboarding, so the next caller fetches it again. */
  clearCurrentTenant(): void {
    this.cached = null;
  }

  /** Creates the organization for a signed-in user without one (D-373). 409 `Tenancy.AlreadyOnboarded` on repeat. */
  onboard(organizationName: string): Observable<CurrentTenant> {
    return this.http.post<CurrentTenant>(`${this.apiBase}/tenancy/onboarding`, {
      organizationName,
    });
  }
}
