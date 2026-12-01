/** A signed-in session. The token is never logged, displayed or put in a URL. */
export interface AuthSession {
  accessToken: string;
  expiresAt: string;
}

/** A user the development sign-in page offers. */
export interface AuthUser {
  id: string;
  label: string;
}

/** `dev`: the development token issuer (ADR-0008). `entra`: Microsoft Entra External ID (ADR-0018). */
export type AuthMode = 'dev' | 'entra';

/**
 * Where sessions come from (D-78, D-376). Only `AuthService` depends on it; components and interceptors never do.
 * `DevAuthProvider` for development, `EntraAuthProvider` (MSAL) for Entra External ID, chosen by the runtime config.
 */
export abstract class AuthProvider {
  abstract readonly mode: AuthMode;

  /** Development users to choose from; empty in Entra mode, which has one "Sign in" button. */
  abstract readonly users: readonly AuthUser[];

  /** A fixed sentence when sign-in could not complete (for example blocked storage), or null. */
  problem: string | null = null;

  /** Runs once before the app starts (an app initializer): Entra completes a sign-in redirect here. */
  initialize(): Promise<void> {
    return Promise.resolve();
  }

  /**
   * Dev: returns the session. Entra: redirects to the sign-in page, so the promise never settles, and comes back to
   * `returnUrl` (a path `safeReturnUrl` already validated).
   */
  abstract signIn(user: string, returnUrl: string): Promise<AuthSession>;

  /** The stored session, or null when there is none or it has expired. */
  abstract restore(): AuthSession | null;

  /** A fresh session after expiry without user interaction, or null when the user must sign in again. */
  refresh(): Promise<AuthSession | null> {
    return Promise.resolve(this.restore());
  }

  abstract signOut(): void;
}

/** True when the session's expiry is in the past (or unreadable). */
export function isExpired(session: AuthSession, now = Date.now()): boolean {
  return !(Date.parse(session.expiresAt) > now);
}
