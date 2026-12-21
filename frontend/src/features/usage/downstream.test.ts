import { describe, expect, it, vi } from 'vitest';
import { flushPromises } from '@vue/test-utils';
import { mountView } from '@/test/mountView';
import { useDialogs } from '@/shared/dialogs/dialogs';
import type { Paged } from '@/shared/api/types';
import UsageView from './views/UsageView.vue';
import UsageDialog from './UsageDialog.vue';
import { queueAllCalculated, retryAllFailedDeliveries } from './bulk';
import BillingDeliveryView from '@/features/billing/views/BillingDeliveryView.vue';
import OperationsView from '@/features/operations/views/OperationsView.vue';
import SyncDialog from '@/features/operations/SyncDialog.vue';
import ReportsView from '@/features/reports/views/ReportsView.vue';
import { createMockMdmsApi } from '@/mocks/adapter';

vi.mock('primevue/useconfirm', () => ({ useConfirm: () => ({ require: (o: { accept: () => void }) => o.accept() }) }));

const paged = <T,>(items: T[]): Paged<T> => ({ items, total: items.length, page: 1, size: 25 });

describe('Usage (usage requests, transactions and outbox)', () => {
  it('lists requests and transactions from the API and opens the transaction dialog', async () => {
    const api = createMockMdmsApi();
    const listUsage = vi.fn(api.listUsage);
    const listUsageRequests = vi.fn(api.listUsageRequests);
    const { wrapper } = await mountView(UsageView, { api: { listUsage, listUsageRequests } });
    expect(listUsageRequests).toHaveBeenCalled();
    expect(wrapper.find('[data-testid="usage-requests"]').text()).toContain('UR-000005');
    const table = wrapper.find('[data-testid="usage-table"]').text();
    expect(table).toContain('UT-000001');
    expect(table).toContain('Calculated');
    expect(table).toContain('Held');
    await wrapper.findAll('[data-testid="usage-table"] tbody tr')[0]!.trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'usage', key: '1' });
  });

  it('submits a batch calculation and validates the period', async () => {
    const requestUsage = vi.fn(async () => ({
      id: 9, requestNo: 'UR-9', spNo: null, serviceType: null, periodStart: '2026-01-01', periodEnd: '2026-01-31', autoQueue: false, status: 'NEW',
      requestedBy: 'adm', requestedAtUtc: '2026-02-01T00:00:00Z', finishedAtUtc: null, txnCount: 0, heldCount: 0, errorText: null,
    }));
    const { wrapper } = await mountView(UsageView, { api: { requestUsage } });
    await wrapper.find('select[name="scope"]').setValue('one');
    await wrapper.find('[data-testid="usage-calc"]').trigger('submit');
    expect(wrapper.find('[data-testid="usage-calc-error"]').text()).toContain('Enter a service point');
    expect(requestUsage).not.toHaveBeenCalled();

    await wrapper.find('select[name="scope"]').setValue('W');
    await wrapper.find('input[name="from"]').setValue('2026-01-01');
    await wrapper.find('input[name="to"]').setValue('2026-04-30');
    await wrapper.find('[data-testid="usage-calc"]').trigger('submit');
    expect(wrapper.find('[data-testid="usage-calc-error"]').text()).toContain('at most 62 days');

    await wrapper.find('input[name="to"]').setValue('2026-01-31');
    await wrapper.find('[data-testid="usage-calc"]').trigger('submit');
    await flushPromises();
    expect(requestUsage).toHaveBeenCalledWith({ spNo: null, serviceType: 'W', periodStart: '2026-01-01', periodEnd: '2026-01-31', autoQueue: false });
  });

  it('shows the proposed peak window and sends all calculated transactions one by one', async () => {
    const queueUsage = vi.fn(async () => true);
    const { wrapper } = await mountView(UsageView, { api: { queueUsage } });
    expect(wrapper.find('[data-testid="usage-settings"]').text()).toContain('17:00–22:00');
    await wrapper.find('[data-testid="usage-send-all"]').trigger('click');
    await flushPromises();
    expect(queueUsage).toHaveBeenCalledTimes(1);
    expect(queueUsage).toHaveBeenCalledWith(1);
  });

  it('hides calculation and sending without the permissions', async () => {
    const { wrapper } = await mountView(UsageView, { user: { permissions: ['usage.view'] } });
    expect((wrapper.find('[data-testid="usage-calculate"]').element as HTMLButtonElement).disabled).toBe(true);
    expect(wrapper.find('[data-testid="usage-send-all"]').exists()).toBe(false);
  });
});

