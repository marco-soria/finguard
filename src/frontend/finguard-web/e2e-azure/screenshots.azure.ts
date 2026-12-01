import { expect, Page, test } from '@playwright/test';
import { join } from 'node:path';
import { randomPastDate, sample, upload } from '../e2e/support';

// README screenshots from the deployed app (D-418), run by scripts/capture-azure-screenshots.ps1, never in CI. The owner
// signs in in the window; nothing of the sign-in is captured or stored. Images show the organization the owner set up
// and sample data only: the header shows the organization name, never an email.

const WAIT_FOR_OWNER_MS = 5 * 60_000;
// The model call has a 30 s timeout in Azure (D-415); a cold start comes first.
const WAIT_FOR_CONTEXT_MS = 120_000;
const images = join(__dirname, '..', '..', '..', '..', 'docs', 'images');

test.use({ viewport: { width: 1280, height: 800 } });

const shoot = async (page: Page, name: string) => {
  // Move away so neither a ripple nor a tooltip is captured.
  await page.mouse.move(0, 0);
  await expect(page.getByRole('tooltip')).toHaveCount(0);
  await page.screenshot({ path: join(images, name), fullPage: true, animations: 'disabled' });
  console.log(`Saved docs/images/${name}`);
};

test('README screenshots from Azure', async ({ page, baseURL }) => {
  const origin = new URL(baseURL!).origin;
  await page.emulateMedia({ colorScheme: 'light' });

  await test.step('the owner signs in in the browser window', async () => {
    await page.goto('/login');
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    console.log('Sign in in the browser window (up to 5 minutes). This script never reads your email or code.');
    await page.waitForURL((url) => url.hostname.endsWith('.ciamlogin.com'));
    await page.waitForURL((url) => url.origin === origin, { timeout: WAIT_FOR_OWNER_MS });
    const history = page.getByRole('heading', { name: 'Submission history' });
    const onboarding = page.getByRole('heading', { name: 'Set up your organization' });
    // The Api scales to zero: the first page can take a while.
    await expect(history.or(onboarding)).toBeVisible({ timeout: 90_000 });
    expect(
      await onboarding.isVisible(),
      'Set up your organization in the app first, then run the script again.',
    ).toBe(false);
  });

  await test.step('upload the shares-heavy sample and wait for the AI context', async () => {
    await upload(page, 'valid-shares-heavy.csv', sample('valid-shares-heavy.csv'), randomPastDate());
    await page.getByRole('status').getByRole('link', { name: 'View details' }).click();
    await expect(page.getByRole('region', { name: 'Compliance' })).toHaveAttribute(
      'data-state',
      'ready',
      { timeout: 60_000 },
    );
    const context = page.getByRole('region', { name: 'Context' });
    await expect(
      context,
      'No AI context appeared: check the refinement outcome in the finguard-demo workbook.',
    ).toBeVisible({ timeout: WAIT_FOR_CONTEXT_MS });
  });

  await test.step('detail page in light and dark, and the Advisory section', async () => {
    await shoot(page, 'evaluation-light.png');
    await page.mouse.move(0, 0);
    await page
      .getByRole('region', { name: 'Advisory' })
      .screenshot({ path: join(images, 'advisory-ai-light.png'), animations: 'disabled' });
    console.log('Saved docs/images/advisory-ai-light.png');

    await page.getByRole('button', { name: 'Switch to dark theme' }).click();
    await expect(page.getByRole('button', { name: 'Switch to light theme' })).toBeVisible();
    await shoot(page, 'evaluation-dark.png');
    // Back to light, so the stored choice does not change the history screenshot.
    await page.getByRole('button', { name: 'Switch to light theme' }).click();
  });

  await test.step('submission history', async () => {
    await page.goto('/');
    await expect(page.getByRole('heading', { name: 'Submission history' })).toBeVisible({
      timeout: 60_000,
    });
    await expect(page.getByRole('table').getByRole('link').first()).toBeVisible();
    await shoot(page, 'history-light.png');
  });
});
