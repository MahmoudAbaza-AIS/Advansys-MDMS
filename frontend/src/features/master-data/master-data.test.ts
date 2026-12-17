import { describe, expect, it, vi } from 'vitest';
import { flushPromises } from '@vue/test-utils';
import { mountView } from '@/test/mountView';
import { useDialogs } from '@/shared/dialogs/dialogs';
import { dayQuality } from '@/shared/quality';
import type { DeviceDetail, DeviceDto, ImportDetail, InstallationDto, Paged, ServicePointDto } from '@/shared/api/types';
import { fromLocalInput, toLocalInput } from './lookups';
import MetersView from './views/MetersView.vue';
import MeterDialog from './dialogs/MeterDialog.vue';
import InstallForm from './forms/InstallForm.vue';
import ServicePointForm from './forms/ServicePointForm.vue';
import ImportsView from './views/ImportsView.vue';
import ServicePointDialog from './dialogs/ServicePointDialog.vue';

vi.mock('primevue/useconfirm', () => ({ useConfirm: () => ({ require: (o: { accept: () => void }) => o.accept() }) }));

const dev = (over: Partial<DeviceDto> = {}): DeviceDto => ({
  id: 1, meterNo: 'EM100001', serviceType: 'E', configCode: 'ELEC-1P', manufacturer: 'Acme', model: 'M1', serialNo: 'SN1', firmware: null,
  status: 'INSTALLED', source: 'IMPORT', commissionedAtUtc: null, spNo: 'SP-E-000001', rowVersion: 1, d1Status: null, ...over,
});
const paged = <T,>(items: T[]): Paged<T> => ({ items, total: items.length, page: 1, size: 25 });
const inst = (over: Partial<InstallationDto> = {}): InstallationDto => ({
  id: 5, meterNo: 'EM100001', spNo: 'SP-E-000001', eventType: 'INSTALL', effectiveFromUtc: '2026-11-01T00:00:00Z', effectiveToUtc: null, startRead: 0, endRead: null,
  replacedMeterNo: null, installReason: null, removalReason: null, createdBy: 'ops', createdAtUtc: '2026-11-01T00:00:00Z', ...over,
});
const lookups = { getLookups: async () => ({ districts: [{ code: 'D01', name: 'District 1' }], tariffs: [{ code: 'E-RES', name: 'Res' }], configs: [], uoms: [], touSchedules: [], timeZone: 'Africa/Cairo' }), listConfigs: async () => [] };

describe('quality colours', () => {
  it('uses the worst quality of the day: R > P > D > E > V, no data = M', () => {
    const base = { readDate: '2026-12-01', totalValue: 1, status: 'FINAL', missingCount: 0, estimatedCount: 0, editedCount: 0, rejectedCount: 0 };
    expect(dayQuality(base)).toBe('V');
    expect(dayQuality({ ...base, estimatedCount: 2 })).toBe('E');
    expect(dayQuality({ ...base, estimatedCount: 2, editedCount: 1 })).toBe('D');
    expect(dayQuality({ ...base, status: 'PENDING', editedCount: 1 })).toBe('P');
    expect(dayQuality({ ...base, rejectedCount: 1, status: 'PENDING' })).toBe('R');
    expect(dayQuality(undefined)).toBe('M');
  });
});

describe('date-time inputs in the display time zone', () => {
  it('round-trips through Cairo, including the DST start day', () => {
    expect(toLocalInput('2026-12-16T22:30:00Z', 'Africa/Cairo')).toBe('2026-12-17T00:30');
    expect(fromLocalInput('2026-12-17T00:30', 'Africa/Cairo')).toBe('2026-12-16T22:30:00.000Z');
    expect(fromLocalInput('2026-04-24T12:00', 'Africa/Cairo')).toBe('2026-04-24T09:00:00.000Z');
  });
});

