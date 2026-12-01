import { expect, signInAs, test } from './support';

// D-390: /login never renders for a signed-in session (the Entra bug: a second sign-in stayed on /login).
test('a signed-in user who opens /login lands on the submission history', async ({ page }) => {
  await signInAs(page, 'Alice');

  await page.goto('/login');

  await expect(page).toHaveURL(/\/$/);
  await expect(page.getByRole('heading', { name: 'Submission history' })).toBeVisible();
  await expect(page.getByRole('button', { name: /Sign in as/ })).toHaveCount(0);
});

test('a signed-out user returns to the page they asked for after signing in', async ({ page }) => {
  await page.goto('/submissions/00000000-0000-0000-0000-000000000000');
  await expect(page).toHaveURL(/\/login\?returnUrl=/);

  await page.getByRole('button', { name: /Sign in as Alice/ }).click();

  await expect(page).toHaveURL(/\/submissions\/00000000-0000-0000-0000-000000000000$/);
});
