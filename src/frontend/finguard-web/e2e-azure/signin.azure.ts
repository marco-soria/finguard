import { expect, Response, test } from '@playwright/test';

// Owner-assisted Azure sign-in check (D-410), run by scripts/check-azure-signin.ps1. It never asks for, reads or
// stores the one-time code, and never prints tokens, codes or URLs from the redirect: only field names, the AADSTS
// code and its description, and PASS or FAIL.

const checksOnly = process.env['AZURE_SIGNIN_CHECKS_ONLY'] === '1';
const WAIT_FOR_OWNER_MS = 5 * 60_000;
const GUID = '[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}';
const API_SCOPE = new RegExp(`^api://${GUID}/access_as_user$`, 'i');
// MSAL adds the OpenID Connect scopes to every sign-in request.
const OIDC_SCOPES = new Set(['openid', 'profile', 'offline_access']);
const WHITESPACE_OR_CONTROL = /[\s\p{Cc}]/u;

const report = (step: string, problems: string[]) =>
  console.log(
    problems.length === 0 ? `${step}: PASS` : `${step}: FAIL\n  - ${problems.join('\n  - ')}`,
  );

test('sign-in in Azure', async ({ page, request, baseURL }) => {
  const origin = new URL(baseURL!).origin;

  await test.step('(a) runtime-config.json has clean auth values', async () => {
    const response = await request.get('/runtime-config.json');
    const problems: string[] = [];
    if (!response.ok()) {
      problems.push(`/runtime-config.json answered ${response.status()}`);
    } else {
      const config = (await response.json()) as {
        apiBaseUrl?: unknown;
        auth?: Record<string, unknown>;
      };
      const fields: [string, unknown][] = [
        ['apiBaseUrl', config.apiBaseUrl],
        ...Object.entries(config.auth ?? {}).map(([key, value]): [string, unknown] => [
          `auth.${key}`,
          value,
        ]),
      ];
      for (const [name, value] of fields) {
        if (typeof value === 'string' && WHITESPACE_OR_CONTROL.test(value)) {
          problems.push(`${name} contains whitespace or control characters`);
        }
      }
      if (config.auth?.['mode'] !== 'entra') {
        problems.push('auth.mode is not "entra"');
      }
    }
    report('(a) runtime-config.json', problems);
    expect(problems).toEqual([]);
  });

  // The redirect back can carry ?error= or #error= (and, on success, a code that is never printed).
  let redirectError: { error: string; description: string } | null = null;
  page.on('framenavigated', (frame) => {
    const url = new URL(frame.url());
    if (frame !== page.mainFrame() || url.origin !== origin) {
      return;
    }
    const params = new URLSearchParams(url.hash.slice(1));
    const query = url.searchParams;
    const error = params.get('error') ?? query.get('error');
    if (error) {
      redirectError = {
        error,
        description: params.get('error_description') ?? query.get('error_description') ?? '',
      };
    }
  });
  const meResponses: Response[] = [];
  page.on('response', (response) => {
    if (new URL(response.url()).pathname === '/api/v1/tenancy/me') {
      meResponses.push(response);
    }
  });

  await test.step('(b) the authorize request asks for exactly the Api scope', async () => {
    await page.goto('/login');
    const authorize = page.waitForRequest((r) => {
      const url = new URL(r.url());
      return (
        url.hostname.endsWith('.ciamlogin.com') && url.pathname.endsWith('/oauth2/v2.0/authorize')
      );
    });
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    const url = new URL((await authorize).url());

    const problems: string[] = [];
    const rawScope = /[?&]scope=([^&]*)/.exec(url.search)?.[1] ?? '';
    if (/%0d|%0a|%09/i.test(rawScope)) {
      problems.push('scope contains an encoded CR, LF or tab (%0d, %0a or %09)');
    }
    const scopes = (url.searchParams.get('scope') ?? '').split(' ').filter((s) => s !== '');
    const apiScopes = scopes.filter((s) => !OIDC_SCOPES.has(s));
    if (apiScopes.length !== 1 || !API_SCOPE.test(apiScopes[0])) {
      problems.push(
        'scope must contain exactly one api://<guid>/access_as_user next to openid, profile, offline_access',
      );
    }
    if (scopes.some((s) => WHITESPACE_OR_CONTROL.test(s))) {
      problems.push('a scope value contains whitespace or control characters');
    }
    report('(b) authorize scope', problems);
    expect(problems).toEqual([]);
  });

  if (checksOnly) {
    console.log('Checks only: stopping before the interactive sign-in.');
    return;
  }

  await test.step('(c) the owner signs in in the browser window', async () => {
    console.log(
      'Type your email and the one-time code in the browser window (up to 5 minutes). This check never reads them.',
    );
    await page.waitForURL((url) => url.hostname.endsWith('.ciamlogin.com'));
    await page.waitForURL((url) => url.origin === origin, { timeout: WAIT_FOR_OWNER_MS });
  });

  await test.step('(d) back in FinGuard: history or onboarding, and /me answers', async () => {
    const heading = page.getByRole('heading', {
      name: /^(Submission history|Set up your organization)$/,
    });
    // The Api scales to zero: the first /me can take a while.
    await heading
      .or(page.getByRole('alert'))
      .first()
      .waitFor({ timeout: 90_000 })
      .catch(() => undefined);
    const failure = redirectError as { error: string; description: string } | null;
    if (failure !== null) {
      const code = /AADSTS\d+/.exec(failure.description)?.[0] ?? '(no AADSTS code)';
      report('(d) sign-in redirect', [
        `${failure.error} ${code}: ${failure.description.split(/\r?\n/)[0]}`,
      ]);
      expect(failure).toBeNull();
    }

    const problems: string[] = [];
    if (!(await heading.isVisible())) {
      problems.push('neither the history page nor the onboarding page loaded');
    }
    await expect.poll(() => meResponses.length, { timeout: 90_000 }).toBeGreaterThan(0);
    const me = meResponses[0];
    const status = me.status();
    const code =
      status === 200 ? null : ((await me.json().catch(() => ({}))) as { code?: string }).code;
    if (status !== 200 && code !== 'Tenancy.NotProvisioned') {
      problems.push(`GET /api/v1/tenancy/me answered ${status}${code ? ` ${code}` : ''}`);
    }
    report(`(d) signed in, /me answered ${status}${code ? ` ${code}` : ''}`, problems);
    expect(problems).toEqual([]);
  });
});
