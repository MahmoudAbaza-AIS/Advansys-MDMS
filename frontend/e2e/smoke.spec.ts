import { expect, test } from '@playwright/test';

test.describe('mock smoke', () => {
  test('sign-in reaches dashboard', async ({ page }) => {
    await page.goto('/sign-in');
    await page.getByLabel(/username|اسم المستخدم|Nom d'utilisateur|用户名|Usuario|صارف نام/i).fill('adm');
    await page.locator('input[type="password"]').fill('Password1!');
    await page.getByRole('button', { name: /sign in|تسجيل الدخول|Connexion|登录|Iniciar|سائن ان/i }).click();
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15_000 });
    await expect(page).toHaveURL(/dashboard/);
  });
});
