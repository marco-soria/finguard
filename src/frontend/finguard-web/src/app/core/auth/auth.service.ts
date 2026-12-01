import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthProvider, AuthSession, AuthUser, isExpired } from './auth-provider';
import { HOME_URL } from './return-url';

/** The only authentication API for components, guards and interceptors (D-78). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly provider = inject(AuthProvider);
  private readonly router = inject(Router);
  private readonly current = signal<AuthSession | null>(this.provider.restore());

  readonly session = this.current.asReadonly();
  readonly isAuthenticated = computed(() => this.current() !== null);
  readonly mode = this.provider.mode;
  readonly users: readonly AuthUser[] = this.provider.users;

  /** Why the last sign-in could not complete, as a fixed sentence; null when it did. */
  problem(): string | null {
    return this.provider.problem;
  }

  async signIn(user: string, returnUrl: string = HOME_URL): Promise<void> {
    this.current.set(await this.provider.signIn(user, returnUrl));
  }

  /** Keeps the session usable: an expired one is renewed silently or cleared. Returns whether one remains. */
  async ensureSession(): Promise<boolean> {
    const session = this.current();
    if (session === null) {
      return false;
    }
    if (!isExpired(session)) {
      return true;
    }
    const renewed = await this.provider.refresh();
    this.current.set(renewed);
    return renewed !== null;
  }

  signOut(): void {
    this.provider.signOut();
    this.current.set(null);
    void this.router.navigateByUrl('/login');
  }

  accessToken(): string | null {
    return this.current()?.accessToken ?? null;
  }
}
