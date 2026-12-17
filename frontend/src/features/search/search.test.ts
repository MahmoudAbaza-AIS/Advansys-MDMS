import { describe, expect, it, vi } from 'vitest';
import { flushPromises } from '@vue/test-utils';
import { defineComponent } from 'vue';
import SearchView from './views/SearchView.vue';
import { mountView } from '@/test/mountView';
import { registerDialog, useDialogs } from '@/shared/dialogs/dialogs';
import type { SearchResult } from '@/shared/api/types';

const result: SearchResult = {
  query: 'EM1000',
  meters: [{ kind: 'meter', id: 7, key: 'EM100001', title: 'EM100001', detail: 'E · M1', status: 'INSTALLED', date: null }],
  servicePoints: [],
  accounts: [],
  exceptions: [{ kind: 'exception', id: 9, key: 'EXC-1', title: 'EXC-1', detail: 'SPK · EM100001', status: 'OPEN', date: '2026-12-15' }],
  imd: [],
  usage: [],
  messages: [],
};

describe('360° search (GET /api/v1/search)', () => {
  it('searches the text from the URL and groups the results', async () => {
    const search = vi.fn(async () => result);
    const { wrapper } = await mountView(SearchView, { api: { search }, route: '/search?q=EM1000' });
    expect(search).toHaveBeenCalledWith('EM1000', 10, expect.anything());
    expect(wrapper.find('[data-testid="search-group-meters"]').text()).toContain('EM100001');
    expect(wrapper.find('[data-testid="search-group-exceptions"]').text()).toContain('EXC-1');
    expect(wrapper.find('[data-testid="search-group-imd"]').exists()).toBe(false);
  });

  it('opens the detail dialog when one is registered for the kind', async () => {
    registerDialog('meter', defineComponent({ template: '<div />' }));
    const { wrapper } = await mountView(SearchView, { api: { search: async () => result }, route: '/search?q=EM1000' });
    await wrapper.find('[data-testid="search-group-meters"] tbody tr').trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'meter', key: 'EM100001' });
  });

  it('falls back to the filtered module list when the kind has no dialog yet', async () => {
    const { wrapper, router } = await mountView(SearchView, { api: { search: async () => result }, route: '/search?q=EM1000' });
    await wrapper.find('[data-testid="search-group-exceptions"] tbody tr').trigger('click');
    await flushPromises();
    expect(router.currentRoute.value.fullPath).toBe('/exceptions?q=EXC-1');
  });

  it('does not call the API for fewer than 2 characters and says nothing was found otherwise', async () => {
    const search = vi.fn(async (q: string) => ({ ...result, query: q, meters: [], exceptions: [] }));
    const short = await mountView(SearchView, { api: { search }, route: '/search?q=E' });
    expect(search).not.toHaveBeenCalled();
    expect(short.wrapper.text()).toContain('Type at least 2 characters.');
    const none = await mountView(SearchView, { api: { search }, route: '/search?q=zzz' });
    expect(none.wrapper.find('[data-testid="search-empty"]').text()).toContain('Nothing found for “zzz”.');
  });

  it('explains PII masking to users without pii.view', async () => {
    const { wrapper } = await mountView(SearchView, { user: { piiVisible: false } });
    expect(wrapper.text()).toContain('personal-data permission');
  });
});
