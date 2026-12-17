import { describe, expect, it, vi } from 'vitest';
import { flushPromises } from '@vue/test-utils';
import { mountView } from '@/test/mountView';
import { useDialogs } from '@/shared/dialogs/dialogs';
import type {
  DeviceEvent, ExceptionDetail, ExceptionFull, ImdDetail, ImdDto, MeasurementDay, MeasurementDetail, Paged, RemoteCommand, Rule, RuleSet, TrialResult,
} from '@/shared/api/types';
import { parseUpload } from '@/features/ingestion/composeDraft';
import IngestionView from '@/features/ingestion/views/IngestionView.vue';
import ImdDialog from '@/features/ingestion/ImdDialog.vue';
import MeasurementsView from './views/MeasurementsView.vue';
import MeasurementDialog from './MeasurementDialog.vue';
import ExceptionsView from '@/features/exceptions/views/ExceptionsView.vue';
import ExceptionDialog from '@/features/exceptions/ExceptionDialog.vue';
import VeeRuleSetsView from '@/features/vee/views/VeeRuleSetsView.vue';
import EventsView from '@/features/meter-operations/views/EventsView.vue';
import CommandsView from '@/features/meter-operations/views/CommandsView.vue';

const paged = <T,>(items: T[], total = items.length): Paged<T> => ({ items, total, page: 1, size: 25 });
const wait = async () => {
  await new Promise((r) => setTimeout(r, 10));
  await flushPromises();
};

const day = (over: Partial<MeasurementDay> = {}): MeasurementDay => ({
  id: 1, mcId: 11, mcCode: 'EM100001-E_AI', meterNo: 'EM100001', channelCode: 'E_AI', uomCode: 'kWh', channelKind: 'I', readDate: '2026-12-15', status: 'PENDING',
  versionNo: 2, totalValue: 0.75, intervalCount: 4, missingCount: 1, estimatedCount: 0, editedCount: 0, rejectedCount: 0, ruleSetVersion: 3, isRollover: false, ...over,
});
const detail = (over: Partial<MeasurementDetail> = {}): MeasurementDetail => ({
  day: day(),
  timeZone: 'Africa/Cairo',
  expectedIntervals: 4,
  intervals: [0, 1, 2, 3].map((i) => ({ seq: i + 1, startUtc: `2026-12-14T22:${String(i * 15).padStart(2, '0')}:00Z`, startLocal: '', value: i === 2 ? null : 0.25, quality: i === 2 ? 'P' : 'V' })),
  register: null,
  history: [],
  exceptions: [{ id: 7, exceptionNo: 'EXC-7', ruleCode: 'MISS', severity: 'ERROR', status: 'OPEN', isBlocking: true, message: '1 missing' }],
  ...over,
});
const exc = (over: Partial<ExceptionFull> = {}): ExceptionFull => ({
  id: 7, exceptionNo: 'EXC-7', ruleCode: 'MISS', severity: 'ERROR', status: 'OPEN', isBlocking: true, meterNo: 'EM100001', mcId: 11, readDate: '2026-12-15', message: '1 missing',
  detail: 'interval 3', assignedTo: null, ruleSetVersion: 3, resolutionCode: null, createdAtUtc: new Date(Date.now() - 3 * 86_400_000).toISOString(), resolvedAtUtc: null, rowVersion: 1,
  imdId: 99, serviceType: 'E', spNo: 'SP-E-000001', ruleName: 'Missing intervals', ruleDescription: 'Gaps up to maxInterp are estimated.', resolutionNote: null, ...over,
});
const imd = (over: Partial<ImdDto> = {}): ImdDto => ({
  id: 99, hesBatchId: 500, readDate: '2026-12-15', batchRef: 'MSG-1', corrId: 'c-1', sourceSystem: 'HES', meterNo: 'EM100001', channelCode: 'E_AI', mcId: 11, uomCode: 'kWh',
  status: 'HELD', errorText: null, receivedAtUtc: '2026-12-15T23:00:00Z', processedAtUtc: null, ruleSetVersion: 3, measurementVersion: 2, reprocessCount: 0, ...over,
});

