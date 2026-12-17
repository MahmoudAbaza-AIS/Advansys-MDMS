import { expect, test, type Page } from '@playwright/test';

/**
 * Overview group against the real stack (project "api-chromium": API :5237 + simulator :5080 behind the Vite proxy).
 * Credentials come from the environment (never committed): MDMS_E2E_USER / MDMS_E2E_PASSWORD.
 */
const user = process.env.MDMS_E2E_USER ?? 'admin';
const password = process.env.MDMS_E2E_PASSWORD ?? '';

async function signIn(page: Page): Promise<void> {
  await page.goto('/sign-in');
  await page.locator('input[name="username"]').fill(user);
  await page.locator('input[name="password"]').fill(password);
  await page.locator('form button[type="submit"]').click();
  await expect(page).toHaveURL(/dashboard/, { timeout: 20_000 });
}

test.describe('overview (real API)', () => {
  test.skip(!password, 'MDMS_E2E_PASSWORD not set');

  test('dashboard shows Advansys branding, six KPIs and live data', async ({ page }) => {
    await signIn(page);
    await expect(page).toHaveTitle('Advansys MDMS');
    await expect(page.locator('.brand b').first()).toHaveText('Advansys MDMS');
    await expect(page.getByTestId('kpis').locator('.kpi')).toHaveCount(6);
    await expect(page.getByTestId('business-date')).not.toBeEmpty();
    const font = await page.evaluate(() => getComputedStyle(document.body).fontFamily);
    expect(font).toContain('Manrope');
    await page.screenshot({ path: 'test-results/overview-dashboard-en.png', fullPage: true });
  });

  test('global search opens results grouped by kind', async ({ page }) => {
    await signIn(page);
    await page.locator('form.gsearch input').fill('EM1000');
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/search\?q=EM1000/);
    await expect(page.getByTestId('search-group-meters')).toBeVisible();
  });

  test('Arabic and Urdu switch the layout to right-to-left', async ({ page }) => {
    await signIn(page);
    for (const code of ['ar', 'ur']) {
      await page.locator('#lang').selectOption(code);
      await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
      await expect(page.locator('html')).toHaveAttribute('lang', code);
      const navLeft = await page.locator('#nav').evaluate((n) => n.getBoundingClientRect().left);
      const mainLeft = await page.locator('#main').evaluate((n) => n.getBoundingClientRect().left);
      expect(navLeft).toBeGreaterThan(mainLeft); // sidebar on the right
      await page.screenshot({ path: `test-results/overview-dashboard-${code}.png`, fullPage: true });
    }
    await page.locator('#lang').selectOption('en');
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
  });
});
