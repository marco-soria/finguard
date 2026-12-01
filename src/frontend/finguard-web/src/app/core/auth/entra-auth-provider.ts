import { DOCUMENT, inject, Injectable, InjectionToken, Provider } from '@angular/core';
import {
  AccountInfo,
  AuthenticationResult,
  BrowserCacheLocation,
  IPublicClientApplication,
  PublicClientApplication,
} from '@azure/msal-browser';
import { EntraAuthConfig } from '../config/runtime-config';
import { AuthProvider, AuthSession, AuthUser, isExpired } from './auth-provider';
import { safeReturnUrl } from './return-url';

/** The MSAL instance; a token so specs can pass a fake. Only this file imports MSAL. */
export const MSAL_INSTANCE = new InjectionToken<IPublicClientApplication>('MSAL_INSTANCE');

export const ENTRA_CONFIG = new InjectionToken<EntraAuthConfig>('ENTRA_CONFIG');

export const STORAGE_BLOCKED_PROBLEM =
  'Sign-in needs browser storage for this site. Allow it, or leave private browsing, and try again.';

export const SIGN_IN_FAILED_PROBLEM = 'Sign-in did not complete. Try again.';

/**
 * Entra External ID through `@azure/msal-browser` directly (D-376): redirect flow with PKCE, cache in
 * `sessionStorage` (R-22). Guards and the bearer interceptor stay ours; tokens are never logged.
 */
@Injectable()
export class EntraAuthProvider extends AuthProvider {
  private readonly msal = inject(MSAL_INSTANCE);
  private readonly config = inject(ENTRA_CONFIG);
  private readonly document = inject(DOCUMENT);
  private session: AuthSession | null = null;

  readonly mode = 'entra' as const;
  readonly users: readonly AuthUser[] = [];

  /**
   * Completes a returning sign-in redirect, or picks up a cached account silently. After a redirect, the address bar
   * becomes the validated return URL (D-390): the router's first navigation, which runs after this initializer, goes
   * there, and a reload cannot replay the `#code` fragment. MSAL's own navigation back is turned off.
   */
  override async initialize(): Promise<void> {
    try {
      await this.msal.initialize();
    } catch {
      // MSAL cannot run without sessionStorage (blocked cookies/storage, some private modes).
      this.problem = STORAGE_BLOCKED_PROBLEM;
      return;
    }

    let result: AuthenticationResult | null;
    try {
      result = await this.msal.handleRedirectPromise({ navigateToLoginRequestUrl: false });
    } catch {
      this.problem = SIGN_IN_FAILED_PROBLEM;
      this.replaceUrl('/login');
      return;
    }
    if (result !== null) {
      this.replaceUrl(safeReturnUrl(result.state));
    }

    const account =
      result?.account ?? this.msal.getActiveAccount() ?? this.msal.getAllAccounts()[0] ?? null;
    if (account === null) {
      return;
    }
    this.msal.setActiveAccount(account);
    this.session = result?.accessToken ? toSession(result) : await this.silent(account);
  }

  async signIn(_user: string, returnUrl: string): Promise<AuthSession> {
    this.problem = null;
    await this.msal.loginRedirect({
      scopes: [this.config.apiScope],
      redirectUri: this.config.redirectUri,
      // Comes back in the redirect result; validated again there, because the URL is user-controlled.
      state: safeReturnUrl(returnUrl),
    });
    // The browser is leaving for the Entra sign-in page.
    return new Promise<AuthSession>(() => undefined);
  }

  restore(): AuthSession | null {
    return this.session !== null && !isExpired(this.session) ? this.session : null;
  }

  override async refresh(): Promise<AuthSession | null> {
    const account = this.msal.getActiveAccount();
    this.session = account === null ? null : await this.silent(account);
    return this.session;
  }

  signOut(): void {
    const account = this.msal.getActiveAccount();
    this.session = null;
    void this.msal.logoutRedirect({ account, postLogoutRedirectUri: this.config.redirectUri });
  }

  /** Swaps the address bar for a same-app path without a navigation or a history entry. */
  private replaceUrl(path: string): void {
    this.document.defaultView?.history.replaceState(null, '', path);
  }

  /** A token from the cache or a hidden refresh; null when the user has to sign in again. */
  private async silent(account: AccountInfo): Promise<AuthSession | null> {
    try {
      return toSession(
        await this.msal.acquireTokenSilent({ scopes: [this.config.apiScope], account }),
      );
    } catch {
      return null;
    }
  }
}

function toSession(result: AuthenticationResult): AuthSession | null {
  if (!result.accessToken || result.expiresOn === null) {
    return null;
  }
  return { accessToken: result.accessToken, expiresAt: result.expiresOn.toISOString() };
}

/** Providers for Entra mode; loaded with a dynamic import so dev mode never downloads MSAL. */
export function provideEntraAuth(config: EntraAuthConfig): Provider[] {
  return [
    { provide: ENTRA_CONFIG, useValue: config },
    {
      provide: MSAL_INSTANCE,
      useFactory: () =>
        new PublicClientApplication({
          auth: {
            clientId: config.clientId,
            authority: config.authority,
            // ciamlogin.com is not a default Microsoft authority host.
            knownAuthorities: [new URL(config.authority).host],
            redirectUri: config.redirectUri,
            postLogoutRedirectUri: config.redirectUri,
          },
          cache: { cacheLocation: BrowserCacheLocation.SessionStorage },
        }),
    },
    { provide: AuthProvider, useClass: EntraAuthProvider },
  ];
}
