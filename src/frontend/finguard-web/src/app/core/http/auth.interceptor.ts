import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { injectApiOrigin } from '../api/api-base';
import { NOT_PROVISIONED } from '../api/tenancy-api';
import { AuthService } from '../auth/auth.service';
import { ApiError } from './api-error';

/**
 * Adds the bearer token only to calls under the Api origin's `/api/` (relative `/api/` in dev, D-394); every other
 * origin, Entra's included, never gets it. A 401 from `/api/` signs out,
 * because development tokens die when the Api restarts (R-18). `Tenancy.NotProvisioned` (a signed-in user without an
 * organization, D-374) routes to onboarding. Registered before `problemDetailsInterceptor`, so it sees the mapped
 * `ApiError` on the way back.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(`${injectApiOrigin()}/api/`)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.accessToken();
  const request = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;
  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof ApiError && error.status === 401) {
        auth.signOut();
      } else if (
        error instanceof ApiError &&
        error.code === NOT_PROVISIONED &&
        !router.url.startsWith('/onboarding')
      ) {
        void router.navigateByUrl('/onboarding');
      }
      return throwError(() => error);
    }),
  );
};
