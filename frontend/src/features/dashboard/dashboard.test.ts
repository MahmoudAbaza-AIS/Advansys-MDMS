import { describe, expect, it, vi } from 'vitest';
import { flushPromises } from '@vue/test-utils';
import DashboardView from './views/DashboardView.vue';
import { mountView } from '@/test/mountView';
import { createDashboardFixture } from '@/mocks/data';

describe('Dashboard (prototype KPIs on GET /dashboard?days=30)', () => {
  it('requests 30 days and shows the six prototype KPIs from the API', async () => {
    const getDashboard = vi.fn(async () => createDashboardFixture());
    const { wrapper } = await mountView(DashboardView, { api: { getDashboard } });
    expect(getDashboard).toHaveBeenCalledWith(30, expect.anything());
    const kpis = wrapper.find('[data-testid="kpis"]').findAll('.kpi');
    expect(kpis).toHaveLength(6);
    const text = kpis.map((k) => k.text());
    expect(text[0]).toContain('Electricity D-1 final');
    expect(text[0]).toContain('96.1%');
    expect(text[1]).toContain('97.2%');
    expect(text[2]).toContain('12');
    expect(text[2]).toContain('5 errors · 7 warnings');
    expect(text[3]).toContain('5');
    expect(text[4]).toContain('93.5%');
    expect(text[5]).toContain('1,805');
  });

  it('lists open exceptions by rule with names and districts, and shows two charts', async () => {
    const { wrapper } = await mountView(DashboardView);
    expect(wrapper.text()).toContain('Interval vs register consistency');
    expect(wrapper.text()).toContain('Demo district 01');
    expect(wrapper.findAll('.echart-stub')).toHaveLength(2);
  });

  it('hides recent activity without audit.view and does not call the audit API', async () => {
    const listAudit = vi.fn();
    const { wrapper } = await mountView(DashboardView, { user: { permissions: ['report.view'] }, api: { listAudit } });
    expect(listAudit).not.toHaveBeenCalled();
    expect(wrapper.text()).toContain('Recent activity needs the audit permission.');
  });

  it('shows an error with retry and recovers', async () => {
    let fail = true;
    const getDashboard = vi.fn(async () => {
      if (fail) {
        fail = false;
        const { ApiError } = await import('@/shared/api/errors');
        throw new ApiError({ kind: 'server', message: 'down', status: 503, correlationId: 'corr-1' });
      }
      return createDashboardFixture();
    });
    const { wrapper } = await mountView(DashboardView, { api: { getDashboard } });
    expect(wrapper.text()).toContain('corr-1');
    await wrapper.find('button.btn.pri').trigger('click');
    await flushPromises();
    expect(wrapper.find('[data-testid="kpis"]').exists()).toBe(true);
  });

  it('feed controls send 20 messages through the simulator; disabled without ing.reprocess', async () => {
    const send = vi.fn(async (n: number) => n);
    const { wrapper } = await mountView(DashboardView, { sim: { send } });
    const sendBtn = wrapper.findAll('button').find((b) => b.text() === 'Send 20 now')!;
    await sendBtn.trigger('click');
    await flushPromises();
    expect(send).toHaveBeenCalledWith(20);

    const limited = await mountView(DashboardView, { user: { permissions: ['report.view'] } });
    expect(limited.wrapper.findAll('button').find((b) => b.text() === 'Send 20 now')!.attributes('disabled')).toBeDefined();
  });
});
