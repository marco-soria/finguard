/** Where a signed-in user goes when there is no valid return URL. */
export const HOME_URL = '/';

const LOGIN_PATH = '/login';

// Any origin works: parsing a relative path against it shows whether the value would leave the app.
const APP_ORIGIN = 'http://finguard.invalid';

/**
 * A same-app relative path to go to after sign-in (D-390), or `/`. Rejects absolute and protocol-relative URLs,
 * backslash tricks, anything that resolves to another origin, and `/login` itself (no loop). Drops the fragment.
 */
export function safeReturnUrl(value: unknown): string {
  if (
    typeof value !== 'string' ||
    !value.startsWith('/') ||
    value.startsWith('//') ||
    value.includes('\\')
  ) {
    return HOME_URL;
  }
  let url: URL;
  try {
    url = new URL(value, APP_ORIGIN);
  } catch {
    return HOME_URL;
  }
  if (
    url.origin !== APP_ORIGIN ||
    url.pathname === LOGIN_PATH ||
    url.pathname.startsWith(`${LOGIN_PATH}/`)
  ) {
    return HOME_URL;
  }
  return `${url.pathname}${url.search}`;
}
