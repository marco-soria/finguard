import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { HOME_URL, safeReturnUrl } from './return-url';

/**
 * Needs a session; an expired one is renewed silently first (Entra), otherwise the user signs in again and comes back
 * to the page they asked for (D-390).
 */
export const authGuard: CanActivateFn = async (_route, state) => {
  const router = inject(Router);
  if (await inject(AuthService).ensureSession()) {
    return true;
  }
  const returnUrl = safeReturnUrl(state?.url);
  return router.createUrlTree(
    ['/login'],
    returnUrl === HOME_URL ? {} : { queryParams: { returnUrl } },
  );
};

/** `/login` never renders for a signed-in session: it goes to the return URL, or home (D-390). */
export const guestGuard: CanActivateFn = async (route) => {
  const router = inject(Router);
  if (!(await inject(AuthService).ensureSession())) {
    return true;
  }
  return router.parseUrl(safeReturnUrl(route.queryParamMap.get('returnUrl')));
};
