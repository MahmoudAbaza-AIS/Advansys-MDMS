import { ApiError } from '@/shared/api/errors';
import type { MdmsApi } from '@/shared/api/MdmsApi';
import type {
  AgingRow,
  AuditEntry,
  ConsumptionRow,
  CompletenessRow,
  DeviceDto,
  InterfaceDto,
  InterfaceMessage,
  MeasurementDay,
  OutboxDto,
  Paged,
  PermissionDto,
  RetentionDto,
  RoleDto,
  SettingDto,
  UsageDetail,
  UsageRequestDto,
  UsageTxn,
  UserDto,
  ValidationRow,
} from '@/shared/api/types';

/**
 * In-memory test double for the downstream and administration endpoints (unit tests and mock mode only).
 * Data is synthetic and small. Proposed endpoints that the backend does not offer yet resolve to null, as the HTTP
 * adapter does on 404, so the screens exercise their fallbacks.
 */
function page<T>(items: T[], q: { page?: number; size?: number }): Paged<T> {
  const p = q.page ?? 1;
  const size = q.size ?? 25;
  return { items: items.slice((p - 1) * size, p * size), total: items.length, page: p, size };
}

function invalid(field: string, message: string): ApiError {
  return new ApiError({ kind: 'validation', message, status: 400, code: 'invalid', fieldErrors: { [field]: [message] } });
}

function conflict(code: string, message: string): ApiError {
  return new ApiError({ kind: 'conflict', message, status: 409, code });
}

function csv(name: string, rows: object[]): Blob {
  const keys = rows.length ? Object.keys(rows[0]!) : [];
  const text = [keys.join(','), ...rows.map((r) => keys.map((k) => String((r as Record<string, unknown>)[k] ?? '')).join(','))].join('\r\n');
  void name;
  return new Blob([text], { type: 'text/csv;charset=utf-8' });
}

