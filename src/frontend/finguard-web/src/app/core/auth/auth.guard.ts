import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Needs a session; an expired one is renewed silently first (Entra), otherwise the user signs in again. */
export const authGuard: CanActivateFn = async () => {
  const router = inject(Router);
  return (await inject(AuthService).ensureSession()) || router.createUrlTree(['/login']);
};
