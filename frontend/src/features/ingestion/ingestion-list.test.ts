import { beforeEach, describe, expect, it } from 'vitest';
import { createPinia, setActivePinia } from 'pinia';
import { createMockMdmsApi } from '@/mocks/adapter';
import { resetApiForTests } from '@/shared/api/createApi';
import { ApiError } from '@/shared/api/errors';
import { useSessionStore } from '@/features/auth/stores/session';

describe('ingestion list error/recovery (mock)', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
  });

  it('fails once then recovers on retry', async () => {
    const api = createMockMdmsApi({ failListOnce: true, latencyMs: 0 });
    resetApiForTests(api);

    const session = useSessionStore();
    await session.signIn(api, 'int', 'Password1!');

    await expect(api.listImd({ page: 1, size: 25 })).rejects.toBeInstanceOf(ApiError);

    const page = await api.listImd({ page: 1, size: 25 });
    expect(page.total).toBeGreaterThan(0);
    expect(page.items[0]?.id).toBeTruthy();
  });

  it('filters by status without inventing rows', async () => {
    const api = createMockMdmsApi({ latencyMs: 0 });
    await useSessionStore().signIn(api, 'adm', 'Password1!');
    const held = await api.listImd({ page: 1, size: 25, status: 'Held' });
    expect(held.items.every((r) => r.status === 'Held')).toBe(true);
  });
});