describe('bulk actions through per-item endpoints', () => {
  it('queues each calculated transaction and retries each failed delivery', async () => {
    const queueUsage = vi.fn(async () => true);
    const retryOutbox = vi.fn(async () => true);
    await mountView(UsageView, { api: { queueUsage, retryOutbox } });
    expect(await queueAllCalculated()).toMatchObject({ done: 1, failed: 0 });
    expect(await retryAllFailedDeliveries()).toMatchObject({ done: 1, failed: 0 });
    expect(retryOutbox).toHaveBeenCalledWith(31);
  });

  it('counts failures without stopping', async () => {
    const queueUsage = vi.fn(async () => {
      throw new Error('blocked');
    });
    await mountView(UsageView, { api: { queueUsage } });
    expect(await queueAllCalculated()).toMatchObject({ done: 0, failed: 1 });
  });
});

describe('Usage transaction dialog', () => {
  it('shows determinants, issues, devices, the proposed payload and queues the transaction', async () => {
    const queueUsage = vi.fn(async () => true);
    const { wrapper } = await mountView(UsageDialog, { props: { entryKey: '1' }, api: { queueUsage } });
    expect(wrapper.find('[data-testid="usage-determinants"]').text()).toContain('KWH_PEAK');
    expect(wrapper.find('[data-testid="usage-payload"]').text()).toContain('PROPOSED, Q-06');
    expect(wrapper.find('.echart-stub').attributes('aria-label')).toContain('kWh');
    await wrapper.find('[data-testid="usage-send"]').trigger('click');
    await flushPromises();
    expect(queueUsage).toHaveBeenCalledWith(1);
  });

  it('shows eligibility issues of a held transaction and disables sending', async () => {
    const { wrapper } = await mountView(UsageDialog, { props: { entryKey: '2' } });
    expect(wrapper.find('[data-testid="usage-issues"]').text()).toContain('No measurement');
    expect((wrapper.find('[data-testid="usage-send"]').element as HTMLButtonElement).disabled).toBe(true);
  });

  it('uses the payload returned by GET /usage/{id}/payload when present', async () => {
    const getUsagePayload = vi.fn(async () => ({ usageTxnId: 1, txnNo: 'UT-000001', status: 'CALCULATED', stored: false, contract: 'PROPOSED (Q-06)', payload: { contract: 'server-contract' } }));
    const { wrapper } = await mountView(UsageDialog, { props: { entryKey: '1' }, api: { getUsagePayload } });
    const text = wrapper.find('[data-testid="usage-payload"]').text();
    expect(text).toContain('server-contract');
    expect(text).not.toContain('usageTxnId');
  });

  it('retries a failed delivery', async () => {
    const retryOutbox = vi.fn(async () => true);
    const { wrapper } = await mountView(UsageDialog, { props: { entryKey: '3' }, api: { retryOutbox } });
    expect(wrapper.find('[data-testid="usage-deliveries"]').text()).toContain('HTTP 503');
    await wrapper.find('[data-testid="usage-send"]').trigger('click');
    await flushPromises();
    expect(retryOutbox).toHaveBeenCalledWith(31);
  });
});