describe('upload parser (prototype parseUpload format)', () => {
  it('groups CSV rows by msg_id, splits values on ; and keeps empty as missing', () => {
    const msgs = parseUpload('msg_id,meter_id,date,channel,uom,values,reading\nM1,EM1,2026-12-15,E_AI,kWh,1;;2,\nM1,EM1,2026-12-15,E_AI_REG,kWh,,10.5\nM2,EM2,2026-12-15,E_AI,kWh,3,\n');
    expect(msgs).toHaveLength(2);
    expect(msgs[0]!.channels[0]!.values).toEqual([1, null, 2]);
    expect(msgs[0]!.channels[1]!.reading).toBe(10.5);
  });
  it('accepts a JSON object or array and rejects a CSV without the required header', () => {
    expect(parseUpload('{"msgId":"A","meterId":"E","date":"2026-12-15","channels":[]}')).toHaveLength(1);
    expect(() => parseUpload('meter_id,date\nE,2026-12-15')).toThrow(/msg_id/);
  });
});

describe('Ingestion', () => {
  it('Live tab shows today counts and the message log; a log row opens the message dialog', async () => {
    const { wrapper } = await mountView(IngestionView, {
      api: {
        ingestionToday: async () => ({ outcomes: [{ status: 'ACCEPTED', count: 120 }, { status: 'REJECTED', count: 3 }], imdInError: 4 }),
        listInterfaceMessages: async () => paged([{ id: 1, interfaceCode: 'HES_IN', messageRef: 'MSG-1', corrId: 'c-1', direction: 'IN', outcome: 'ACCEPTED', entityType: null, entityRef: null, errorText: null, actor: null, createdAtUtc: '2026-12-16T08:00:00Z' }]),
      },
    });
    const live = wrapper.find('[data-testid="ing-live"]');
    expect(live.text()).toContain('120');
    expect(live.text()).toContain('4');
    await live.find('tbody tr').trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'message', key: 'MSG-1' });
  });

  it('Upload sends parsed messages through the simulator inject endpoint and lists the result per message', async () => {
    const inject = vi.fn(async () => [{ index: 0, msgId: 'M1', outcome: 'Sent' as const, errors: [], corrId: 'x' }]);
    const { wrapper } = await mountView(IngestionView, { route: '/ingestion?tab=upload', sim: { enabled: true, inject } });
    await wrapper.find('[data-testid="upload-text"]').setValue('msg_id,meter_id,date,channel,uom,values\nM1,EM1,2026-12-15,E_AI,kWh,1;2\n');
    await wrapper.find('[data-testid="upload-process"]').trigger('click');
    await flushPromises();
    expect(inject).toHaveBeenCalledWith([expect.objectContaining({ msgId: 'M1', meterId: 'EM1' })]);
    expect(wrapper.find('[data-testid="upload-results"]').text()).toContain('Sent');
  });

  it('Compose generates a message with a defect and sends the edited JSON', async () => {
    const compose = vi.fn(async () => ({ message: { msgId: 'C1', meterId: 'EM100001', date: '2026-12-15', channels: [] }, defect: 'spike' }));
    const inject = vi.fn(async () => [{ index: 0, msgId: 'C1', outcome: 'Rejected' as const, errors: ['meter unknown'], corrId: null }]);
    const { wrapper } = await mountView(IngestionView, { route: '/ingestion?tab=compose', sim: { enabled: true, compose, inject } });
    await wrapper.find('select[name="defect"]').setValue('Spike');
    await wrapper.find('[data-testid="compose-generate"]').trigger('click');
    await flushPromises();
    expect(compose).toHaveBeenCalledWith('EM100001', expect.any(String), 'Spike');
    expect((wrapper.find('[data-testid="compose-json"]').element as HTMLTextAreaElement).value).toContain('"msgId": "C1"');
    await wrapper.find('[data-testid="compose-send"]').trigger('click');
    await flushPromises();
    expect(wrapper.find('[data-testid="compose-result"]').text()).toContain('meter unknown');
  });

  it('IMD tab reprocesses all messages in error', async () => {
    const reprocess = vi.fn(async () => 2);
    const { wrapper } = await mountView(IngestionView, {
      route: '/ingestion?tab=imd',
      user: { permissions: ['ing.view', 'ing.reprocess'] },
      api: { listImd: async () => paged([imd()]), imdInError: async () => [{ id: 500, readDate: '2026-12-15' }, { id: 501, readDate: '2026-12-15' }], reprocess },
    });
    expect(wrapper.find('[data-testid="imd-table"]').text()).toContain('EM100001');
    await wrapper.find('[data-testid="reprocess-all"]').trigger('click');
    await flushPromises();
    expect(reprocess).toHaveBeenCalledWith([{ id: 500, readDate: '2026-12-15' }, { id: 501, readDate: '2026-12-15' }], expect.any(String));
  });

  it('IMD dialog shows the processing history and reprocesses the landing message', async () => {
    const d: ImdDetail = { imd: imd(), landing: null, raw: [{ seq: 1, value: 1 }, { seq: 2, value: null }], rawRegister: null, history: [imd(), imd({ id: 98, status: 'FAILED', errorText: 'unknown meter' })], exceptions: [] };
    const reprocess = vi.fn(async () => 1);
    const { wrapper } = await mountView(ImdDialog, { props: { entryKey: '99|2026-12-15' }, user: { permissions: ['ing.view', 'ing.reprocess'] }, api: { getImd: async () => d, reprocess } });
    expect(wrapper.text()).toContain('unknown meter');
    await wrapper.find('[data-testid="imd-reprocess"]').trigger('click');
    await flushPromises();
    expect(reprocess).toHaveBeenCalledWith([{ id: 500, readDate: '2026-12-15' }], expect.any(String));
  });
});

