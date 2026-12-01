import { HOME_URL, safeReturnUrl } from './return-url';

describe('safeReturnUrl', () => {
  it.each([
    ['/', '/'],
    ['/submissions/42', '/submissions/42'],
    ['/submissions?page=2', '/submissions?page=2'],
    ['/submissions/42#code=abc', '/submissions/42'],
    ['/onboarding', '/onboarding'],
  ])('keeps the same-app path %s', (value, expected) => {
    expect(safeReturnUrl(value)).toBe(expected);
  });

  it.each([
    ['absolute URL', 'https://evil.example/'],
    ['protocol-relative URL', '//evil.example/x'],
    ['backslash trick', '/\\evil.example'],
    ['javascript URL', 'javascript:alert(1)'],
    ['relative path', 'submissions'],
    ['empty', ''],
    ['the login page (loop)', '/login'],
    ['the login page with a query', '/login?returnUrl=/x'],
    ['not a string', 42],
    ['missing', null],
  ])('falls back to home for %s', (_case, value) => {
    expect(safeReturnUrl(value)).toBe(HOME_URL);
  });
});
