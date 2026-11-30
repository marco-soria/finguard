import { InjectionToken } from '@angular/core';

/** Development token issuer: no Entra values. */
export interface DevAuthConfig {
  mode: 'dev';
}

/** Microsoft Entra External ID (ADR-0018). Identifiers, not secrets: the SPA is a public client. */
export interface EntraAuthConfig {
  mode: 'entra';
  /** The FinGuard Web app registration's client id. */
  clientId: string;
  /** `https://<subdomain>.ciamlogin.com/<tenant-id>` */
  authority: string;
  /** `api://<api-client-id>/access_as_user` */
  apiScope: string;
  /** The SPA's registered redirect URI, for example `http://localhost:4200`. */
  redirectUri: string;
}

export interface RuntimeConfig {
  auth: DevAuthConfig | EntraAuthConfig;
}

export const RUNTIME_CONFIG = new InjectionToken<RuntimeConfig>('RUNTIME_CONFIG');

/** The committed file (dev mode). CD writes the production one in #25. */
export const RUNTIME_CONFIG_PATH = '/runtime-config.json';

/** Optional, gitignored local override (Entra testing on http://localhost:4200). Wins when present. */
export const LOCAL_RUNTIME_CONFIG_PATH = '/runtime-config.local.json';

export class RuntimeConfigError extends Error {
  constructor(reason: string) {
    super(`The runtime configuration is invalid: ${reason}`);
    this.name = 'RuntimeConfigError';
  }
}

type Fetch = (input: string, init?: RequestInit) => Promise<Response>;

/** Loads the runtime config before bootstrap (D-376): the local override when served, otherwise the committed file. */
export async function loadRuntimeConfig(
  fetchFn: Fetch = (input, init) => fetch(input, init),
): Promise<RuntimeConfig> {
  const local = await tryFetchJson(fetchFn, LOCAL_RUNTIME_CONFIG_PATH);
  if (local !== undefined) {
    return parseRuntimeConfig(local);
  }
  const committed = await tryFetchJson(fetchFn, RUNTIME_CONFIG_PATH);
  if (committed === undefined) {
    throw new RuntimeConfigError(`${RUNTIME_CONFIG_PATH} could not be loaded.`);
  }
  return parseRuntimeConfig(committed);
}

/** The parsed JSON body, or undefined when the file is absent. Dev servers answer unknown paths with index.html. */
async function tryFetchJson(fetchFn: Fetch, path: string): Promise<unknown> {
  let response: Response;
  try {
    response = await fetchFn(path, { cache: 'no-store' });
  } catch {
    return undefined;
  }
  if (!response.ok || !(response.headers.get('content-type') ?? '').includes('json')) {
    return undefined;
  }
  try {
    return (await response.json()) as unknown;
  } catch {
    throw new RuntimeConfigError(`${path} is not valid JSON.`);
  }
}

export function parseRuntimeConfig(value: unknown): RuntimeConfig {
  const auth = isObject(value) ? value['auth'] : undefined;
  if (!isObject(auth)) {
    throw new RuntimeConfigError('"auth" is missing.');
  }
  if (auth['mode'] === 'dev') {
    return { auth: { mode: 'dev' } };
  }
  if (auth['mode'] !== 'entra') {
    throw new RuntimeConfigError('"auth.mode" must be "dev" or "entra".');
  }
  return {
    auth: {
      mode: 'entra',
      clientId: requiredText(auth, 'clientId'),
      authority: requiredUrl(auth, 'authority'),
      apiScope: requiredText(auth, 'apiScope'),
      redirectUri: requiredUrl(auth, 'redirectUri'),
    },
  };
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function requiredText(auth: Record<string, unknown>, key: string): string {
  const value = auth[key];
  if (typeof value !== 'string' || value.trim() === '') {
    throw new RuntimeConfigError(`"auth.${key}" is required in entra mode.`);
  }
  return value.trim();
}

function requiredUrl(auth: Record<string, unknown>, key: string): string {
  const value = requiredText(auth, key);
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    throw new RuntimeConfigError(`"auth.${key}" must be an absolute URL.`);
  }
  if (url.protocol !== 'https:' && url.hostname !== 'localhost') {
    throw new RuntimeConfigError(`"auth.${key}" must use https (http only for localhost).`);
  }
  return value;
}
