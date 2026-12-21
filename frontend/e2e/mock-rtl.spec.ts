import { expect, test } from '@playwright/test';

test.describe('mock mode language direction', () => {
  test('Arabic and Urdu sign-in pages are right-to-left', async ({ page }) => {
    await page.goto('/sign-in');
    for (const code of ['ar', 'ur']) {
      await page.locator('select').first().selectOption(code);
      await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
      await expect(page.locator('html')).toHaveAttribute('lang', code);
      await expect(page.locator('body')).toContainText(/[\u0600-\u06FF]/);
    }
    await page.locator('select').first().selectOption('en');
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
  });
});
