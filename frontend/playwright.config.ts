import { defineConfig, devices } from '@playwright/test';

/**
 * Mock UI project is runnable without the API. Real-API Compose project is scaffolded but NOT RUN
 * until M3 endpoints exist.
 */
export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: [['list']],
  use: {
    baseURL: 'http://127.0.0.1:5173',
    trace: 'on-first-retry',
  },
  projects: [
    {
      name: 'mock-chromium',
      use: { ...devices['Desktop Chrome'] },
    },
    {
      name: 'mock-chromium-narrow',
      use: {
        ...devices['Desktop Chrome'],
        viewport: { width: 360, height: 740 },
      },
    },
  ],
  webServer: {
    command: 'npm run dev:mock -- --host 127.0.0.1 --port 5173',
    url: 'http://127.0.0.1:5173',
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
});
