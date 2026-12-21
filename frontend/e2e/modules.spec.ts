import { expect, test, type Page } from '@playwright/test';

/**
 * Every module screen against the real stack (project "api-chromium").
 * Set MDMS_E2E_BASE_URL to test the deployed frontend (for example the Compose nginx service on http://127.0.0.1:8088).
 * Credentials come from the environment (never committed): MDMS_E2E_USER / MDMS_E2E_PASSWORD.
 * Navigation uses the sidebar links, as a user does, so the signed-in session stays in memory.
 */
const user = process.env.MDMS_E2E_USER ?? 'admin';
const password = process.env.MDMS_E2E_PASSWORD ?? '';

const routes = [
  '/dashboard',
  '/search',
  '/master/meters',
  '/master/service-points',
  '/master/installations',
  '/master/configurations',
  '/master/accounts',
  '/master/imports',
  '/ingestion',
  '/measurements',
  '/exceptions',
  '/vee/rule-sets',
  '/events',
  '/commands',
  '/usage',
  '/billing/delivery',
  '/operations',
  '/reports',
  '/admin/users',
  '/admin/roles',
  '/audit',
  '/traceability',
  '/admin/settings',
];

async function signIn(page: Page): Promise<void> {
  await page.goto('/sign-in');
  await page.locator('input[name="username"]').fill(user);
  await page.locator('input[name="password"]').fill(password);
  await page.locator('form button[type="submit"]').click();
  await expect(page).toHaveURL(/dashboard/, { timeout: 20_000 });
}

async function openRoute(page: Page, route: string): Promise<void> {
  if (route === '/search') {
    await page.locator('form.gsearch input').fill('EM1000');
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/\/search\?q=EM1000/);
  } else {
    await page.locator(`#nav a[href="${route}"]`).click();
    await expect(page).toHaveURL(new RegExp(`${route.replace(/\//g, '\\/')}(\\?|$)`));
  }
  await expect(page.locator('#main h1').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.locator('.async-state[aria-live="polite"]')).toHaveCount(0, { timeout: 20_000 });
  await page.waitForLoadState('networkidle');
}

test.describe('module screens (real API)', () => {
  test.skip(!password, 'MDMS_E2E_PASSWORD not set');

  test('every module screen loads from the API without an error state or failed request', async ({ page }) => {
    test.setTimeout(180_000);
    const failures: string[] = [];
    const pageErrors: string[] = [];
    page.on('response', (response) => {
      const url = new URL(response.url());
      if ((url.pathname.startsWith('/api/') || url.pathname.startsWith('/sim/')) && response.status() >= 400) {
        failures.push(`${response.status()} ${response.request().method()} ${url.pathname}${url.search}`);
      }
    });
    page.on('pageerror', (error) => pageErrors.push(error.message));

    await signIn(page);
    const loaded: string[] = [];
    for (const route of routes) {
      await openRoute(page, route);
      const errors = await page.locator('.async-state--error').count();
      expect(errors, `error state on ${route}`).toBe(0);
      const heading = (await page.locator('#main h1').first().innerText()).trim();
      const rows = await page.locator('#main table tbody tr').count();
      loaded.push(`${route} -> "${heading}", table rows: ${rows}`);
    }
    console.log(loaded.join('\n'));
    expect(failures, 'failed API requests').toEqual([]);
    expect(pageErrors, 'uncaught page errors').toEqual([]);
  });

  test('meter, measurement, exception and usage charts render with ECharts', async ({ page }) => {
    test.setTimeout(180_000);
    await signIn(page);
    const dialogChart = page.locator('.mdms-dialog canvas').first();

    for (const [route, file, pattern] of [
      ['/master/meters', 'chart-meter', /EM\d+/],
      ['/measurements', 'chart-measurement', /EM\d+|WM\d+/],
      ['/exceptions', 'chart-exception', /EM\d+|WM\d+/],
      ['/usage', 'chart-usage', /UT|EM|WM|SP/],
    ] as const) {
      await openRoute(page, route);
      if (route === '/measurements') {
        // The list defaults to yesterday; use the latest seeded business date.
        await page.locator('#main input[type="date"]').fill(process.env.MDMS_E2E_MEASUREMENT_DATE || '2026-12-19');
        await page.waitForLoadState('networkidle');
      }
      const row = page.locator('#main table tbody tr.click').filter({ hasText: pattern }).first();
      await expect(row, `data row on ${route}`).toBeVisible({ timeout: 20_000 });
      await row.click();
      await expect(page.locator('.mdms-dialog')).toBeVisible({ timeout: 20_000 });
      await expect(dialogChart, `ECharts canvas in the ${route} dialog`).toBeVisible({ timeout: 20_000 });
      await page.waitForTimeout(800);
      await page.screenshot({ path: `test-results/${file}.png`, fullPage: true });
      await page.keyboard.press('Escape');
      await expect(page.locator('.mdms-dialog')).toBeHidden();
    }

    await openRoute(page, '/reports');
    await expect(page.locator('#main canvas').first()).toBeVisible({ timeout: 20_000 });
    await page.screenshot({ path: 'test-results/chart-reports.png', fullPage: true });

    await openRoute(page, '/dashboard');
    await expect(page.locator('#main canvas').first()).toBeVisible({ timeout: 20_000 });
  });

  test('module screens are translated and right-to-left in Arabic and Urdu', async ({ page }) => {
    test.setTimeout(240_000);
    await signIn(page);
    for (const code of ['ar', 'ur']) {
      await page.locator('#lang').selectOption(code);
      await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
      for (const route of routes) {
        await openRoute(page, route);
        await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
        await expect(page.locator('.async-state--error')).toHaveCount(0);
        const text = await page.locator('#main').innerText();
        expect(text, `missing Arabic-script text on ${route} (${code})`).toMatch(/[\u0600-\u06FF]/);
      }
      const navLeft = await page.locator('#nav').evaluate((n) => n.getBoundingClientRect().left);
      const mainLeft = await page.locator('#main').evaluate((n) => n.getBoundingClientRect().left);
      expect(navLeft).toBeGreaterThan(mainLeft);
      await page.screenshot({ path: `test-results/modules-settings-${code}.png`, fullPage: true });
    }
    await page.locator('#lang').selectOption('en');
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
  });
});
