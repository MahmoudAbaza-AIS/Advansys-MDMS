import { expect, test } from '@playwright/test';

/**
 * OIDC sign-in against the local Keycloak of the Compose stack (profile "oidc").
 * Runs only when MDMS_E2E_OIDC=true, with the API in Oidc mode.
 * MDMS_E2E_BASE_URL must use the issuer host, for example http://mdms.localhost:8088.
 * MDMS_E2E_OIDC_USER (default "ops") must be an application user with auth source SSO.
 * MDMS_E2E_OIDC_PASSWORD is the Keycloak password of that user.
 */
const enabled = process.env.MDMS_E2E_OIDC === 'true';

test.describe('OIDC sign-in with Keycloak', () => {
  test.skip(!enabled, 'Set MDMS_E2E_OIDC=true to run against the local Keycloak.');

  test('authorization code with PKCE signs the user in and the API accepts the token', async ({ page }, testInfo) => {
    const user = process.env.MDMS_E2E_OIDC_USER || 'ops';
    const password = process.env.MDMS_E2E_OIDC_PASSWORD || '';
    expect(password, 'MDMS_E2E_OIDC_PASSWORD').not.toBe('');

    const failures: string[] = [];
    const apiStatuses: { url: string; status: number }[] = [];
    let authorizationUrl: URL | null = null;
    let tokenRequest: string | null = null;
    page.on('pageerror', (e) => failures.push(`page error: ${e.message}`));
    page.on('request', (req) => {
      const url = new URL(req.url());
      if (url.pathname.endsWith('/protocol/openid-connect/auth')) authorizationUrl = url;
      if (url.pathname.endsWith('/protocol/openid-connect/token') && req.method() === 'POST') tokenRequest = req.postData();
    });
    page.on('response', (res) => {
      const url = new URL(res.url());
      if (url.pathname.startsWith('/api/')) apiStatuses.push({ url: url.pathname, status: res.status() });
    });

    const config = await (await page.request.get('/api/v1/auth/config')).json();
    expect(config.mode).toBe('Oidc');

    await page.goto('/sign-in');
    const sso = page.getByTestId('sso');
    await expect(sso).toBeVisible();
    await sso.click();

    await page.waitForURL(/\/realms\/mdms\/protocol\/openid-connect\/auth/);
    expect(authorizationUrl, 'authorization request').not.toBeNull();
    const auth = authorizationUrl as unknown as URL;
    expect(auth.searchParams.get('response_type')).toBe('code');
    expect(auth.searchParams.get('code_challenge_method')).toBe('S256');
    expect(auth.searchParams.get('code_challenge')).toBeTruthy();
    expect(auth.searchParams.get('client_id')).toBe(config.clientId);
    await page.screenshot({ path: testInfo.outputPath('oidc-keycloak-login.png') });

    await page.locator('#username').fill(user);
    await page.locator('#password').fill(password);
    await page.locator('#kc-login').click();

    await page.waitForURL((url) => url.origin === new URL(config.authority).origin && !url.pathname.startsWith('/realms/') && !url.pathname.startsWith('/auth/callback') && !url.pathname.startsWith('/sign-in'), { timeout: 30_000 });
    expect(tokenRequest, 'token request').not.toBeNull();
    const form = new URLSearchParams(tokenRequest ?? '');
    expect(form.get('grant_type')).toBe('authorization_code');
    expect(form.get('code_verifier')).toBeTruthy();

    await expect(page.locator('nav, aside').first()).toBeVisible();
    await expect.poll(() => apiStatuses.filter((r) => r.url === '/api/v1/auth/me' && r.status === 200).length, { timeout: 15_000 }).toBeGreaterThan(0);
    const me = apiStatuses.find((r) => r.url === '/api/v1/auth/me');
    expect(me?.status).toBe(200);
    const unauthorized = apiStatuses.filter((r) => r.status === 401 || r.status === 403);
    expect(unauthorized, JSON.stringify(unauthorized)).toEqual([]);
    expect(failures).toEqual([]);
    await expect(page.locator('body')).toContainText(user);
    await page.screenshot({ path: testInfo.outputPath('oidc-signed-in.png'), fullPage: true });

    // Sidebar navigation keeps the in-memory OIDC session.
    await page.locator('#nav a[href="/master/meters"]').click();
    await expect(page).toHaveURL(/\/master\/meters/);
    await expect(page.locator('table tbody tr').first()).toBeVisible({ timeout: 15_000 });
    await page.screenshot({ path: testInfo.outputPath('oidc-meters.png'), fullPage: true });
  });
});
