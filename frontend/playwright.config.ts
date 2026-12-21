import { defineConfig, devices } from '@playwright/test';

/**
 * Projects:
 * - mock-chromium / mock-chromium-narrow: mock API (no backend), smoke only — used in CI.
 * - api-chromium: the real stack (API :5237, HES simulator :5080) behind the Vite dev proxy; needs MDMS_E2E_PASSWORD.
 *   Start the backend first; the dev server is started here in api mode on port 5174.
 */
const api = process.env.PW_PROJECT === 'api' || process.argv.some((a) => a.includes('api-chromium'));

/**
 * Browser channel. The bundled Playwright Chromium is used by default (CI installs it).
 * Where that download is unavailable, set PW_BROWSER_CHANNEL=chrome or PW_BROWSER_CHANNEL=msedge
 * to run the same tests in the installed Google Chrome or Microsoft Edge.
 */
const channel = process.env.PW_BROWSER_CHANNEL || undefined;

export default defineConfig({
  testDir: './e2e',
  fullyParallel: !api,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: [['list']],
  use: { trace: 'on-first-retry', channel },
  projects: [
    { name: 'mock-chromium', testMatch: /smoke\.spec\.ts|mock-rtl\.spec\.ts/, use: { ...devices['Desktop Chrome'], channel, baseURL: 'http://127.0.0.1:5173' } },
    { name: 'mock-chromium-narrow', testMatch: /smoke\.spec\.ts/, use: { ...devices['Desktop Chrome'], channel, viewport: { width: 360, height: 740 }, baseURL: 'http://127.0.0.1:5173' } },
    {
      name: 'api-chromium',
      testIgnore: process.env.MDMS_E2E_OIDC === 'true' ? /smoke\.spec\.ts|mock-rtl\.spec\.ts/ : /smoke\.spec\.ts|mock-rtl\.spec\.ts|oidc\.spec\.ts/,
      use: { ...devices['Desktop Chrome'], channel, baseURL: process.env.MDMS_E2E_BASE_URL || 'http://127.0.0.1:5174' },
    },
  ],
  // MDMS_E2E_BASE_URL points at an already running frontend (for example the Compose nginx service), so no dev server is started.
  webServer: api && process.env.MDMS_E2E_BASE_URL
    ? undefined
    : api
      ? { command: 'npm run dev:api -- --host 127.0.0.1 --port 5174 --strictPort', url: 'http://127.0.0.1:5174', reuseExistingServer: true, timeout: 120_000 }
      : { command: 'npm run dev:mock -- --host 127.0.0.1 --port 5173 --strictPort', url: 'http://127.0.0.1:5173', reuseExistingServer: !process.env.CI, timeout: 120_000 },
});
