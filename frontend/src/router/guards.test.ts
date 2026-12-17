import { beforeEach, describe, expect, it } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import { createMemoryHistory, createRouter } from 'vue-router';
import { useSessionStore } from '@/features/auth/stores/session';
import type { MeResponse } from '@/shared/api/types';
import { firstAllowedPath, installGuards, navPermission, safeReturnPath } from './guards';
import { routes } from './routes';

function user(permissions: string[], roles = ['AUD']): MeResponse {
  return { id: 1, username: 'u', displayName: 'U', roles, permissions, locale: 'en', piiVisible: false, authMode: 'Jwt', timeZone: 'Africa/Cairo' };
}

describe('safeReturnPath', () => {
  it('rejects open redirects', () => {
    expect(safeReturnPath('https://evil.example')).toBe('/dashboard');
    expect(safeReturnPath('//evil.example')).toBe('/dashboard');
    expect(safeReturnPath('/ingestion?status=Held')).toBe('/ingestion?status=Held');
  });
});

describe('module permissions come from the sidebar definition', () => {
  it('maps paths (and sub-paths) to view permissions', () => {
    expect(navPermission('/master/meters')).toBe('md.view');
    expect(navPermission('/exceptions')).toBe('exc.view');
    expect(navPermission('/admin/users')).toBe('admin.users');
    expect(navPermission('/search')).toBeUndefined();
  });

  it('lands a user without report.view on the first module they may open', () => {
    expect(firstAllowedPath(['usage.view'])).toBe('/search');
    expect(firstAllowedPath(['report.view'])).toBe('/dashboard');
  });
});

describe('route guards', () => {
  beforeEach(() => setActivePinia(createPinia()));

  async function go(path: string) {
    const router = createRouter({ history: createMemoryHistory(), routes });
    installGuards(router);
    await router.push(path);
    await router.isReady();
    return router.currentRoute.value;
  }

  it('redirects unauthenticated users to sign-in', async () => {
    expect((await go('/dashboard')).name).toBe('sign-in');
  });

  it('shows "not available for your role" for a module without its view permission', async () => {
    const s = useSessionStore();
    s.user = user(['report.view', 'audit.view']);
    s.accessToken = 'mock';
    expect((await go('/admin/users')).name).toBe('forbidden');
    expect((await go('/master/meters')).name).toBe('forbidden');
  });

  it('allows a permitted module', async () => {
    const s = useSessionStore();
    s.user = user(['admin.users', 'report.view'], ['ADM']);
    s.accessToken = 'mock';
    expect((await go('/admin/users')).name).toBe('admin-users');
  });

  it('sends a user who may not see the dashboard to an allowed module instead of an error', async () => {
    const s = useSessionStore();
    s.user = user(['md.view']);
    s.accessToken = 'mock';
    expect((await go('/dashboard')).path).toBe('/search');
  });
});