describe('Billing delivery monitor (GET /outbox)', () => {
  it('lists deliveries and retries a failed one', async () => {
    const retryOutbox = vi.fn(async () => true);
    const { wrapper } = await mountView(BillingDeliveryView, { api: { retryOutbox } });
    const text = wrapper.find('[data-testid="billing-table"]').text();
    expect(text).toContain('SP-E-000003');
    expect(text).toContain('BIL-0001');
    expect(wrapper.find('[data-testid="billing-retry-32"]').exists()).toBe(false);
    await wrapper.find('[data-testid="billing-retry-31"]').trigger('click');
    await flushPromises();
    expect(retryOutbox).toHaveBeenCalledWith(31);
  });
});

describe('Interfaces', () => {
  it('shows interface cards from /admin/interfaces and the message log with filters', async () => {
    const api = createMockMdmsApi();
    const listInterfaceMessages = vi.fn(api.listInterfaceMessages);
    const { wrapper } = await mountView(OperationsView, { api: { listInterfaceMessages } });
    const cards = wrapper.find('[data-testid="interface-cards"]').text();
    for (const code of ['IF-01', 'IF-02', 'IF-03', 'IF-04', 'IF-05']) expect(cards).toContain(code);
    expect(wrapper.find('[data-testid="interface-messages"]').text()).toContain('District is required');
    await wrapper.find('[data-testid="if-IF-03"] button.linkbtn').trigger('click');
    await new Promise((r) => setTimeout(r, 10));
    await flushPromises();
    expect(listInterfaceMessages).toHaveBeenLastCalledWith(expect.objectContaining({ interfaceCode: 'IF-03' }), expect.anything());
  });

  it('opens the IF-03 sync dialog and retries failed IF-04 deliveries', async () => {
    const retryOutbox = vi.fn(async () => true);
    const { wrapper } = await mountView(OperationsView, { api: { retryOutbox } });
    await wrapper.find('[data-testid="if-sync"]').trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'sync' });
    await wrapper.find('[data-testid="if-retry"]').trigger('click');
    await flushPromises();
    expect(retryOutbox).toHaveBeenCalledWith(31);
  });

  it('labels the sync sample as demo and posts it to /sync/master-data', async () => {
    const syncMasterData = vi.fn(async (input: { messageRef: string }) => ({ messageRef: input.messageRef, corrId: 'c-1', created: 2, updated: 0, unchanged: 0, rejected: 1, items: [{ entity: 'service_point', key: 'SP-DEMO-9002', outcome: 'REJECTED', errors: [{ field: 'districtCode', code: 'required', message: 'Required' }] }] }));
    const { wrapper } = await mountView(SyncDialog, { props: { entryKey: 'IF-03' }, api: { syncMasterData } });
    expect(wrapper.text()).toContain('DEMO');
    await wrapper.find('[data-testid="sync-payload"]').setValue('{not json');
    await wrapper.find('[data-testid="sync-run"]').trigger('click');
    expect(wrapper.text()).toContain('not valid JSON');
    await wrapper.find('[data-testid="sync-payload"]').setValue(JSON.stringify({ messageRef: 'SYNC-DEMO-001', accounts: [], servicePoints: [], devices: [] }));
    await wrapper.find('[data-testid="sync-run"]').trigger('click');
    await flushPromises();
    expect(syncMasterData).toHaveBeenCalledWith(expect.objectContaining({ messageRef: 'SYNC-DEMO-001' }));
    expect(wrapper.find('[data-testid="sync-result"]').text()).toContain('SP-DEMO-9002');
  });
});

