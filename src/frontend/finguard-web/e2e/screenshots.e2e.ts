import { join } from 'node:path';
import { expect, randomPastDate, sample, signInAs, test, upload } from './support';

const addDays = (date: string, days: number) =>
  new Date(Date.parse(`${date}T00:00:00Z`) + days * 86_400_000).toISOString().slice(0, 10);

// README screenshots from sample data only (D-211). Excluded from the default run; see playwright.config.ts.
const images = join(__dirname, '..', '..', '..', '..', 'docs', 'images');

test.use({ viewport: { width: 1280, height: 800 } });

test('README screenshots of a breached submission', { tag: '@screenshots' }, async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await signInAs(page, 'Alice');
  await upload(page, 'valid-shares-heavy.csv', sample('valid-shares-heavy.csv'), randomPastDate());
  await page.getByRole('status').getByRole('link', { name: 'View details' }).click();
  await expect(page.getByRole('region', { name: 'Compliance' })).toHaveAttribute(
    'data-state',
    'ready',
    { timeout: 20_000 },
  );

  // A light operating system and no stored choice: light first, then the toggle switches to dark.
  for (const theme of ['light', 'dark'] as const) {
    if (theme === 'dark') {
      await page.getByRole('button', { name: 'Switch to dark theme' }).click();
    }
    const next = theme === 'dark' ? 'light' : 'dark';
    await expect(page.getByRole('button', { name: `Switch to ${next} theme` })).toBeVisible();
    // Move away so neither the ripple nor the tooltip is captured.
    await page.mouse.move(0, 0);
    await expect(page.getByRole('tooltip')).toHaveCount(0);
    await page.screenshot({
      path: join(images, `evaluation-${theme}.png`),
      fullPage: true,
      animations: 'disabled',
    });
  }
});

test('README screenshot of a filtered history', { tag: '@screenshots' }, async ({ page }) => {
  // The three sample files on 27 consecutive cut-off dates (unique dates, so no duplicates), seeded through the API:
  // more than one page (25) inside the filtered window, so "Load more" shows.
  const token = await page.request.post('/dev/token', { data: { user: 'alice' } });
  expect(token.ok()).toBe(true);
  const { accessToken } = (await token.json()) as { accessToken: string };
  const files = ['valid-balanced.csv', 'valid-shares-heavy.csv', 'invalid-mixed.csv'];
  const from = randomPastDate();
  for (let i = 0; i < 27; i++) {
    const fileName = files[i % files.length];
    const response = await page.request.post('/api/v1/portfolio/submissions', {
      headers: { Authorization: `Bearer ${accessToken}` },
      multipart: {
        file: { name: fileName, mimeType: 'text/csv', buffer: Buffer.from(sample(fileName)) },
        cutOffDate: addDays(from, i),
      },
    });
    expect(response.status()).toBe(201);
  }

  await page.emulateMedia({ colorScheme: 'light' });
  await signInAs(page, 'Alice');
  await page.getByLabel('Cut-off from').fill(from);
  await page.getByLabel('Cut-off to').fill(addDays(from, 26));
  // Leave the field so its caret and selection are not captured.
  await page.getByLabel('Cut-off to').blur();
  await expect(page.getByRole('table').getByRole('link')).toHaveCount(25);
  await expect(page.getByRole('button', { name: 'Load more' })).toBeVisible();
  await page.mouse.move(0, 0);
  await page.screenshot({
    path: join(images, 'history-light.png'),
    fullPage: true,
    animations: 'disabled',
  });
});
