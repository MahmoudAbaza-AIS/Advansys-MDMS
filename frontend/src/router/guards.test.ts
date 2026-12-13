import { beforeEach, describe, expect, it } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import { createMemoryHistory, createRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import { installGuards, safeReturnPath } from './guards';
import { routes } from './routes';

describe('safeReturnPath', () => {
  it('rejects open redirects', () => {
    expect(safeReturnPath('https://evil.example')).toBe('/dashboard');
    expect(safeReturnPath('//evil.example')).toBe('/dashboard');
    expect(safeReturnPath('/ingestion?status=Held')).toBe('/ingestion?status=Held');
  });
});

describe('route guards', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
  });

  async function makeRouter() {
    const router = createRouter({
      history: createMemoryHistory(),
      routes,
    });
    installGuards(router);
    return router;
  }

  it('redirects unauthenticated users to sign-in', async () => {
    const router = await makeRouter();
    await router.push('/dashboard');
    expect(router.currentRoute.value.name).toBe('sign-in');
  });

  it('blocks routes missing permission', async () => {
    const session = useSessionStore();
    session.user = {
      id: 'u-aud',
      username: 'aud',
      displayName: 'Auditor',
      roles: ['AUD'],
      permissions: ['report.view', 'audit.view'],
      locale: 'en',
      timeZone: 'Africa/Cairo',
      identityKind: 'demo',
    };
    session.accessToken = 'mock';

    const router = await makeRouter();
    await router.push('/admin/users');
    await router.isReady();
    expect(router.currentRoute.value.name).toBe('forbidden');
  });

  it('allows permitted admin route', async () => {
    const session = useSessionStore();
    session.user = {
      id: 'u-adm',
      username: 'adm',
      displayName: 'Admin',
      roles: ['ADM'],
      permissions: ['admin.users', 'report.view'],
      locale: 'en',
      timeZone: 'Africa/Cairo',
      identityKind: 'demo',
    };
    session.accessToken = 'mock';

    const router = await makeRouter();
    await router.push('/admin/users');
    expect(router.currentRoute.value.name).toBe('admin-users');
  });
});