describe('Measurements', () => {
  it('defaults to yesterday, main channels, and offers the Missing status', async () => {
    const searchMeasurementsFull = vi.fn(async () => paged([{ ...day(), status: 'MISSING', versionNo: 0 }]));
    const { wrapper } = await mountView(MeasurementsView, { api: { searchMeasurementsFull } });
    expect(searchMeasurementsFull).toHaveBeenCalledWith(expect.objectContaining({ channel: 'primary', from: expect.any(String) }), expect.anything());
    expect(wrapper.find('[data-testid="meas-summary"]').text()).toContain('Missing');
    await wrapper.find('[data-testid="meas-table"] tbody tr').trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'measurement', key: '11|2026-12-15' });
  });

  it('editor saves a correction with a reason, estimates by method, and accepts or rejects the day', async () => {
    const editIntervals = vi.fn(async () => 3);
    const estimateIntervals = vi.fn(async () => 3);
    const rejectDay = vi.fn(async () => 3);
    const { wrapper } = await mountView(MeasurementDialog, {
      props: { entryKey: '11|2026-12-15' },
      user: { permissions: ['meas.view', 'meas.edit'] },
      api: { getMeasurement: async () => detail(), listDevices: async () => paged([]), editIntervals, estimateIntervals, rejectDay },
    });
    expect(wrapper.find('[data-testid="day-status"]').text()).toBe('Held');
    // a reason is required
    await wrapper.find('[data-testid="estimate"]').trigger('click');
    expect(estimateIntervals).not.toHaveBeenCalled();
    await wrapper.find('input[name="reason"]').setValue('gap fill');
    await wrapper.find('select[name="method"]').setValue('HIST');
    await wrapper.find('[data-testid="estimate"]').trigger('click');
    await flushPromises();
    expect(estimateIntervals).toHaveBeenCalledWith(11, '2026-12-15', 2, 'gap fill', 'HIST');

    await wrapper.find('input[name="reason"]').setValue('meter swap');
    await wrapper.findAll('[data-testid="meas-actions"] button').find((b) => b.text() === 'Edit values')!.trigger('click');
    await wrapper.find('input[aria-label="Total 3"]').setValue('0.3');
    await wrapper.find('[data-testid="save-correction"]').trigger('click');
    await flushPromises();
    expect(editIntervals).toHaveBeenCalledWith(11, '2026-12-15', 2, [{ seq: 3, value: 0.3 }], 'meter swap');

    await wrapper.find('input[name="reason"]').setValue('bad data');
    await wrapper.find('[data-testid="reject"]').trigger('click');
    await flushPromises();
    expect(rejectDay).toHaveBeenCalledWith(11, '2026-12-15', 2, 'bad data');
  });

  it('editor is read-only without meas.edit and says when no data was received', async () => {
    const { wrapper } = await mountView(MeasurementDialog, { props: { entryKey: '11|2026-12-15' }, user: { permissions: ['meas.view'] }, api: { getMeasurement: async () => detail() } });
    expect(wrapper.find('[data-testid="meas-actions"]').exists()).toBe(false);
    const { ApiError } = await import('@/shared/api/errors');
    const missing = await mountView(MeasurementDialog, {
      props: { entryKey: '11|2026-12-15' },
      api: { getMeasurement: async () => { throw new ApiError({ kind: 'not_found', message: 'x', status: 404 }); } },
    });
    expect(missing.wrapper.text()).toContain('No data was received');
  });
});

