import {
  LOCAL_RUNTIME_CONFIG_PATH,
  loadRuntimeConfig,
  parseRuntimeConfig,
  RUNTIME_CONFIG_PATH,
  RuntimeConfigError,
} from './runtime-config';
import { renderStartupError } from './startup-error';

const entra = {
  mode: 'entra',
  clientId: '00000000-0000-4000-8000-0000000000b1',
  authority: 'https://example.ciamlogin.com/00000000-0000-4000-8000-0000000000e1',
  apiScope: 'api://00000000-0000-4000-8000-0000000000a1/access_as_user',
  redirectUri: 'http://localhost:4200',
};

function json(body: unknown): Response {
  return new Response(JSON.stringify(body), { headers: { 'content-type': 'application/json' } });
}

// Dev servers answer unknown paths with index.html and 200.
const html = () => new Response('<!doctype html>', { headers: { 'content-type': 'text/html' } });

function serving(files: Record<string, () => Response>) {
  return vi.fn((path: string) =>
    Promise.resolve(files[path]?.() ?? new Response('', { status: 404 })),
  );
}

describe('loadRuntimeConfig', () => {
  it('uses the committed dev config when no local override exists', async () => {
    const fetchFn = serving({
      [LOCAL_RUNTIME_CONFIG_PATH]: html,
      [RUNTIME_CONFIG_PATH]: () => json({ auth: { mode: 'dev' } }),
    });

    expect(await loadRuntimeConfig(fetchFn)).toEqual({ apiBaseUrl: '', auth: { mode: 'dev' } });
  });

  it('prefers the local override when it is served', async () => {
    const fetchFn = serving({
      [LOCAL_RUNTIME_CONFIG_PATH]: () => json({ auth: entra }),
      [RUNTIME_CONFIG_PATH]: () => json({ auth: { mode: 'dev' } }),
    });

    expect(await loadRuntimeConfig(fetchFn)).toEqual({ apiBaseUrl: '', auth: entra });
    expect(fetchFn).not.toHaveBeenCalledWith(RUNTIME_CONFIG_PATH, expect.anything());
  });

  it('never requests the local override in a production build', async () => {
    const fetchFn = serving({
      [LOCAL_RUNTIME_CONFIG_PATH]: () => json({ auth: entra }),
      [RUNTIME_CONFIG_PATH]: () => json({ auth: { mode: 'dev' } }),
    });

    expect(await loadRuntimeConfig(fetchFn, false)).toEqual({
      apiBaseUrl: '',
      auth: { mode: 'dev' },
    });
    expect(fetchFn).not.toHaveBeenCalledWith(LOCAL_RUNTIME_CONFIG_PATH, expect.anything());
  });

  it('fails clearly when the committed file is missing', async () => {
    await expect(loadRuntimeConfig(serving({}))).rejects.toThrow(RuntimeConfigError);
  });

  it('fails clearly when a served file is not JSON', async () => {
    const fetchFn = serving({
      [RUNTIME_CONFIG_PATH]: () =>
        new Response('{ nope', { headers: { 'content-type': 'application/json' } }),
    });

    await expect(loadRuntimeConfig(fetchFn)).rejects.toThrow('is not valid JSON');
  });
});

describe('parseRuntimeConfig', () => {
  it.each([
    [null, '"auth" is missing'],
    [{ auth: { mode: 'magic' } }, '"auth.mode"'],
    [{ auth: { ...entra, clientId: ' ' } }, '"auth.clientId" is required'],
    [{ auth: { ...entra, apiScope: undefined } }, '"auth.apiScope" is required'],
    [{ auth: { ...entra, authority: 'not-a-url' } }, '"auth.authority" must be an absolute URL'],
    [{ auth: { ...entra, redirectUri: 'http://finguard.example' } }, 'must use https'],
    [
      { apiBaseUrl: 'http://api.finguard.example', auth: entra },
      '"apiBaseUrl" must be an https origin',
    ],
    [
      { apiBaseUrl: 'https://api.finguard.example/api', auth: entra },
      '"apiBaseUrl" must be an https origin',
    ],
    [
      { apiBaseUrl: 'https://user@api.finguard.example', auth: entra },
      '"apiBaseUrl" must be an https origin',
    ],
    [{ apiBaseUrl: '/api', auth: entra }, '"apiBaseUrl" must be an absolute URL'],
    [{ apiBaseUrl: 42, auth: entra }, '"apiBaseUrl" must be a string'],
  ])('rejects %j', (value, reason) => {
    expect(() => parseRuntimeConfig(value)).toThrow(reason);
  });

  it.each([
    ['clientId', `${entra.clientId}\r\n`],
    ['clientId', ` ${entra.clientId}`],
    ['authority', `${entra.authority}\n`],
    ['apiScope', 'api://00000000-0000-4000-8000-0000000000a1\r\n/access_as_user'],
    ['apiScope', `${entra.apiScope}\t`],
    ['apiScope', `${entra.apiScope}\u0000`],
  ])(
    'rejects auth.%s with whitespace or control characters, naming only the field',
    (key, value) => {
      const parse = () => parseRuntimeConfig({ auth: { ...entra, [key]: value } });

      expect(parse).toThrow(`"auth.${key}" must not contain whitespace or control characters.`);
      expect(parse).not.toThrow(value);
    },
  );

  it('keeps only the dev mode for a dev config', () => {
    expect(parseRuntimeConfig({ auth: { mode: 'dev', clientId: 'ignored' } })).toEqual({
      apiBaseUrl: '',
      auth: { mode: 'dev' },
    });
  });
});

describe('parseRuntimeConfig apiBaseUrl and redirectUri', () => {
  it('keeps an https Api origin and drops a trailing slash', () => {
    const config = parseRuntimeConfig({ apiBaseUrl: 'https://api.finguard.example/', auth: entra });

    expect(config.apiBaseUrl).toBe('https://api.finguard.example');
  });

  it('defaults redirectUri to the page origin when the file omits it (D-397)', () => {
    const config = parseRuntimeConfig(
      { auth: { ...entra, redirectUri: undefined } },
      'https://finguard.example',
    );

    expect(config.auth).toEqual({ ...entra, redirectUri: 'https://finguard.example' });
  });
});

describe('renderStartupError', () => {
  it('replaces the page with an alert naming the configuration problem', () => {
    document.body.innerHTML = '<app-root></app-root>';

    renderStartupError(document, new RuntimeConfigError('"auth" is missing.'));

    const alert = document.querySelector('[role="alert"]');
    expect(alert?.querySelector('h1')?.textContent).toBe('FinGuard cannot start');
    expect(alert?.textContent).toContain('"auth" is missing.');
    expect(document.querySelector('app-root')).toBeNull();
  });

  it('shows a generic sentence for other errors', () => {
    renderStartupError(document, new Error('internal detail'));

    expect(document.body.textContent).not.toContain('internal detail');
    expect(document.body.textContent).toContain('unexpected error');
  });
});
