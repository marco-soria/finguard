import { AuthMode, AuthProvider, AuthSession, AuthUser } from './auth-provider';

/** Test double for specs: an in-memory provider. Not registered by the app. */
export class FakeAuthProvider extends AuthProvider {
  mode: AuthMode = 'dev';

  readonly users: readonly AuthUser[] = [
    { id: 'alice', label: 'Alice' },
    { id: 'bob', label: 'Bob' },
  ];

  stored: AuthSession | null = null;
  failWith: unknown = null;
  signOutCalls = 0;

  async signIn(user: string): Promise<AuthSession> {
    if (this.failWith !== null) {
      throw this.failWith;
    }
    this.stored = { accessToken: `token-${user}`, expiresAt: '2999-01-01T00:00:00Z' };
    return this.stored;
  }

  refreshed: AuthSession | null = null;

  restore(): AuthSession | null {
    return this.stored;
  }

  override refresh(): Promise<AuthSession | null> {
    this.stored = this.refreshed;
    return Promise.resolve(this.refreshed);
  }

  signOut(): void {
    this.signOutCalls++;
    this.stored = null;
  }
}