describe('Meters list (GET /devices)', () => {
  it('loads with filters, shows D-1 status (missing when none) and opens the 360° dialog', async () => {
    const listDevices = vi.fn(async () => paged([dev(), dev({ id: 2, meterNo: 'EM100002', d1Status: 'FINAL' }), dev({ id: 3, meterNo: 'WM200001', serviceType: 'W', status: 'IN_STOCK', spNo: null })]));
    const { wrapper } = await mountView(MetersView, { api: { listDevices } });
    expect(listDevices).toHaveBeenCalledWith(expect.objectContaining({ page: 1, size: 25 }), expect.anything());
    const rows = wrapper.findAll('[data-testid="meters-table"] tbody tr');
    expect(rows[0]!.text()).toContain('Missing');
    expect(rows[1]!.text()).toContain('Final');
    expect(rows[2]!.text()).not.toContain('Missing');
    await wrapper.findAll('select')[1]!.setValue('IN_STOCK');
    await new Promise((r) => setTimeout(r, 10));
    await flushPromises();
    expect(listDevices).toHaveBeenLastCalledWith(expect.objectContaining({ status: 'IN_STOCK' }), expect.anything());
    await rows[0]!.trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'meter', key: 'EM100001' });
  });

  it('hides "New meter" without md.edit', async () => {
    const { wrapper } = await mountView(MetersView, { user: { permissions: ['md.view'] }, api: { listDevices: async () => paged([]) } });
    expect(wrapper.find('[data-testid="meter-new"]').exists()).toBe(false);
  });
});

describe('Meter 360°', () => {
  const detail: DeviceDetail = {
    device: dev({ status: 'IN_STOCK', spNo: null }),
    channels: [{ id: 11, mcCode: 'EM100001-E_AI', channelCode: 'E_AI', uomCode: 'kWh', channelKind: 'I', intervalMinutes: 15, dialMax: null, isActive: true }],
    installations: [inst({ effectiveToUtc: '2026-11-20T00:00:00Z', removalReason: 'Faulty' })],
  };
  const api = {
    listDevices: async () => paged([detail.device]),
    getDevice: async () => detail,
    getDaily: vi.fn(async () => []),
    searchMeasurements: async () => paged([]),
    listExceptions: async () => paged([]),
  };

  it('shows facts, channels and history; offers Install only for a meter that is not installed', async () => {
    const { wrapper } = await mountView(MeterDialog, { api, route: '/' , props: { entryKey: 'EM100001' } });
    await flushPromises();
    expect(wrapper.text()).toContain('EM100001-E_AI');
    expect(wrapper.text()).toContain('Faulty');
    expect(api.getDaily).toHaveBeenCalledWith(11, expect.any(String), expect.any(String), expect.anything());
    await wrapper.find('[data-testid="meter-install"]').trigger('click');
    expect(useDialogs().top).toMatchObject({ kind: 'install-form', key: 'install|EM100001|' });
  });
});

describe('Installation form', () => {
  it('refuses a date after the business date without calling the API', async () => {
    const install = vi.fn();
    const { wrapper } = await mountView(InstallForm, { api: { install } , props: { entryKey: 'install|EM100009|SP-E-000009' } });
    await wrapper.find('input[name="date"]').setValue('2099-01-01T00:00');
    await wrapper.find('form').trigger('submit');
    await flushPromises();
    expect(install).not.toHaveBeenCalled();
    expect(wrapper.text()).toContain('cannot be after the business date');
  });

  it('installs (UTC conversion) and offers to reprocess the meter messages in error', async () => {
    const install = vi.fn(async () => 7);
    const imdInError = vi.fn(async () => [{ id: 3, readDate: '2026-12-05' }]);
    const reprocess = vi.fn(async () => 1);
    const { wrapper } = await mountView(InstallForm, { api: { install, imdInError, reprocess } , props: { entryKey: 'install|EM100009|SP-E-000009' } });
    await wrapper.find('input[name="date"]').setValue('2026-12-01T02:00');
    await wrapper.find('form').trigger('submit');
    await flushPromises();
    expect(install).toHaveBeenCalledWith(expect.objectContaining({ meterNo: 'EM100009', spNo: 'SP-E-000009', effectiveFromUtc: '2026-12-01T00:00:00.000Z' }));
    expect(imdInError).toHaveBeenCalledWith('EM100009');
    expect(reprocess).toHaveBeenCalledWith([{ id: 3, readDate: '2026-12-05' }], expect.stringContaining('EM100009'));
  });

  it('requires a reason for a removal', async () => {
    const remove = vi.fn();
    const { wrapper } = await mountView(InstallForm, { api: { remove, listInstallations: async () => [inst()] } , props: { entryKey: 'remove|EM100001|' } });
    await flushPromises();
    await wrapper.find('form').trigger('submit');
    await flushPromises();
    expect(remove).not.toHaveBeenCalled();
    expect(wrapper.find('input[name="reason"]').element.closest('label')!.textContent).toContain('Required.');
  });
});

