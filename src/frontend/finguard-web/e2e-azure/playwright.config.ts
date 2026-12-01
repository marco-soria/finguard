import { defineConfig, devices } from '@playwright/test';

// Owner-assisted sign-in check against the deployed web app (D-410). Run it only through
// scripts/check-azure-signin.ps1, never in CI. No trace, screenshot or video: the redirect carries an authorization
// code, and nothing of the sign-in may be stored.
export default defineConfig({
  testDir: '.',
  testMatch: '*.azure.ts',
  retries: 0,
  workers: 1,
  reporter: 'list',
  // Room for the owner to type the email and the one-time code (5 minutes) plus an Api cold start.
  timeout: 8 * 60_000,
  use: {
    baseURL: process.env['AZURE_SIGNIN_URL'] ?? 'https://finguard.marcosoria.dev',
    trace: 'off',
    screenshot: 'off',
    video: 'off',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], headless: process.env['AZURE_SIGNIN_HEADLESS'] === '1' },
    },
  ],
});
