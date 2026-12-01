import { TestBed } from '@angular/core/testing';
import { AccountInfo, AuthenticationResult, IPublicClientApplication } from '@azure/msal-browser';
import { EntraAuthConfig } from '../config/runtime-config';
import {
  ENTRA_CONFIG,
  EntraAuthProvider,
  MSAL_INSTANCE,
  SIGN_IN_FAILED_PROBLEM,
  STORAGE_BLOCKED_PROBLEM,
} from './entra-auth-provider';

const config: EntraAuthConfig = {
  mode: 'entra',
  clientId: 'web-client',
  authority: 'https://example.ciamlogin.com/tenant',
  apiScope: 'api://api-client/access_as_user',
  redirectUri: 'http://localhost:4200',
};

const account = { homeAccountId: 'home', username: 'someone' } as AccountInfo;

function result(accessToken: string, expiresOn: Date | null): AuthenticationResult {
  return { accessToken, expiresOn, account } as AuthenticationResult;
}

const future = () => new Date(Date.now() + 3_600_000);

/** The MSAL calls the provider uses, as spies. */
function fakeMsal() {
  let active: AccountInfo | null = null;
  return {
    initialize: vi.fn(() => Promise.resolve()),
    handleRedirectPromise: vi.fn(() => Promise.resolve<AuthenticationResult | null>(null)),
    getAllAccounts: vi.fn((): AccountInfo[] => []),
    getActiveAccount: vi.fn(() => active),
    setActiveAccount: vi.fn((a: AccountInfo | null) => {
      active = a;
    }),
    acquireTokenSilent: vi.fn(() => Promise.resolve(result('silent-token', future()))),
    loginRedirect: vi.fn(() => Promise.resolve()),
    logoutRedirect: vi.fn(() => Promise.resolve()),
  };
}

describe('EntraAuthProvider', () => {
  let msal: ReturnType<typeof fakeMsal>;

  function create(): EntraAuthProvider {
    TestBed.configureTestingModule({
      providers: [
        EntraAuthProvider,
        { provide: MSAL_INSTANCE, useValue: msal as unknown as IPublicClientApplication },
        { provide: ENTRA_CONFIG, useValue: config },
      ],
    });
    return TestBed.inject(EntraAuthProvider);
  }

  beforeEach(() => {
    msal = fakeMsal();
    history.replaceState(null, '', '/login');
  });

  const addressBar = () => `${location.pathname}${location.search}${location.hash}`;

  it('offers no development users and reports entra mode', () => {
    const provider = create();

    expect(provider.mode).toBe('entra');
    expect(provider.users).toEqual([]);
  });

  it('starts the redirect sign-in with the API scope', () => {
    const provider = create();

    void provider.signIn('', '/submissions/42');

    expect(msal.loginRedirect).toHaveBeenCalledWith({
      scopes: ['api://api-client/access_as_user'],
      redirectUri: 'http://localhost:4200',
      state: '/submissions/42',
    });
  });

  it('lets the router decide where a redirect lands, not MSAL', async () => {
    const provider = create();

    await provider.initialize();

    expect(msal.handleRedirectPromise).toHaveBeenCalledWith({ navigateToLoginRequestUrl: false });
  });

  it('replaces the #code address with the returnUrl after a redirect', async () => {
    history.replaceState(null, '', '/#code=abc&state=xyz');
    msal.handleRedirectPromise.mockResolvedValue({
      ...result('redirect-token', future()),
      state: '/submissions/42',
    });
    const provider = create();

    await provider.initialize();

    expect(addressBar()).toBe('/submissions/42');
  });

  it.each([
    ['no state', undefined],
    ['an absolute URL', 'https://evil.example/'],
    ['the login page', '/login'],
  ])('replaces the #code address with home for %s', async (_case, state) => {
    history.replaceState(null, '', '/#code=abc');
    msal.handleRedirectPromise.mockResolvedValue({ ...result('redirect-token', future()), state });
    const provider = create();

    await provider.initialize();

    expect(addressBar()).toBe('/');
  });

  it('leaves the address alone when there was no redirect', async () => {
    history.replaceState(null, '', '/submissions/7');
    msal.getAllAccounts.mockReturnValue([account]);
    const provider = create();

    await provider.initialize();

    expect(addressBar()).toBe('/submissions/7');
  });

  it('completes a returning redirect into a session', async () => {
    const expiresOn = future();
    msal.handleRedirectPromise.mockResolvedValue(result('redirect-token', expiresOn));
    const provider = create();

    await provider.initialize();

    expect(provider.restore()).toEqual({
      accessToken: 'redirect-token',
      expiresAt: expiresOn.toISOString(),
    });
    expect(msal.setActiveAccount).toHaveBeenCalledWith(account);
    expect(msal.acquireTokenSilent).not.toHaveBeenCalled();
  });

  it('gets a token silently for a cached account', async () => {
    msal.getAllAccounts.mockReturnValue([account]);
    const provider = create();

    await provider.initialize();

    expect(provider.restore()?.accessToken).toBe('silent-token');
    expect(msal.acquireTokenSilent).toHaveBeenCalledWith({ scopes: [config.apiScope], account });
  });

  it('stays signed out when the silent token needs interaction', async () => {
    msal.getAllAccounts.mockReturnValue([account]);
    msal.acquireTokenSilent.mockRejectedValue(new Error('interaction_required'));
    const provider = create();

    await provider.initialize();

    expect(provider.restore()).toBeNull();
    expect(provider.problem).toBeNull();
  });

  it('stays signed out without an account', async () => {
    const provider = create();

    await provider.initialize();

    expect(provider.restore()).toBeNull();
  });

  it('treats an expired token as no session and renews it silently', async () => {
    msal.handleRedirectPromise.mockResolvedValue(
      result('expired-token', new Date(Date.now() - 1000)),
    );
    const provider = create();
    await provider.initialize();

    expect(provider.restore()).toBeNull();
    const renewed = await provider.refresh();

    expect(renewed?.accessToken).toBe('silent-token');
    expect(provider.restore()?.accessToken).toBe('silent-token');
  });

  it('reports blocked storage with a fixed sentence', async () => {
    msal.initialize.mockRejectedValue(new DOMException('denied', 'SecurityError'));
    const provider = create();

    await provider.initialize();

    expect(provider.problem).toBe(STORAGE_BLOCKED_PROBLEM);
    expect(provider.restore()).toBeNull();
    expect(msal.handleRedirectPromise).not.toHaveBeenCalled();
  });

  it('reports a failed redirect with a fixed sentence', async () => {
    msal.handleRedirectPromise.mockRejectedValue(new Error('user_cancelled: secret detail'));
    history.replaceState(null, '', '/#error=access_denied');
    const provider = create();

    await provider.initialize();

    expect(provider.problem).toBe(SIGN_IN_FAILED_PROBLEM);
    expect(addressBar()).toBe('/login');
  });

  it('signs out with a logout redirect back to the app', async () => {
    msal.handleRedirectPromise.mockResolvedValue(result('redirect-token', future()));
    const provider = create();
    await provider.initialize();

    provider.signOut();

    expect(provider.restore()).toBeNull();
    expect(msal.logoutRedirect).toHaveBeenCalledWith({
      account,
      postLogoutRedirectUri: 'http://localhost:4200',
    });
  });
});
