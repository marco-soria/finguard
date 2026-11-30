import { expect, test } from './support';

// Carol is a new identity on every sign-in (D-373): each run onboards a fresh organization.
test('a signed-in user without an organization onboards one and lands on the submissions page', async ({
  page,
}) => {
  const organization = `E2E Compañía ${Date.now()}`;

  await page.goto('/login');
  await page.getByRole('button', { name: /Sign in as Carol/ }).click();

  await expect(page.getByRole('heading', { name: 'Set up your organization' })).toBeVisible();
  await expect(page).toHaveURL(/\/onboarding$/);

  const name = page.getByLabel('Organization name');
  await name.fill('=cmd');
  await page.getByRole('button', { name: 'Create organization' }).click();
  await expect(page.getByText('Start with a letter or digit')).toBeVisible();

  await name.fill(organization);
  await page.getByRole('button', { name: 'Create organization' }).click();

  await expect(page.getByRole('heading', { name: 'Submission history' })).toBeVisible();
  await expect(page.getByText(organization)).toBeVisible();
});
