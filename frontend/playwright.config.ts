import { defineConfig, devices } from '@playwright/test';

/**
 * Projects:
 * - mock-chromium / mock-chromium-narrow: mock API (no backend), smoke only — used in CI.
 * - api-chromium: the real stack (API :5237, HES simulator :5080) behind the Vite dev proxy; needs MDMS_E2E_PASSWORD.
 *   Start the backend first; the dev server is started here in api mode on port 5174.
 */
const api = process.env.PW_PROJECT === 'api' || process.argv.some((a) => a.includes('api-chromium'));

export default defineConfig({
  testDir: './e2e',
  fullyParallel: !api,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: [['list']],
  use: { trace: 'on-first-retry' },
  projects: [
    { name: 'mock-chromium', testMatch: /smoke\.spec\.ts/, use: { ...devices['Desktop Chrome'], baseURL: 'http://127.0.0.1:5173' } },
    { name: 'mock-chromium-narrow', testMatch: /smoke\.spec\.ts/, use: { ...devices['Desktop Chrome'], viewport: { width: 360, height: 740 }, baseURL: 'http://127.0.0.1:5173' } },
    { name: 'api-chromium', testIgnore: /smoke\.spec\.ts/, use: { ...devices['Desktop Chrome'], baseURL: 'http://127.0.0.1:5174' } },
  ],
  webServer: api
    ? { command: 'npm run dev:api -- --host 127.0.0.1 --port 5174 --strictPort', url: 'http://127.0.0.1:5174', reuseExistingServer: true, timeout: 120_000 }
    : { command: 'npm run dev:mock -- --host 127.0.0.1 --port 5173 --strictPort', url: 'http://127.0.0.1:5173', reuseExistingServer: !process.env.CI, timeout: 120_000 },
});
