import { expect, test, type Page } from '@playwright/test';

/**
 * Decision 23 (Phase F, WP-10): the Roles screen, reached from the navigation as ADM, creates, edits and deletes a
 * role through the API, and each change appears in the audit log. Real stack only (project "api-chromium").
 * Credentials come from the environment: MDMS_E2E_USER / MDMS_E2E_PASSWORD (an ADM user).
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

test.describe('roles screen (real API)', () => {
  test.skip(!password, 'MDMS_E2E_PASSWORD not set');

  test('ADM creates, edits and deletes a role from the UI and each change is audited', async ({ page }) => {
    test.setTimeout(120_000);
    const code = `E2E${Date.now().toString(36).toUpperCase().slice(-6)}`;
    const calls: string[] = [];
    let roleId = '';
    page.on('response', async (r) => {
      const url = new URL(r.url());
      if (!url.pathname.startsWith('/api/v1/admin/roles') || r.request().method() === 'GET') return;
      calls.push(`${r.request().method()} ${url.pathname} ${r.status()}`);
      if (r.request().method() === 'POST' && r.ok()) roleId = String(await r.json());
    });

    await signIn(page);
    await page.locator('#nav a[href="/admin/roles"]').click();
    await expect(page).toHaveURL(/\/admin\/roles/);
    await expect(page.getByTestId('roles-table')).toBeVisible({ timeout: 20_000 });

    // Create
    await page.getByTestId('role-new').click();
    const form = page.getByTestId('role-form');
    await form.locator('input[name="code"]').fill(code);
    await form.locator('input[name="name"]').fill('E2E role');
    await form.locator('input[type="checkbox"][value="md.view"]').check();
    await page.getByTestId('role-save').click();
    const row = page.getByTestId('roles-table').locator('tr', { hasText: code });
    await expect(row).toBeVisible({ timeout: 20_000 });
    await expect(row).toContainText('E2E role');

    // Edit: new name and one more permission
    await row.getByRole('button', { name: /edit/i }).click();
    await expect(form.locator('input[name="code"]')).toHaveValue(code);
    await form.locator('input[name="name"]').fill('E2E role edited');
    await form.locator('input[type="checkbox"][value="report.view"]').check();
    await page.getByTestId('role-save').click();
    await expect(row).toContainText('E2E role edited', { timeout: 20_000 });

    // Delete (confirmation dialog)
    await page.getByTestId(`role-delete-${code}`).click();
    await page.locator('.p-confirmdialog').getByRole('button', { name: /delete/i }).click();
    await expect(page.getByTestId('roles-table').locator('tr', { hasText: code })).toHaveCount(0, { timeout: 20_000 });

    expect(roleId, 'POST /admin/roles returned the new role id').toMatch(/^\d+$/);
    expect(calls).toEqual([`POST /api/v1/admin/roles 200`, `PUT /api/v1/admin/roles/${roleId} 200`, `DELETE /api/v1/admin/roles/${roleId} 200`]);

    // Audit: the three changes for this role id
    await page.locator('#nav a[href="/audit"]').click();
    await expect(page.getByTestId('audit-table')).toBeVisible({ timeout: 20_000 });
    await page.getByLabel(/record id/i).fill(roleId);
    await page.getByLabel(/record type/i).fill('role');
    const table = page.getByTestId('audit-table');
    for (const action of ['ROLE_CREATED', 'ROLE_UPDATED', 'ROLE_DELETED']) {
      await expect(table.locator('tr', { hasText: action })).toHaveCount(1, { timeout: 20_000 });
    }
  });
});