export function downstreamAdminMock(): Partial<MdmsApi> {
  const txns: UsageTxn[] = [
    {
      id: 1, txnNo: 'UT-000001', spNo: 'SP-E-000001', accountNo: 'A0000001', serviceType: 'E', periodStart: '2026-11-01', periodEnd: '2026-11-30',
      status: 'CALCULATED', idempotencyKey: 'SP-E-000001|2026-11-01|2026-11-30|v1', versionNo: 1, estimatedCount: 0, editedCount: 1, missingCount: 0, issueCount: 0,
      calculatedAtUtc: '2026-12-01T06:00:00Z', calculatedBy: 'bil',
    },
    {
      id: 2, txnNo: 'UT-000002', spNo: 'SP-W-000002', accountNo: null, serviceType: 'W', periodStart: '2026-11-01', periodEnd: '2026-11-30',
      status: 'HELD', idempotencyKey: 'SP-W-000002|2026-11-01|2026-11-30|v1', versionNo: 1, estimatedCount: 3, editedCount: 0, missingCount: 2, issueCount: 2,
      calculatedAtUtc: '2026-12-01T06:00:00Z', calculatedBy: 'bil',
    },
    {
      id: 3, txnNo: 'UT-000003', spNo: 'SP-E-000003', accountNo: null, serviceType: 'E', periodStart: '2026-11-01', periodEnd: '2026-11-30',
      status: 'FAILED', idempotencyKey: 'SP-E-000003|2026-11-01|2026-11-30|v1', versionNo: 1, estimatedCount: 0, editedCount: 0, missingCount: 0, issueCount: 0,
      calculatedAtUtc: '2026-12-01T06:00:00Z', calculatedBy: 'bil',
    },
  ];
  const outbox: OutboxDto[] = [
    { id: 31, usageTxnId: 3, idempotencyKey: txns[2]!.idempotencyKey, status: 'FAILED', attemptCount: 3, nextAttemptUtc: null, lastError: 'HTTP 503', ackRef: null, createdAtUtc: '2026-12-01T07:00:00Z', sentAtUtc: null, ackedAtUtc: null, corrId: 'c-31' },
    { id: 32, usageTxnId: 1, idempotencyKey: txns[0]!.idempotencyKey, status: 'ACKED', attemptCount: 1, nextAttemptUtc: null, lastError: null, ackRef: 'BIL-0001', createdAtUtc: '2026-12-01T07:00:00Z', sentAtUtc: '2026-12-01T07:01:00Z', ackedAtUtc: '2026-12-01T07:01:01Z', corrId: 'c-32' },
  ];
  const requests: UsageRequestDto[] = [
    { id: 5, requestNo: 'UR-000005', spNo: null, serviceType: 'E', periodStart: '2026-11-01', periodEnd: '2026-11-30', autoQueue: false, status: 'DONE', requestedBy: 'bil', requestedAtUtc: '2026-12-01T05:59:00Z', finishedAtUtc: '2026-12-01T06:00:00Z', txnCount: 3, heldCount: 1, errorText: null },
  ];
  let nextId = 100;

  const users: UserDto[] = [
    { id: 1, username: 'adm', displayName: 'Demo ADM (adm)', email: null, authSource: 'LOCAL', isActive: true, locale: 'en', failedLoginCount: 0, lockedUntilUtc: null, lastLoginUtc: '2026-12-16T08:00:00Z', roles: ['ADM'], rowVersion: 1 },
    { id: 2, username: 'ops', displayName: 'Demo OPS (ops)', email: null, authSource: 'LOCAL', isActive: true, locale: 'en', failedLoginCount: 5, lockedUntilUtc: '2099-01-01T00:00:00Z', lastLoginUtc: null, roles: ['OPS'], rowVersion: 1 },
  ];
  const roles: RoleDto[] = [
    { id: 1, code: 'ADM', name: 'MDMS Administrator', description: null, isSystem: true, permissions: [{ code: 'admin.roles', origin: 'PROPOSED' }, { code: 'admin.users', origin: 'PROPOSED' }, { code: 'audit.view', origin: 'PROPOSED' }], users: 1 },
    { id: 2, code: 'OPS', name: 'Metering Operations', description: null, isSystem: true, permissions: [{ code: 'md.edit', origin: 'PROPOSED' }], users: 1 },
    { id: 3, code: 'AUD', name: 'Auditor', description: null, isSystem: true, permissions: [{ code: 'audit.view', origin: 'PROPOSED' }], users: 0 },
  ];
  const permissions: PermissionDto[] = [
    { code: 'md.edit', description: 'Maintain master data', category: 'Master data' },
    { code: 'audit.view', description: 'View the audit log', category: 'Administration' },
    { code: 'admin.users', description: 'Manage users', category: 'Administration' },
    { code: 'admin.roles', description: 'Manage roles', category: 'Administration' },
  ];
  const settings: SettingDto[] = [
    { settingKey: 'display.time_zone', settingValue: 'Africa/Cairo', valueType: 'STRING', description: 'Display time zone.', updatedBy: null, updatedAtUtc: null },
    { settingKey: 'billing.allow_estimated', settingValue: 'true', valueType: 'BOOL', description: 'PROPOSED (Q-06): whether estimated intervals may be billed.', updatedBy: null, updatedAtUtc: null },
    { settingKey: 'billing.max_attempts', settingValue: '8', valueType: 'INT', description: 'Delivery attempts before DEAD.', updatedBy: null, updatedAtUtc: null },
  ];
  const retention: RetentionDto[] = [
    { tableName: 'mdm.interval_value', keepDays: null, partitionGrain: 'DAY', archiveBeforeDrop: true, isEnabled: false, updatedBy: null, updatedAtUtc: null },
    { tableName: 'mdm.audit_log', keepDays: null, partitionGrain: 'MONTH', archiveBeforeDrop: true, isEnabled: false, updatedBy: null, updatedAtUtc: null },
  ];
  const interfaces: InterfaceDto[] = [
    { code: 'IF-01', name: 'Electricity HES readings', direction: 'TWO_WAY', sourceName: 'Electricity HES', targetName: 'MDMS', protocol: 'SQL landing schema hes', isActive: true, last24h: 120, failed24h: 3 },
    { code: 'IF-02', name: 'Water HES readings', direction: 'TWO_WAY', sourceName: 'Water HES', targetName: 'MDMS', protocol: 'SQL landing schema hes', isActive: true, last24h: 40, failed24h: 0 },
    { code: 'IF-03', name: 'Master-data synchronisation', direction: 'INBOUND', sourceName: 'CIS', targetName: 'MDMS', protocol: 'REST', isActive: true, last24h: 2, failed24h: 1 },
    { code: 'IF-04', name: 'Usage and billing determinants', direction: 'OUTBOUND', sourceName: 'MDMS', targetName: 'Billing', protocol: 'REST via outbox', isActive: true, last24h: 5, failed24h: 1 },
    { code: 'IF-05', name: 'Single sign-on', direction: 'INBOUND', sourceName: 'Identity provider', targetName: 'MDMS', protocol: 'OIDC', isActive: true, last24h: 7, failed24h: 0 },
  ];
  const messages: InterfaceMessage[] = [
    { id: 1, interfaceCode: 'IF-01', messageRef: 'MSG-1', corrId: 'c-1', direction: 'IN', outcome: 'ACCEPTED', entityType: 'device', entityRef: 'EM100001', errorText: null, actor: null, createdAtUtc: '2026-12-16T08:00:00Z' },
    { id: 2, interfaceCode: 'IF-03', messageRef: 'SYNC-1', corrId: 'c-2', direction: 'IN', outcome: 'REJECTED', entityType: 'service_point', entityRef: 'SP-E-9', errorText: 'District is required', actor: 'int', createdAtUtc: '2026-12-16T09:00:00Z' },
    { id: 3, interfaceCode: 'IF-04', messageRef: 'UT-000003', corrId: 'c-31', direction: 'OUT', outcome: 'FAILED', entityType: 'usage_txn', entityRef: 'UT-000003', errorText: 'HTTP 503', actor: null, createdAtUtc: '2026-12-16T10:00:00Z' },
  ];
  const audit: AuditEntry[] = [
    { id: 1, occurredAtUtc: '2026-12-16T08:00:00Z', username: 'adm', roleCodes: 'ADM', action: 'USER_UPDATED', entityType: 'user', entityId: '2', beforeData: '{"isActive":true}', afterData: '{"isActive":false}', note: null, clientIp: null, corrId: 'c-a', chainId: 'main', chainSeq: 1, prevHash: null, rowHash: 'h1' },
    { id: 2, occurredAtUtc: '2026-12-16T09:00:00Z', username: 'system', roleCodes: null, action: 'SETTING_CHANGED', entityType: 'app_setting', entityId: 'display.time_zone', beforeData: null, afterData: '"Africa/Cairo"', note: 'seed', clientIp: null, corrId: null, chainId: 'main', chainSeq: 2, prevHash: 'h1', rowHash: 'h2' },
  ];
  const devices: DeviceDto[] = [
    { id: 1, meterNo: 'EM100001', serviceType: 'E', configCode: 'ELEC-1P', manufacturer: 'ExampleCo', model: 'X1', serialNo: 'SN1', firmware: null, status: 'INSTALLED', source: 'MANUAL', commissionedAtUtc: null, spNo: 'SP-E-000001', rowVersion: 1, d1Status: 'FINAL' },
    { id: 2, meterNo: 'WM200001', serviceType: 'W', configCode: 'WATER', manufacturer: 'ExampleCo', model: 'W1', serialNo: 'SN2', firmware: null, status: 'IN_STOCK', source: 'MANUAL', commissionedAtUtc: null, spNo: null, rowVersion: 1, d1Status: null },
  ];
  const measurements: MeasurementDay[] = [
    { id: 1, mcId: 11, mcCode: 'EM100001-E_AI', meterNo: 'EM100001', channelCode: 'E_AI', uomCode: 'kWh', channelKind: 'I', readDate: '2026-11-02', status: 'FINAL', versionNo: 2, totalValue: 12.5, intervalCount: 96, missingCount: 0, estimatedCount: 2, editedCount: 1, rejectedCount: 0, ruleSetVersion: 1, isRollover: false },
    { id: 2, mcId: 11, mcCode: 'EM100001-E_AI', meterNo: 'EM100001', channelCode: 'E_AI', uomCode: 'kWh', channelKind: 'I', readDate: '2026-11-03', status: 'FINAL', versionNo: 1, totalValue: 11, intervalCount: 96, missingCount: 0, estimatedCount: 0, editedCount: 0, rejectedCount: 0, ruleSetVersion: 1, isRollover: false },
  ];
  const completeness: CompletenessRow[] = [
    { date: '2026-12-15', serviceType: 'E', expectedChannelDays: 10, receivedChannelDays: 9, finalChannelDays: 8, completenessPct: 80 },
    { date: '2026-12-15', serviceType: 'W', expectedChannelDays: 4, receivedChannelDays: 4, finalChannelDays: 4, completenessPct: 100 },
  ];
  const consumption: ConsumptionRow[] = [
    { districtCode: 'D01', districtName: 'Heliopolis', serviceType: 'E', uomCode: 'kWh', servicePoints: 10, total: 1234.5 },
    { districtCode: 'D01', districtName: 'Heliopolis', serviceType: 'W', uomCode: 'm3', servicePoints: 4, total: 88 },
  ];
  const aging: AgingRow[] = [
    { bucket: '0-1d', severity: 'ERROR', count: 2 },
    { bucket: '>7d', severity: 'WARNING', count: 5 },
  ];
  const validation: ValidationRow[] = [{ ruleCode: 'MISS', severity: 'ERROR', raised: 6, openCount: 2, resolved: 3, waived: 1 }];

  const filterAudit = (q: { username?: string; action?: string; entityType?: string; entityId?: string }) =>
    audit.filter((a) => (!q.username || a.username === q.username) && (!q.action || a.action === q.action) && (!q.entityType || a.entityType === q.entityType) && (!q.entityId || a.entityId === q.entityId));

  return {
    // usage
    listUsage: async (q) => page(txns.filter((u) => (!q.status || u.status === q.status) && (!q.spNo || u.spNo === q.spNo) && (!q.q || `${u.txnNo} ${u.spNo}`.toLowerCase().includes(q.q.toLowerCase()))), q),
    requestUsage: async (input) => {
      if (input.periodEnd < input.periodStart) throw invalid('periodEnd', 'Period end must not be before the start.');
      const r: UsageRequestDto = { id: ++nextId, requestNo: `UR-${nextId}`, spNo: input.spNo, serviceType: input.serviceType, periodStart: input.periodStart, periodEnd: input.periodEnd, autoQueue: input.autoQueue, status: 'NEW', requestedBy: 'adm', requestedAtUtc: new Date().toISOString(), finishedAtUtc: null, txnCount: 0, heldCount: 0, errorText: null };
      requests.unshift(r);
      return r;
    },
    listUsageRequests: async (q) => page(requests, q),
    getUsageRequest: async (id) => requests.find((r) => r.id === id) ?? requests[0]!,
    getUsage: async (id): Promise<UsageDetail> => {
      const txn = txns.find((t) => t.id === id);
      if (!txn) throw new ApiError({ kind: 'not_found', message: 'Usage transaction', status: 404 });
      return {
        txn,
        determinants: txn.serviceType === 'E' ? [{ determinantCode: 'KWH_TOTAL', uomCode: 'kWh', quantity: 321.5, touPeriodCode: null }, { determinantCode: 'KWH_PEAK', uomCode: 'kWh', quantity: 90, touPeriodCode: 'PEAK' }] : [{ determinantCode: 'M3_TOTAL', uomCode: 'm3', quantity: 12.25, touPeriodCode: null }],
        issues: txn.issueCount ? [{ issueDate: '2026-11-04', issueCode: 'MISSING', message: 'No measurement' }] : [],
        devices: [{ meterNo: txn.serviceType === 'E' ? 'EM100001' : 'WM200001', fromDate: txn.periodStart, toDate: txn.periodEnd }],
        deliveries: outbox.filter((o) => o.usageTxnId === id),
      };
    },
    queueUsage: async (id) => {
      const t = txns.find((x) => x.id === id);
      if (t) t.status = 'QUEUED';
      return true;
    },
    listOutbox: async (q) => page(outbox.filter((o) => (!q.status || o.status === q.status) && (!q.q || o.idempotencyKey.toLowerCase().includes(q.q.toLowerCase()))), q),
    retryOutbox: async (id) => {
      const o = outbox.find((x) => x.id === id);
      if (!o || !['FAILED', 'DEAD'].includes(o.status)) throw conflict('not_retryable', 'Only FAILED or DEAD deliveries can be retried.');
      o.status = 'PENDING';
      return true;
    },
    getUsagePayload: async () => null,

    // reports
    reportCompleteness: async () => completeness,
    reportConsumption: async () => consumption,
    reportExceptionAging: async () => aging,
    reportValidation: async () => validation,
    reportCsv: async (report) => csv(report, report === 'completeness' ? completeness : report === 'consumption' ? consumption : report === 'exception-aging' ? aging : validation),
    reportMeterInventory: async () => null,
    reportInterfaceActivity: async () => null,
    reportEstimatedEdited: async () => null,
    proposedReportCsv: async () => null,

    // master data used by derived reports and dialogs
    listDevices: async (q) => page(devices.filter((d) => (!q.q || d.meterNo.includes(q.q)) && (!q.serviceType || d.serviceType === q.serviceType) && (!q.status || d.status === q.status)), q),
    getDevice: async (id) => ({ device: devices.find((d) => d.id === id) ?? devices[0]!, channels: [{ id: 11, mcCode: 'EM100001-E_AI', channelCode: 'E_AI', uomCode: 'kWh', channelKind: 'I', intervalMinutes: 15, dialMax: null, isActive: true }], installations: [] }),
    getDaily: async (_mc, from, to) => {
      const out = [];
      for (let d = new Date(`${from}T12:00:00Z`); d.toISOString().slice(0, 10) <= to; d = new Date(d.getTime() + 86_400_000)) {
        out.push({ readDate: d.toISOString().slice(0, 10), totalValue: 10.5, status: 'FINAL', missingCount: 0, estimatedCount: 0, editedCount: 0, rejectedCount: 0 });
      }
      return out;
    },
    searchMeasurements: async (q) => page(measurements.filter((m) => (!q.from || m.readDate >= q.from) && (!q.to || m.readDate <= q.to)), q),
    searchMeasurementsFull: async (q) => page(measurements.filter((m) => (!q.from || m.readDate >= q.from) && (!q.to || m.readDate <= q.to)), q),
    listServicePoints: async (q) => page([], q),

    // interfaces
    listInterfaces: async () => interfaces,
    listInterfaceMessages: async (q) => page(messages.filter((m) => (!q.interfaceCode || m.interfaceCode === q.interfaceCode) && (!q.outcome || m.outcome === q.outcome) && (!q.corrId || m.corrId === q.corrId) && (!q.q || (m.messageRef ?? '').toLowerCase().includes(q.q.toLowerCase()))), q),
    listImd: async (q) => page([], q),
    syncMasterData: async (input) => ({ messageRef: input.messageRef, corrId: 'c-sync', created: (input.devices?.length ?? 0) + (input.servicePoints?.length ?? 0), updated: 0, unchanged: 0, rejected: 0, items: [] }),

    // administration
    listUsers: async (q) => page(users.filter((u) => !q.q || `${u.username} ${u.displayName}`.toLowerCase().includes(q.q.toLowerCase())), q),
    saveUser: async (id, user, rowVersion) => {
      if (id === null) {
        if (users.some((u) => u.username === user.username)) throw invalid('username', 'User name is taken.');
        const u: UserDto = { id: ++nextId, username: user.username, displayName: user.displayName, email: user.email, authSource: user.authSource, isActive: user.isActive, locale: 'en', failedLoginCount: 0, lockedUntilUtc: null, lastLoginUtc: null, roles: [...user.roles], rowVersion: 1 };
        users.push(u);
        return u.id;
      }
      const u = users.find((x) => x.id === id)!;
      if (rowVersion !== null && rowVersion !== u.rowVersion) throw conflict('concurrency', 'Changed');
      Object.assign(u, { displayName: user.displayName, email: user.email, authSource: user.authSource, isActive: user.isActive, roles: [...user.roles], rowVersion: u.rowVersion + 1 });
      return id;
    },
    unlockUser: async (id) => {
      const u = users.find((x) => x.id === id);
      if (u) Object.assign(u, { failedLoginCount: 0, lockedUntilUtc: null });
      return true;
    },
    listRoles: async () => roles.map((r) => ({ ...r, permissions: r.permissions.map((p) => ({ ...p })) })),
    saveRole: async (id, role) => {
      if (id === null) {
        const r: RoleDto = { id: ++nextId, code: role.code, name: role.name, description: role.description, isSystem: false, permissions: role.permissions.map((code) => ({ code, origin: 'ADMIN' })), users: 0 };
        roles.push(r);
        return r.id;
      }
      const r = roles.find((x) => x.id === id)!;
      const before = r.permissions;
      Object.assign(r, { name: role.name, description: role.description, permissions: role.permissions.map((code) => before.find((b) => b.code === code) ?? { code, origin: 'ADMIN' }) });
      return id;
    },
    deleteRole: async (id) => {
      const i = roles.findIndex((x) => x.id === id);
      if (i >= 0 && roles[i]!.isSystem) throw conflict('system_role', 'System roles cannot be deleted.');
      if (i >= 0) roles.splice(i, 1);
      return true;
    },
    listPermissions: async () => permissions,
    listSettings: async () => settings.map((s) => ({ ...s })),
    updateSetting: async (key, value) => {
      const s = settings.find((x) => x.settingKey === key);
      if (!s) throw new ApiError({ kind: 'not_found', message: 'Setting', status: 404 });
      s.settingValue = value;
      return true;
    },
    listRetention: async () => retention.map((r) => ({ ...r })),
    updateRetention: async (table, keepDays, isEnabled) => {
      if (isEnabled && keepDays === null) throw invalid('keepDays', 'A retention period is required to enable retention.');
      const r = retention.find((x) => x.tableName === table)!;
      Object.assign(r, { keepDays, isEnabled });
      return true;
    },
    listJobs: async (q) => page([{ id: 1, jobName: 'usage', workerId: 'w1', startedAtUtc: '2026-12-16T06:00:00Z', finishedAtUtc: '2026-12-16T06:01:00Z', status: 'DONE', itemsProcessed: 3, errorText: null }], q),
    listAudit: async (query) => page(filterAudit(query), query),
    verifyAudit: async () => ({ valid: true, rowsChecked: audit.length, chains: 1, problems: [], checkedAtUtc: '2026-12-16T10:00:00Z' }),
    exportAudit: async () => null,
  };
}
