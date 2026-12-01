import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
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

  getCurrentTenant(): Observable<CurrentTenant> {
    return this.http.get<CurrentTenant>(`${this.apiBase}/tenancy/me`);
  }

  /** Creates the organization for a signed-in user without one (D-373). 409 `Tenancy.AlreadyOnboarded` on repeat. */
  onboard(organizationName: string): Observable<CurrentTenant> {
    return this.http.post<CurrentTenant>(`${this.apiBase}/tenancy/onboarding`, {
      organizationName,
    });
  }
}
