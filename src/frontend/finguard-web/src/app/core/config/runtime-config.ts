import { InjectionToken, isDevMode } from '@angular/core';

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
  /** A registered redirect URI. Optional in the file: defaults to the page origin, so every host works (D-397). */
  redirectUri: string;
}

export interface RuntimeConfig {
  /** The Api origin (`https://...`, no path); empty means same origin through the dev proxy (D-394). */
  apiBaseUrl: string;
  auth: DevAuthConfig | EntraAuthConfig;
}

export const RUNTIME_CONFIG = new InjectionToken<RuntimeConfig>('RUNTIME_CONFIG');

/** The committed file (dev mode). CD writes the production one (D-394). */
export const RUNTIME_CONFIG_PATH = '/runtime-config.json';

/**
 * Optional, gitignored local override (Entra testing on http://localhost:4200). Wins when present. Requested only by
 * development builds, so production never asks for it (no 404 in the console).
 */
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
  devMode: boolean = isDevMode(),
): Promise<RuntimeConfig> {
  const local = devMode ? await tryFetchJson(fetchFn, LOCAL_RUNTIME_CONFIG_PATH) : undefined;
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

/** `pageOrigin` is the default `redirectUri` in entra mode (D-397). */
export function parseRuntimeConfig(
  value: unknown,
  pageOrigin: string = globalThis.location.origin,
): RuntimeConfig {
  const auth = isObject(value) ? value['auth'] : undefined;
  if (!isObject(auth)) {
    throw new RuntimeConfigError('"auth" is missing.');
  }
  const apiBaseUrl = optionalOrigin(value as Record<string, unknown>, 'apiBaseUrl');
  if (auth['mode'] === 'dev') {
    return { apiBaseUrl, auth: { mode: 'dev' } };
  }
  if (auth['mode'] !== 'entra') {
    throw new RuntimeConfigError('"auth.mode" must be "dev" or "entra".');
  }
  return {
    apiBaseUrl,
    auth: {
      mode: 'entra',
      clientId: requiredText(auth, 'clientId'),
      authority: requiredUrl(auth, 'authority'),
      apiScope: requiredText(auth, 'apiScope'),
      redirectUri: isBlank(auth['redirectUri']) ? pageOrigin : requiredUrl(auth, 'redirectUri'),
    },
  };
}

function isBlank(value: unknown): boolean {
  return (
    value === undefined || value === null || (typeof value === 'string' && value.trim() === '')
  );
}

/** Empty when absent; otherwise exactly an `https://` origin, so the token never reaches a path-prefixed lookalike. */
function optionalOrigin(config: Record<string, unknown>, key: string): string {
  const value = config[key];
  if (isBlank(value)) {
    return '';
  }
  if (typeof value !== 'string') {
    throw new RuntimeConfigError(`"${key}" must be a string.`);
  }
  let url: URL;
  try {
    url = new URL(value.trim());
  } catch {
    throw new RuntimeConfigError(`"${key}" must be an absolute URL.`);
  }
  if (url.protocol !== 'https:' || url.origin !== value.trim().replace(/\/$/, '')) {
    throw new RuntimeConfigError(
      `"${key}" must be an https origin with no path, for example https://api.example.com.`,
    );
  }
  return url.origin;
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function requiredText(auth: Record<string, unknown>, key: string): string {
  const value = auth[key];
  if (typeof value !== 'string' || value.trim() === '') {
    throw new RuntimeConfigError(`"auth.${key}" is required in entra mode.`);
  }
  // A pasted trailing CR+LF once reached Entra inside the scope (AADSTS500011). The message names the field only.
  if (/[\s\p{Cc}]/u.test(value)) {
    throw new RuntimeConfigError(`"auth.${key}" must not contain whitespace or control characters.`);
  }
  return value;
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