describe('Service point form', () => {
  const sp: ServicePointDto = {
    id: 4, spNo: 'SP-E-000001', serviceType: 'E', premiseClass: 'R', districtCode: 'D01', addressLine: null, latitude: null, longitude: null, tariffCode: 'E-RES',
    accountNo: null, status: 'ACTIVE', source: 'IMPORT', meterNo: 'EM100001', rowVersion: 2, masked: true, customerName: null,
  };

  it('keeps an installed service point Active and does not ask a masked user for the address', async () => {
    const saveServicePoint = vi.fn(async () => 4);
    const { wrapper } = await mountView(ServicePointForm, { user: { piiVisible: false }, api: { ...lookups, listServicePoints: async () => paged([sp]), saveServicePoint } , props: { entryKey: 'SP-E-000001' } });
    await flushPromises();
    expect(wrapper.find('input[name="addressLine"]').attributes('disabled')).toBeDefined();
    await wrapper.find('select[name="status"]').setValue('INACTIVE');
    await wrapper.find('form').trigger('submit');
    await flushPromises();
    expect(saveServicePoint).not.toHaveBeenCalled();
    await wrapper.find('select[name="status"]').setValue('ACTIVE');
    await wrapper.find('form').trigger('submit');
    await flushPromises();
    expect(saveServicePoint).toHaveBeenCalledWith(4, expect.objectContaining({ addressLine: '' }), 2);
  });
});

describe('Service point 360°', () => {
  it('answers "meter on a given date" from the installation history', async () => {
    const sp = { id: 4, spNo: 'SP-E-000001', serviceType: 'E', premiseClass: 'R', districtCode: 'D01', addressLine: 'x', latitude: null, longitude: null, tariffCode: 'E-RES', accountNo: null, status: 'ACTIVE', source: 'IMPORT', meterNo: 'EM2', rowVersion: 1, masked: false, customerName: 'C' } as ServicePointDto;
    const installs = [
      inst({ id: 2, meterNo: 'EM2', eventType: 'EXCHANGE', effectiveFromUtc: '2026-11-20T08:00:00Z', replacedMeterNo: 'EM1' }),
      inst({ id: 1, meterNo: 'EM1', effectiveFromUtc: '2026-10-01T00:00:00Z', effectiveToUtc: '2026-11-20T08:00:00Z' }),
    ];
    const { wrapper } = await mountView(ServicePointDialog, { user: { permissions: ['md.view'] }, api: { listServicePoints: async () => paged([sp]), listInstallations: async () => installs } , props: { entryKey: 'SP-E-000001' } });
    await flushPromises();
    await wrapper.find('[data-testid="sp-on-date"]').setValue('2026-11-10');
    expect(wrapper.find('[data-testid="sp-on-date-result"]').text()).toContain('EM1');
    await wrapper.find('[data-testid="sp-on-date"]').setValue('2026-11-25');
    expect(wrapper.find('[data-testid="sp-on-date-result"]').text()).toContain('EM2');
    await wrapper.find('[data-testid="sp-on-date"]').setValue('2026-09-01');
    expect(wrapper.find('[data-testid="sp-on-date-result"]').text()).toContain('No meter installed');
  });
});

describe('Imports', () => {
  it('uploads the chosen file and shows the row error report', async () => {
    const result: ImportDetail = {
      job: { id: 9, jobNo: 'IMP-1', importType: 'DEVICE', fileFormat: 'CSV', fileName: 'd.csv', status: 'PARTIAL', totalRows: 2, okRows: 1, createdRows: 1, updatedRows: 0, unchangedRows: 0, failedRows: 1, createdBy: 'ops', createdAtUtc: '2026-12-17T08:00:00Z', finishedAtUtc: null },
      errors: [{ rowNo: 3, fieldName: 'config_code', message: 'Unknown configuration' }],
    };
    const runImport = vi.fn(async () => result);
    const { wrapper } = await mountView(ImportsView, { api: { runImport, listImports: async () => paged([]) } });
    const input = wrapper.find('input[type="file"]');
    Object.defineProperty(input.element, 'files', { value: [new File(['a'], 'd.csv')] });
    await input.trigger('change');
    await wrapper.find('[data-testid="import-form"]').trigger('submit');
    await flushPromises();
    expect(runImport).toHaveBeenCalledWith('DEVICE', expect.any(File));
    expect(wrapper.find('[data-testid="import-result"]').text()).toContain('Unknown configuration');
  });
});