describe('Exceptions', () => {
  it('queue filters active by default, shows age, and bulk-assigns to a listed assignee', async () => {
    const listExceptions = vi.fn(async () => paged([exc()]));
    const assignExceptions = vi.fn(async () => 1);
    const { wrapper } = await mountView(ExceptionsView, {
      user: { permissions: ['exc.view', 'exc.assign', 'exc.work'] },
      api: { listExceptions, assignExceptions, listAssignees: async () => [{ username: 'dqa', displayName: 'Data Quality' }] },
    });
    expect(listExceptions).toHaveBeenCalledWith(expect.objectContaining({ openOnly: true }), expect.anything());
    expect(wrapper.find('[data-testid="exc-table"]').text()).toContain('3 d');
    await wrapper.find('[data-testid="exc-table"] tbody input[type="checkbox"]').setValue(true);
    await wrapper.find('[data-testid="exc-bulk"] select').setValue('dqa');
    await wrapper.find('[data-testid="exc-assign"]').trigger('click');
    await flushPromises();
    expect(assignExceptions).toHaveBeenCalledWith([7], 'dqa');
  });

  it('"Assigned to me" sends assignedTo=me', async () => {
    const listExceptions = vi.fn(async () => paged<ExceptionFull>([]));
    const { wrapper } = await mountView(ExceptionsView, { api: { listExceptions } });
    await wrapper.find('input[type="checkbox"][true-value="1"]').setValue(true);
    await wait();
    expect(listExceptions).toHaveBeenLastCalledWith(expect.objectContaining({ assignedTo: 'me' }), expect.anything());
  });

  it('work panel hides "No change needed" while held and requires a note to reject', async () => {
    const d: ExceptionDetail = { exception: exc(), history: [{ action: 'CREATE', fromStatus: null, toStatus: 'OPEN', note: null, username: 'system', atUtc: '2026-12-15T23:00:00Z' }] };
    const exceptionAction = vi.fn(async () => 'RESOLVED');
    const { wrapper } = await mountView(ExceptionDialog, {
      props: { entryKey: 'EXC-7' },
      user: { permissions: ['exc.view', 'exc.work', 'meas.view', 'ing.reprocess'] },
      api: { listExceptions: async () => paged([exc()]), getException: async () => d, getMeasurement: async () => detail(), exceptionAction },
    });
    const options = wrapper.findAll('select[name="resolution"] option').map((o) => o.attributes('value'));
    expect(options).toEqual(['ACCEPTED', 'ESTIMATED', 'EDITED', 'REJECTED', 'REPROCESSED', 'REJECTED_AT_SOURCE']);
    expect(wrapper.text()).toContain('Gaps up to maxInterp');
    await wrapper.find('select[name="resolution"]').setValue('REJECTED');
    await wrapper.find('[data-testid="exc-resolve"]').trigger('click');
    expect(exceptionAction).not.toHaveBeenCalled();
    await wrapper.find('input[name="note"]').setValue('meter faulty');
    await wrapper.find('[data-testid="exc-resolve"]').trigger('click');
    await flushPromises();
    expect(exceptionAction).toHaveBeenCalledWith(7, 1, 'RESOLVE', 'REJECTED', 'meter faulty');
  });
});