describe('Reports', () => {
  it('shows all six reports and loads completeness with a chart', async () => {
    const reportCompleteness = vi.fn(async () => [{ date: '2026-12-15', serviceType: 'E' as const, expectedChannelDays: 10, receivedChannelDays: 9, finalChannelDays: 8, completenessPct: 80 }]);
    const { wrapper } = await mountView(ReportsView, { api: { reportCompleteness } });
    expect(wrapper.findAll('[data-testid="report-select"] option')).toHaveLength(6);
    expect(reportCompleteness).toHaveBeenCalled();
    expect(wrapper.find('[data-testid="report-table"]').text()).toContain('80');
    expect(wrapper.find('.echart-stub').exists()).toBe(true);
  });

  it('uses the validation and ageing reports for the exception summary', async () => {
    const reportValidation = vi.fn(async () => [{ ruleCode: 'MISS', severity: 'ERROR', raised: 6, openCount: 2, resolved: 3, waived: 1 }]);
    const { wrapper } = await mountView(ReportsView, { api: { reportValidation } });
    await wrapper.find('[data-testid="report-select"]').setValue('excsum');
    await flushPromises();
    expect(reportValidation).toHaveBeenCalled();
    expect(wrapper.find('[data-testid="report-table"]').text()).toContain('MISS');
  });

  it('reads inventory, interface activity and estimated/edited rows from their report endpoints', async () => {
    const reportMeterInventory = vi.fn(async () => [{ serviceType: 'E' as const, configCode: 'ELEC-3P', manufacturer: 'ExampleCo', model: 'X3', installed: 4, inStock: 1, removed: 0, faulty: 0, retired: 0, total: 5 }]);
    const reportInterfaceActivity = vi.fn(async () => [{ interfaceCode: 'IF-09', name: 'Test interface', messages: 7, accepted: 6, rejected: 1, duplicate: 0, delivered: 0, failed: 0 }]);
    const reportEstimatedEdited = vi.fn(async () => [{ meterNo: 'EM900009', channelCode: 'E_AI', readDate: '2026-11-02', estimatedCount: 3, editedCount: 0, estMethod: 'INTERP', status: 'FINAL', versionNo: 2 }]);
    const { wrapper } = await mountView(ReportsView, { api: { reportMeterInventory, reportInterfaceActivity, reportEstimatedEdited } });
    await wrapper.find('[data-testid="report-select"]').setValue('inventory');
    await flushPromises();
    expect(wrapper.find('[data-testid="report-table"]').text()).toContain('ELEC-3P');
    await wrapper.find('[data-testid="report-select"]').setValue('ifact');
    await flushPromises();
    expect(wrapper.find('[data-testid="report-table"]').text()).toContain('IF-09');
    await wrapper.find('[data-testid="report-select"]').setValue('ested');
    await flushPromises();
    expect(wrapper.find('[data-testid="report-table"]').text()).toContain('INTERP');
    expect(wrapper.find('[data-testid="report-derived"]').exists()).toBe(false);
  });

  it('derives missing report endpoints from existing data and marks them as derived', async () => {
    const { wrapper } = await mountView(ReportsView);
    await wrapper.find('[data-testid="report-select"]').setValue('inventory');
    await flushPromises();
    expect(wrapper.find('[data-testid="report-derived"]').exists()).toBe(true);
    expect(wrapper.find('[data-testid="report-table"]').text()).toContain('EM'.length ? 'ExampleCo' : '');
    await wrapper.find('[data-testid="report-select"]').setValue('ested');
    await flushPromises();
    const dates = wrapper.findAll('input[type="date"]');
    await dates[0]!.setValue('2026-11-01');
    await dates[1]!.setValue('2026-11-30');
    await flushPromises();
    expect(wrapper.find('[data-testid="report-table"]').text()).toContain('EM100001');
  });

  it('shows consumption by district with units', async () => {
    const { wrapper } = await mountView(ReportsView);
    await wrapper.find('[data-testid="report-select"]').setValue('consumption');
    await flushPromises();
    const text = wrapper.find('[data-testid="report-result"]').text();
    expect(text).toContain('Heliopolis');
    expect(text).toContain('kWh');
    expect(text).toContain('m³');
  });
});

describe('no fixture data', () => {
  it('renders empty lists when the API returns nothing', async () => {
    const { wrapper } = await mountView(UsageView, { api: { listUsage: async () => paged([]), listUsageRequests: async () => paged([]) } });
    expect(wrapper.find('[data-testid="usage-table"]').text()).not.toContain('UT-');
  });
});
