import { inject } from '@angular/core';
import { CanActivateFn, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { NOT_PROVISIONED, TenancyApi } from '../api/tenancy-api';
import { ApiError } from '../http/api-error';
import { AuthService } from './auth.service';
import { HOME_URL, safeReturnUrl } from './return-url';

/**
 * Needs a session; an expired one is renewed silently first (Entra), otherwise the user signs in again and comes back
 * to the page they asked for (D-390).
 */
export const authGuard: CanActivateFn = (_route, state) => requireSession(state);

/** Injects synchronously (before any await), so callers can await it inside their own guard. */
async function requireSession(state: RouterStateSnapshot | undefined): Promise<true | UrlTree> {
  const router = inject(Router);
  if (await inject(AuthService).ensureSession()) {
    return true;
  }
  const returnUrl = safeReturnUrl(state?.url);
  return router.createUrlTree(
    ['/login'],
    returnUrl === HOME_URL ? {} : { queryParams: { returnUrl } },
  );
}

/**
 * `authGuard`, then the organization: a user without one goes to `/onboarding` before the page renders, so a new user
 * never sees the history page flash first. Other errors let the page through; it shows its own error state.
 */
export const provisionedGuard: CanActivateFn = async (_route, state) => {
  const router = inject(Router);
  const tenancy = inject(TenancyApi);
  const signedIn = await requireSession(state);
  if (signedIn !== true) {
    return signedIn;
  }
  try {
    await firstValueFrom(tenancy.currentTenant());
    return true;
  } catch (error: unknown) {
    return error instanceof ApiError && error.code === NOT_PROVISIONED
      ? router.parseUrl('/onboarding')
      : true;
  }
};

/** `/login` never renders for a signed-in session: it goes to the return URL, or home (D-390). */
export const guestGuard: CanActivateFn = async (route) => {
  const router = inject(Router);
  if (!(await inject(AuthService).ensureSession())) {
    return true;
  }
  return router.parseUrl(safeReturnUrl(route.queryParamMap.get('returnUrl')));
};