describe('VEE rules', () => {
  const sets: RuleSet[] = [{ id: 3, versionNo: 3, status: 'ACTIVE', changeReason: 'Prototype seed', createdBy: 'setup', createdAtUtc: '2026-12-01T00:00:00Z', activatedAtUtc: '2026-12-01T00:00:00Z', activatedBy: 'setup', rowVersion: 1 }];
  const rules: Rule[] = [
    { id: 1, ruleCode: 'DEV', name: 'Device known', description: null, sequenceNo: 1, serviceType: 'A', channelKind: 'I', severity: 'ERROR', isEnabled: true, isLocked: true, stopsChain: true, params: '{}' },
    { id: 6, ruleCode: 'SPK', name: 'Spike', description: null, sequenceNo: 6, serviceType: 'A', channelKind: 'I', severity: 'WARNING', isEnabled: true, isLocked: false, stopsChain: false, params: '{"factor":8}' },
  ];

  it('locks DEV, versions an edit with a reason (draft → rules → activate) and runs the rule test with a scenario', async () => {
    const createRuleDraft = vi.fn(async () => 4);
    const listRuleSets = vi.fn(async () => (createRuleDraft.mock.calls.length === 0 ? sets : [...sets, { ...sets[0]!, id: 4, versionNo: 4, status: 'DRAFT', rowVersion: 1 }]));
    const updateRules = vi.fn(async () => 2);
    const activateRuleSet = vi.fn(async () => 3);
    const trial: TrialResult = { ruleSetVersion: 3, meterNo: 'EM100001', date: '2026-12-15', landingId: null, persisted: false, channels: [{ channelCode: 'E_AI', outcome: 'FINAL', total: 24, estimated: 0, rejected: 0, missing: 0, findings: [{ ruleCode: 'SPK', severity: 'WARNING', blocking: false, message: 'spike', detail: null }], intervals: [], trace: [{ ruleCode: 'SPK', outcome: 'WARNING' }], estimationMethod: null }] };
    const testRules = vi.fn(async () => trial);
    const { wrapper } = await mountView(VeeRuleSetsView, {
      user: { permissions: ['vee.view', 'vee.config'] },
      api: { listRuleSets, getRules: async () => rules, createRuleDraft, updateRules, activateRuleSet, testRules },
    });
    expect((wrapper.find('[data-testid="toggle-DEV"]').element as HTMLInputElement).disabled).toBe(true);
    await wrapper.find('[data-testid="edit-SPK"]').trigger('click');
    await wrapper.find('input[name="param-factor"]').setValue('6');
    await wrapper.find('[data-testid="rule-save"]').trigger('click');
    expect(createRuleDraft).not.toHaveBeenCalled();
    await wrapper.find('[data-testid="rule-form"] input[name="reason"]').setValue('fewer false spikes');
    await wrapper.find('[data-testid="rule-save"]').trigger('click');
    await flushPromises();
    expect(createRuleDraft).toHaveBeenCalledWith('fewer false spikes');
    expect(updateRules).toHaveBeenCalledWith(4, 1, [expect.objectContaining({ ruleCode: 'SPK', params: '{"factor":6}' })]);
    expect(activateRuleSet).toHaveBeenCalledWith(4, 2);

    await wrapper.find('select[name="scenario"]').setValue('spike');
    await wrapper.find('[data-testid="run-test"]').trigger('click');
    await flushPromises();
    expect(testRules).toHaveBeenCalledWith(3, 'EM100001', expect.any(String), 'spike');
    expect(wrapper.find('[data-testid="trial-channel"]').text()).toContain('spike');
  });
});

describe('Device events and remote commands', () => {
  it('acknowledges selected new events', async () => {
    const ev: DeviceEvent = { id: 1, meterNo: 'EM100001', eventRef: 'EV-1', eventCode: 'TAMPER', severity: 'CRITICAL', occurredAtUtc: '2026-12-16T08:00:00Z', receivedAtUtc: '2026-12-16T08:00:01Z', details: null, status: 'NEW', acknowledgedBy: null, acknowledgedAtUtc: null, ackNote: null, corrId: null };
    const acknowledgeEvents = vi.fn(async () => 1);
    const { wrapper } = await mountView(EventsView, { user: { permissions: ['event.view', 'event.ack'] }, api: { listEvents: async () => paged([ev]), acknowledgeEvents } });
    await wrapper.find('[data-testid="events-table"] tbody input[type="checkbox"]').setValue(true);
    await wrapper.find('[data-testid="ack"]').trigger('click');
    await flushPromises();
    expect(acknowledgeEvents).toHaveBeenCalledWith([1], null);
  });

  it('four-eyes: no approve button on my own request, approve on someone else’s', async () => {
    const cmd = (no: string, requestedBy: string): RemoteCommand => ({
      id: Number(no.slice(-1)), commandNo: no, meterNo: 'EM100001', commandType: 'DISCONNECT', reason: 'debt', status: 'PENDING_APPROVAL', requiresApproval: true, requestedBy,
      requestedAtUtc: '2026-12-16T08:00:00Z', approvedBy: null, approvedAtUtc: null, rejectedReason: null, dispatchedAtUtc: null, completedAtUtc: null, resultCode: null, resultText: null,
      expiresAtUtc: '2026-12-17T08:00:00Z', corrId: null, rowVersion: 1,
    });
    const approveCommand = vi.fn(async () => ({ ...cmd('CMD-2', 'ops'), status: 'APPROVED' }));
    const { wrapper } = await mountView(CommandsView, {
      user: { username: 'adm', permissions: ['cmd.view', 'cmd.request', 'cmd.approve'] },
      api: { listCommands: async () => paged([cmd('CMD-1', 'adm'), cmd('CMD-2', 'ops')]), approveCommand },
    });
    expect(wrapper.find('[data-testid="approve-CMD-1"]').exists()).toBe(false);
    await wrapper.find('[data-testid="approve-CMD-2"]').trigger('click');
    await flushPromises();
    expect(approveCommand).toHaveBeenCalledWith(2, 1);
  });
});
