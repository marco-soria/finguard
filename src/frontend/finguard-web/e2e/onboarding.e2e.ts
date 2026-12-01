import { expect, test } from './support';

interface Probe {
  historyAttached?: boolean;
}

// Carol is a new identity on every sign-in (D-373): each run onboards a fresh organization.
test('a signed-in user without an organization onboards one and lands on the submissions page', async ({
  page,
}) => {
  const organization = `E2E Compañía ${Date.now()}`;

  // The onboarding flash: the history page must never attach, not even for a frame, before the redirect.
  await page.addInitScript(() => {
    const probe = globalThis as unknown as Probe;
    probe.historyAttached = false;
    new MutationObserver(() => {
      probe.historyAttached ||= document.querySelector('app-submissions-page') !== null;
    }).observe(document, { childList: true, subtree: true });
  });
  // Locally /me answers in milliseconds; in Azure the Api scales to zero and the first call takes seconds. Holding
  // /me back simulates that, so a page rendered before the provisioning check would be caught here.
  let releaseMe: () => void = () => undefined;
  const meHeld = new Promise<void>((resolve) => (releaseMe = resolve));
  await page.route('**/api/v1/tenancy/me', async (route) => {
    await meHeld;
    await route.continue();
  });
  await page.goto('/login');
  await page.getByRole('button', { name: /Sign in as Carol/ }).click();

  // While the guard waits: the loading bar, not the page.
  await expect(page.getByRole('progressbar', { name: 'Loading…' })).toBeVisible();
  releaseMe();

  await expect(page.getByRole('heading', { name: 'Set up your organization' })).toBeVisible();
  await expect(page).toHaveURL(/\/onboarding$/);
  expect(
    await page.evaluate(() => (globalThis as unknown as Probe).historyAttached),
    'history page attached before /onboarding',
  ).toBe(false);

  const name = page.getByLabel('Organization name');
  await name.fill('=cmd');
  await page.getByRole('button', { name: 'Create organization' }).click();
  await expect(page.getByText('Start with a letter or digit')).toBeVisible();

  await name.fill(organization);
  await page.getByRole('button', { name: 'Create organization' }).click();

  // The cached /me is cleared on success, so the guard lets her through to the history page.
  await expect(page.getByRole('heading', { name: 'Submission history' })).toBeVisible();
  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByText(organization)).toBeVisible();
});
