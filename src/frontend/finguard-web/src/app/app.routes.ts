import { Routes } from '@angular/router';
import { authGuard, guestGuard, provisionedGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/login/login'),
  },
  {
    path: 'onboarding',
    canActivate: [authGuard],
    loadComponent: () => import('./features/onboarding/onboarding'),
  },
  {
    path: '',
    canActivate: [provisionedGuard],
    loadComponent: () => import('./features/submissions/submissions-page'),
  },
  {
    path: 'submissions/:id',
    canActivate: [provisionedGuard],
    loadComponent: () => import('./features/submissions/submission-detail'),
  },
  // Unknown URLs land on the guarded submissions route, so they need a session too.
  { path: '**', redirectTo: '' },
];
