import { expect, signInAs, test } from './support';

// D-333, D-334: the FG favicon set is served and the monogram shows in the toolbar.
test('the favicon set is served with the right content types', async ({ request }) => {
  for (const [path, type] of [
    ['/favicon.svg', /^image\/svg\+xml/],
    ['/favicon.ico', /^image\/(x-icon|vnd\.microsoft\.icon)/],
    ['/apple-touch-icon.png', /^image\/png/],
  ] as const) {
    const response = await request.get(path);
    expect(response.status(), path).toBe(200);
    expect(response.headers()['content-type'], path).toMatch(type);
  }
});

test('the toolbar monogram is a home link reachable with the keyboard', async ({ page }) => {
  await signInAs(page, 'Alice');

  const brand = page.getByRole('link', { name: 'FinGuard home' });
  await expect(brand).toBeVisible();
  await expect(brand).toHaveAttribute('href', '/');

  // The theme button is the next control, so Shift+Tab lands on the monogram with keyboard focus.
  await page.getByRole('button', { name: /^Switch to (dark|light) theme$/ }).focus();
  await page.keyboard.press('Shift+Tab');
  await expect(brand).toBeFocused();
  await expect(brand).toHaveCSS('outline-style', 'solid');
  await expect(brand).toHaveCSS('outline-width', '2px');
});
