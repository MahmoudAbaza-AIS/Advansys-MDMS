import { flushPromises, mount } from '@vue/test-utils';
import PrimeVue from 'primevue/config';
import ToastService from 'primevue/toastservice';
import App from './App.vue';

const status = {
  nowUtc: '2026-12-13T10:00:00Z',
  today: '2026-12-13',
  collectingDate: '2026-12-12',
  timeZone: 'Africa/Cairo',
  provider: 'PostgreSql',
  databaseConfigured: true,
  databaseError: null,
  seed: 20261206,
  meters: 2000,
  feed: { running: false, runId: null, planned: 0, remaining: 0 },
  counters: { sent: 1234, defects: 12, late: 3, corrections: 4, duplicates: 2, events: 7, commandsExecuted: 5 },
  settings: {
    ratePerSecond: 5,
    batchSize: 100,
    defectPercent: 10,
    defectTypes: ['Spike'],
    latePercent: 5,
    lateDelayMinutes: 20,
    correctionPercent: 30,
    eventsPerMeterPerDay: 0.02,
    commissionPerDay: 2,
    commandPollSeconds: 5,
    commandFailurePercent: 5,
  },
  backfill: null,
  hesCounts: null,
};

function respond(url: string): unknown {
  if (url.includes('/status')) return status;
  if (url.includes('/scenarios')) return [{ name: 'spike-burst', sends: 'Twenty messages', expectedInMdms: 'SPK' }];
  if (url.includes('/dst-days/')) return [{ date: '2026-04-24', hours: 23, quarterHours: 92, hourly: 23 }];
  if (url.includes('/start')) return { running: true };
  return [];
}

describe('control page', () => {
  const calls: { url: string; method: string }[] = [];

  beforeEach(() => {
    calls.length = 0;
    // jsdom has no ResizeObserver (used by PrimeVue Tabs).
    vi.stubGlobal(
      'ResizeObserver',
      class {
        observe() {}
        unobserve() {}
        disconnect() {}
      },
    );
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        calls.push({ url, method: init?.method ?? 'GET' });
        return new Response(JSON.stringify(respond(url)), { status: 200, headers: { 'Content-Type': 'application/json' } });
      }),
    );
  });

  afterEach(() => vi.unstubAllGlobals());

  it('shows status tiles, scenarios and DST days from the simulator API, and starts the feed', async () => {
    const wrapper = mount(App, { global: { plugins: [PrimeVue, ToastService] } });
    await flushPromises();

    expect(wrapper.find('[data-test="provider"]').text()).toBe('PostgreSql');
    expect(wrapper.find('[data-test="tile-Meters"]').text()).toBe((2000).toLocaleString());
    expect(wrapper.find('[data-test="tile-Sent"]').text()).toBe((1234).toLocaleString());
    expect(wrapper.find('[data-test="scenario-spike-burst"]').exists()).toBe(true);
    expect(wrapper.text()).toContain('2026-04-24 (23 h, 92 quarter-hours)');
    expect(calls.every((c) => c.url.startsWith('api/v1/sim/'))).toBe(true);

    await wrapper.find('[data-test="start"]').trigger('click');
    await flushPromises();
    expect(calls).toContainEqual({ url: 'api/v1/sim/start', method: 'POST' });
    wrapper.unmount();
  });
});
