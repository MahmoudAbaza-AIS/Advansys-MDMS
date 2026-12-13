/** Deterministic sample rows matching index.html prototype screens. */

export const BUSINESS_DATE = '2026-12-12';
export const D1 = '2026-12-11';
export const HIST_START = '2026-11-12';
export const HIST_END = '2026-12-10';
export const RULE_VER = 3;

export const DISTRICTS = [
  'Nasr City',
  'Maadi',
  'Heliopolis',
  '6th October',
  'New Cairo',
  'Mohandessin',
];

export const meters = [
  { id: 'EM100001', svc: 'E', mfr: 'Landis+Gyr', model: 'E650', serial: 'LG-100001', cfg: 'CFG-E1P', st: 'Active', sp: 'SP-E-30001', d1: 'Final' },
  { id: 'EM100002', svc: 'E', mfr: 'Itron', model: 'OpenWay', serial: 'IT-100002', cfg: 'CFG-E3P', st: 'Active', sp: 'SP-E-30002', d1: 'Held' },
  { id: 'EM100006', svc: 'E', mfr: 'Landis+Gyr', model: 'E650', serial: 'LG-100006', cfg: 'CFG-E1P', st: 'Active', sp: 'SP-E-30006', d1: 'Final' },
  { id: 'EM100042', svc: 'E', mfr: 'Landis+Gyr', model: 'E650', serial: 'LG-100042', cfg: 'CFG-E1P', st: 'Active', sp: 'SP-E-30042', d1: 'Not received' },
  { id: 'EM100055', svc: 'E', mfr: 'Itron', model: 'OpenWay', serial: 'IT-100055', cfg: 'CFG-E3P', st: 'Active', sp: 'SP-E-30055', d1: 'Rejected' },
  { id: 'EM100088', svc: 'E', mfr: 'Landis+Gyr', model: 'E650', serial: 'LG-100088', cfg: 'CFG-E1P', st: 'Faulty', sp: '', d1: '' },
  { id: 'WM200001', svc: 'W', mfr: 'Diehl', model: 'HYDRUS', serial: 'DH-200001', cfg: 'CFG-W1', st: 'Active', sp: 'SP-W-40001', d1: 'Final' },
  { id: 'WM200008', svc: 'W', mfr: 'Sensus', model: 'iPERL', serial: 'SN-200008', cfg: 'CFG-W1', st: 'Active', sp: 'SP-W-40008', d1: 'Final' },
  { id: 'WM200010', svc: 'W', mfr: 'Sensus', model: 'iPERL', serial: 'SN-200010', cfg: 'CFG-W1', st: 'In Stock', sp: '', d1: '' },
  { id: 'WM200044', svc: 'W', mfr: 'Diehl', model: 'HYDRUS', serial: 'DH-200044', cfg: 'CFG-W1', st: 'Active', sp: 'SP-W-40044', d1: 'Held' },
];

export const servicePoints = [
  { id: 'SP-E-30001', svc: 'E', cust: 'A**** H*****', acct: 'AC4100201', district: 'Nasr City', tariff: 'E-RES-T1', st: 'Active', meter: 'EM100001' },
  { id: 'SP-E-30002', svc: 'E', cust: 'M**** S*****', acct: 'AC4100202', district: 'Maadi', tariff: 'E-COM-T2', st: 'Active', meter: 'EM100002' },
  { id: 'SP-E-30006', svc: 'E', cust: 'S**** K*****', acct: 'AC4100206', district: 'Heliopolis', tariff: 'E-RES-T1', st: 'Active', meter: 'EM100006' },
  { id: 'SP-E-30042', svc: 'E', cust: 'R**** N*****', acct: 'AC4100242', district: 'New Cairo', tariff: 'E-RES-T1', st: 'Active', meter: 'EM100042' },
  { id: 'SP-E-30055', svc: 'E', cust: 'H**** M*****', acct: 'AC4100255', district: 'Mohandessin', tariff: 'E-COM-T2', st: 'Active', meter: 'EM100055' },
  { id: 'SP-W-40001', svc: 'W', cust: 'N**** A*****', acct: 'AC4200101', district: 'Heliopolis', tariff: 'W-RES', st: 'Active', meter: 'WM200001' },
  { id: 'SP-W-40008', svc: 'W', cust: 'L**** F*****', acct: 'AC4200108', district: 'Maadi', tariff: 'W-RES', st: 'Active', meter: 'WM200008' },
  { id: 'SP-W-40044', svc: 'W', cust: 'Y**** T*****', acct: 'AC4200144', district: 'Nasr City', tariff: 'W-RES', st: 'Active', meter: 'WM200044' },
  { id: 'SP-E-30088', svc: 'E', cust: 'Pending customer', acct: 'AC4100888', district: '6th October', tariff: 'E-RES-T1', st: 'Pending install', meter: '' },
];

export const accounts = [
  { id: 'AC4100201', name: 'A**** H*****', cls: 'Residential', phone: '+20•••••01', email: 'a***@example.com' },
  { id: 'AC4100202', name: 'M**** S*****', cls: 'Commercial', phone: '+20•••••02', email: 'm***@example.com' },
  { id: 'AC4200101', name: 'N**** A*****', cls: 'Residential', phone: '+20•••••03', email: 'n***@example.com' },
];

export const installations = [
  { id: 'IN-1001', type: 'Install', meter: 'EM100001', sp: 'SP-E-30001', from: '2025-01-15', to: '', reason: 'New connection', by: 'Salma Hegazy' },
  { id: 'IN-1002', type: 'Exchange', meter: 'EM100088', sp: 'SP-E-30006', from: '2026-06-01', to: '2026-11-20', reason: 'Display fault', by: 'Salma Hegazy' },
  { id: 'IN-1003', type: 'Install', meter: 'EM100006', sp: 'SP-E-30006', from: '2026-11-20', to: '', reason: 'Exchange install', by: 'Salma Hegazy' },
  { id: 'IN-1004', type: 'Install', meter: 'WM200001', sp: 'SP-W-40001', from: '2025-03-02', to: '', reason: 'New connection', by: 'Salma Hegazy' },
  { id: 'IN-1005', type: 'Install', meter: 'EM100002', sp: 'SP-E-30002', from: '2024-08-10', to: '', reason: 'New connection', by: 'Ops Demo' },
  { id: 'IN-1006', type: 'Remove', meter: 'EM100010', sp: 'SP-E-30010', from: '2023-01-01', to: '2026-09-01', reason: 'Site closed', by: 'Salma Hegazy' },
];

export const configurations = [
  {
    id: 'CFG-E1P',
    name: 'Electricity 1-phase',
    svc: 'E',
    meters: 5,
    channels: [
      { code: 'KWH15', mt: 'Active energy', uom: 'kWh', type: 'Interval 15 min (96/day)' },
      { code: 'KWH', mt: 'Active energy register', uom: 'kWh', type: 'Scalar register' },
    ],
  },
  {
    id: 'CFG-E3P',
    name: 'Electricity 3-phase',
    svc: 'E',
    meters: 3,
    channels: [
      { code: 'KWH15', mt: 'Active energy', uom: 'kWh', type: 'Interval 15 min (96/day)' },
      { code: 'KVARH15', mt: 'Reactive energy', uom: 'kvarh', type: 'Interval 15 min (96/day)' },
      { code: 'KWH', mt: 'Active energy register', uom: 'kWh', type: 'Scalar register' },
    ],
  },
  {
    id: 'CFG-W1',
    name: 'Water volume',
    svc: 'W',
    meters: 4,
    channels: [
      { code: 'M3H', mt: 'Volume', uom: 'm³', type: 'Interval 60 min (24/day)' },
      { code: 'M3', mt: 'Volume register', uom: 'm³', type: 'Scalar register' },
    ],
  },
];

export const measurements = [
  { meter: 'EM100001', sp: 'SP-E-30001', channel: 'KWH15', value: '18.420', uom: 'kWh', quality: 'V 96', st: 'Final', ver: 'v1', source: 'IMD-10021' },
  { meter: 'EM100001', sp: 'SP-E-30001', channel: 'KWH', value: '12450.600', uom: 'kWh', quality: 'V', st: 'Final', ver: 'v1', source: 'IMD-10021' },
  { meter: 'EM100002', sp: 'SP-E-30002', channel: 'KWH15', value: '42.110', uom: 'kWh', quality: 'V 82 · E 8 · P 6', st: 'Pending', ver: 'v2', source: 'IMD-10022' },
  { meter: 'EM100006', sp: 'SP-E-30006', channel: 'KWH15', value: '15.200', uom: 'kWh', quality: 'V 96', st: 'Final', ver: 'v1', source: 'historical load' },
  { meter: 'EM100042', sp: 'SP-E-30042', channel: 'KWH15', value: '—', uom: 'kWh', quality: '', st: 'Missing', ver: '', source: 'not received' },
  { meter: 'WM200001', sp: 'SP-W-40001', channel: 'M3H', value: '1.245', uom: 'm³', quality: 'V 24', st: 'Final', ver: 'v1', source: 'IMD-10023' },
  { meter: 'WM200044', sp: 'SP-W-40044', channel: 'M3H', value: '0.000', uom: 'm³', quality: 'V 24', st: 'Pending', ver: 'v1', source: 'IMD-10030' },
];

export const exceptions = [
  {
    id: 'EX-4001',
    rule: 'MISS',
    sev: 'Error',
    st: 'Open',
    meter: 'EM100002',
    sp: 'SP-E-30002',
    svc: 'E',
    date: '2026-12-11',
    reason: 'Long gap (14 intervals)',
    assignee: '',
    created: '2026-12-12 08:14',
  },
  {
    id: 'EX-4002',
    rule: 'SPK',
    sev: 'Warning',
    st: 'Assigned',
    meter: 'EM100055',
    sp: 'SP-E-30055',
    svc: 'E',
    date: '2026-12-11',
    reason: 'Spike ×28',
    assignee: 'Khaled Ramzy',
    created: '2026-12-11 19:40',
  },
  {
    id: 'EX-4003',
    rule: 'DEV',
    sev: 'Error',
    st: 'In Progress',
    meter: 'EM9xxxx',
    sp: '',
    svc: 'E',
    date: '2026-12-12',
    reason: 'Unknown meter',
    assignee: 'Salma Hegazy',
    created: '2026-12-12 07:02',
  },
  {
    id: 'EX-4004',
    rule: 'ZERO',
    sev: 'Warning',
    st: 'Open',
    meter: 'WM200044',
    sp: 'SP-W-40044',
    svc: 'W',
    date: '2026-12-10',
    reason: 'All intervals zero',
    assignee: '',
    created: '2026-12-10 22:18',
  },
  {
    id: 'EX-4005',
    rule: 'SUM',
    sev: 'Warning',
    st: 'Resolved',
    meter: 'EM100001',
    sp: 'SP-E-30001',
    svc: 'E',
    date: '2026-12-09',
    reason: 'Register/interval mismatch 2.1%',
    assignee: 'Khaled Ramzy',
    created: '2026-12-09 16:05',
  },
  {
    id: 'EX-4006',
    rule: 'INST',
    sev: 'Error',
    st: 'Closed',
    meter: 'EM100088',
    sp: 'SP-E-30006',
    svc: 'E',
    date: '2026-12-08',
    reason: 'No installation covers measurement date',
    assignee: 'Salma Hegazy',
    created: '2026-12-08 11:30',
  },
];

export function exceptionAge(created: string, nowMs = Date.parse('2026-12-12T22:30:00Z')): string {
  const m = Math.max(0, Math.round((nowMs - Date.parse(created.replace(' ', 'T') + 'Z')) / 60000));
  if (m < 60) return `${m} min`;
  if (m < 1440) return `${Math.round(m / 60)} h`;
  return `${Math.round(m / 1440)} d`;
}

export const inboundMessages = [
  { id: 'IFM-1', ts: '2026-12-12 22:14:02', if: 'IF-01', msg: 'HES-E-9A2F01', corr: 'CORR-10021', meter: 'EM100001', date: '2026-12-11', outcome: 'Accepted', res: 'Final', err: '' },
  { id: 'IFM-2', ts: '2026-12-12 22:14:05', if: 'IF-01', msg: 'HES-E-9A2F02', corr: 'CORR-10022', meter: 'EM100002', date: '2026-12-11', outcome: 'Accepted', res: 'Held', err: '' },
  { id: 'IFM-3', ts: '2026-12-12 22:14:08', if: 'IF-02', msg: 'HES-W-11B01', corr: 'CORR-10023', meter: 'WM200001', date: '2026-12-11', outcome: 'Accepted', res: 'Final', err: '' },
  { id: 'IFM-4', ts: '2026-12-12 22:14:11', if: 'IF-01', msg: 'HES-E-9A2F02', corr: 'CORR-10024', meter: 'EM100002', date: '2026-12-11', outcome: 'Duplicate', res: '', err: 'Repeated msgId' },
  { id: 'IFM-5', ts: '2026-12-12 22:14:14', if: 'IF-01', msg: 'HES-E-BAD01', corr: 'CORR-10025', meter: 'EM9xxxx', date: '2026-12-11', outcome: 'Rejected', res: '', err: 'Unknown meter' },
  { id: 'IFM-6', ts: '2026-12-12 21:58:40', if: 'IF-01', msg: 'HES-E-9A1E88', corr: 'CORR-10010', meter: 'EM100042', date: '2026-12-11', outcome: 'Accepted', res: 'Error', err: '' },
  { id: 'IFM-7', ts: '2026-12-12 21:50:12', if: 'IF-04', msg: 'UT-301', corr: 'CORR-801', meter: 'SP-E-30001', date: '2026-11-30', outcome: 'Delivered', res: '', err: '' },
  { id: 'IFM-8', ts: '2026-12-12 21:50:40', if: 'IF-04', msg: 'UT-302', corr: 'CORR-802', meter: 'SP-E-30002', date: '2026-11-30', outcome: 'Failed', res: '', err: 'HTTP 503 – billing service unavailable' },
];

export const imdRows = [
  { id: 'IMD-10021', rcv: '2026-12-12 22:14:02', src: 'IF', srcLabel: 'Interface feed', meter: 'EM100001', channel: 'KWH15', date: '2026-12-11', st: 'Final', detail: '' },
  { id: 'IMD-10022', rcv: '2026-12-12 22:14:05', src: 'IF', srcLabel: 'Interface feed', meter: 'EM100002', channel: 'KWH15', date: '2026-12-11', st: 'Held', detail: 'MISS: long gap (14 intervals)' },
  { id: 'IMD-10023', rcv: '2026-12-12 22:14:08', src: 'IF', srcLabel: 'Interface feed', meter: 'WM200001', channel: 'M3H', date: '2026-12-11', st: 'Final', detail: '' },
  { id: 'IMD-10024', rcv: '2026-12-12 21:58:40', src: 'IF', srcLabel: 'Interface feed', meter: 'EM100042', channel: 'KWH15', date: '2026-12-11', st: 'Error', detail: 'DEV: unknown meter configuration' },
  { id: 'IMD-10010', rcv: '2026-12-12 18:02:11', src: 'UPLOAD', srcLabel: 'File upload', meter: 'EM100001', channel: 'KWH', date: '2026-12-10', st: 'Duplicate', detail: 'Same content as final measurement' },
  { id: 'IMD-10005', rcv: '2026-12-12 11:20:00', src: 'MANUAL', srcLabel: 'Manual message', meter: 'EM100055', channel: 'KWH15', date: '2026-12-09', st: 'Rejected', detail: 'Data rejected by DQA' },
];

export const DEFECT_TYPES: { key: string; label: string }[] = [
  { key: 'miss', label: 'Missing intervals' },
  { key: 'spike', label: 'Spike' },
  { key: 'neg', label: 'Negative value' },
  { key: 'zero', label: 'Zero day' },
  { key: 'uom', label: 'Wrong unit' },
  { key: 'dup', label: 'Duplicate message' },
  { key: 'fmt', label: 'Malformed payload' },
  { key: 'unk', label: 'Unknown meter' },
  { key: 'regdec', label: 'Register decrease' },
  { key: 'sum', label: 'Register/interval mismatch' },
];

export const veeRules = [
  { seq: 10, code: 'DEV', name: 'Device and channel lookup', desc: 'Incoming data must match a known meter and a measuring component of its configuration.', applies: 'Both · All channels', sev: 'Error', on: true, lock: true, stop: true, params: '—' },
  { seq: 20, code: 'INST', name: 'Active installation on measurement date', desc: 'The meter must be installed at a service point on the measurement date (effective dating).', applies: 'Both · All channels', sev: 'Error', on: true, lock: true, stop: true, params: '—' },
  { seq: 30, code: 'UOM', name: 'Unit of measure match', desc: 'The received unit must equal the channel unit.', applies: 'Both · All channels', sev: 'Error', on: true, lock: false, stop: true, params: '—' },
  { seq: 40, code: 'CNT', name: 'Interval count', desc: 'An interval day must hold the expected number of intervals (96 × 15 min or 24 × 60 min).', applies: 'Both · Interval', sev: 'Error', on: true, lock: false, stop: true, params: '—' },
  { seq: 50, code: 'NEG', name: 'Negative values', desc: 'Negative interval consumption is invalid and is passed to estimation.', applies: 'Both · Interval', sev: 'Warning', on: true, lock: false, stop: false, params: '—' },
  { seq: 60, code: 'SPK', name: 'Spike check', desc: 'An interval above factor × the 7-day average for the same interval is invalid.', applies: 'Both · Interval', sev: 'Warning', on: true, lock: false, stop: false, params: 'Spike factor: 8' },
  { seq: 70, code: 'MISS', name: 'Missing / invalid interval estimation', desc: 'Estimate missing or invalidated intervals up to a limit; above the limit the day is held for review.', applies: 'Both · Interval', sev: 'Error', on: true, lock: false, stop: false, params: 'Max estimate: 8 · Method: Linear interpolation · Max interp gap: 4' },
  { seq: 80, code: 'ZERO', name: 'Zero consumption day', desc: 'A whole day of zero consumption on an installed meter.', applies: 'Both · Interval', sev: 'Warning', on: true, lock: false, stop: false, params: '—' },
  { seq: 90, code: 'HILO', name: 'High / low daily consumption', desc: 'Daily total compared with the 7-day average.', applies: 'Both · Interval', sev: 'Warning', on: true, lock: false, stop: false, params: 'High factor: 4 · Low factor: 0.15' },
  { seq: 100, code: 'REG', name: 'Register decrease / rollover', desc: 'A register reading below the previous one is an error unless it is a dial rollover.', applies: 'Both · Register', sev: 'Error', on: true, lock: false, stop: false, params: 'Rollover threshold: 90%' },
  { seq: 110, code: 'SUM', name: 'Interval vs register consistency', desc: 'The register advance must match the sum of the day’s intervals within tolerance.', applies: 'Both · Register', sev: 'Warning', on: true, lock: false, stop: false, params: 'Tolerance: 10%' },
];

export const ruleHistory = [
  { v: 3, t: '2026-12-10 14:22', user: 'Amr Fawzy', code: 'SPK', ch: 'factor 20 → 8', r: 'Approved by Metering Operations' },
  { v: 2, t: '2026-11-28 09:10', user: 'Amr Fawzy', code: 'MISS', ch: 'maxEst 4 → 8', r: 'Change ticket CHG-1042' },
  { v: 1, t: '2026-11-01 08:00', user: 'system', code: '—', ch: 'Initial rule set', r: '' },
];

export const events = [
  { id: 'EV-9001', meter: 'EM100042', code: 'POWER_OUTAGE', sev: 'Critical', occurred: '2026-12-12 03:14', received: '2026-12-12 03:16', ack: 'No' },
  { id: 'EV-9002', meter: 'EM100042', code: 'POWER_RESTORE', sev: 'Info', occurred: '2026-12-12 04:02', received: '2026-12-12 04:03', ack: 'No' },
  { id: 'EV-9003', meter: 'WM200001', code: 'TAMPER', sev: 'Warning', occurred: '2026-12-11 18:40', received: '2026-12-11 18:41', ack: 'Yes' },
];

export const commands = [
  { id: 'CMD-55', requester: 'Salma Hegazy', approver: '—', meter: 'EM100088', type: 'DISCONNECT', st: 'Pending approval', expiry: '2026-12-13 18:00', result: '—' },
  { id: 'CMD-54', requester: 'Salma Hegazy', approver: 'Amr Fawzy', meter: 'EM100010', type: 'READ_NOW', st: 'Executed', expiry: '—', result: 'OK' },
  { id: 'CMD-53', requester: 'Salma Hegazy', approver: 'Amr Fawzy', meter: 'EM100011', type: 'RECONNECT', st: 'Failed', expiry: '—', result: 'Timeout' },
];

export const usage = [
  { id: 'UT-301', sp: 'SP-E-30001', svc: 'E', period: '2026-11-01 → 2026-11-30', usage: '412.5 kWh', quality: 'V', st: 'Delivered', calc: '12-01 09:12', issues: 0 },
  { id: 'UT-302', sp: 'SP-E-30002', svc: 'E', period: '2026-11-01 → 2026-11-30', usage: '1,204.0 kWh', quality: 'E 12', st: 'Failed', calc: '12-01 09:14', issues: 0 },
  { id: 'UT-303', sp: 'SP-W-40001', svc: 'W', period: '2026-11-01 → 2026-11-30', usage: '28.4 m³', quality: 'V', st: 'Calculated', calc: '12-01 09:20', issues: 0 },
  { id: 'UT-304', sp: 'SP-E-30042', svc: 'E', period: '2026-11-01 → 2026-11-30', usage: '—', quality: '', st: 'Not eligible', calc: '12-01 09:22', issues: 3 },
  { id: 'UT-305', sp: 'SP-E-30001', svc: 'E', period: '2026-10-01 → 2026-10-31', usage: '398.1 kWh', quality: 'V', st: 'Duplicate blocked', calc: '11-02 10:01', issues: 0 },
];

export const billing = [
  { id: 'OB-801', sp: 'SP-E-30001', usageVer: 'UT-301 v1', st: 'Delivered', attempts: 1, lastError: '—', nextRetry: '—' },
  { id: 'OB-802', sp: 'SP-W-40001', usageVer: 'UT-303 v1', st: 'Queued', attempts: 0, lastError: '—', nextRetry: '—' },
  { id: 'OB-803', sp: 'SP-E-30002', usageVer: 'UT-302 v1', st: 'Failed', attempts: 3, lastError: 'HTTP 503 mock billing', nextRetry: '2026-12-13 12:00' },
];

export const imports = [
  { id: 'IMP-21', type: 'Accounts', file: 'accounts.xlsx', when: '2026-12-10 09:12', ok: 10, fail: 2, st: 'Partial' },
  { id: 'IMP-22', type: 'Service points', file: 'sps.csv', when: '2026-12-10 09:40', ok: 12, fail: 0, st: 'Succeeded' },
  { id: 'IMP-23', type: 'Meters', file: 'meters.csv', when: '2026-12-11 11:05', ok: 8, fail: 1, st: 'Partial' },
];

export const reportCatalog = [
  { id: 'complete', name: 'Data completeness' },
  { id: 'excsum', name: 'VEE exception summary' },
  { id: 'ested', name: 'Estimated and edited data' },
  { id: 'inventory', name: 'Meter inventory' },
  { id: 'consumption', name: 'Consumption by district' },
  { id: 'ifact', name: 'Interface activity' },
];

export const reports = [
  { id: 'completeness', name: 'Completeness', desc: 'Validated channel-days vs installed channels by district' },
  { id: 'consumption', name: 'Consumption by district', desc: 'Electricity kWh and water m³ for the selected period' },
  { id: 'exception-aging', name: 'Exception aging', desc: 'Open exceptions by rule and age buckets' },
  { id: 'vee-stats', name: 'Validation results', desc: 'VEE outcomes and estimate/edit counts' },
];

export const reportSample = {
  complete: {
    sub: 'Meter-days for 11 Dec 2026. Missing meters: EM100042.',
    head: ['District', 'Service', 'Expected', 'Received', 'Final', 'Held/rejected', 'Missing', 'Final %'],
    rows: [
      ['Heliopolis', 'Electricity', '2', '2', '2', '0', '0', '100%'],
      ['Heliopolis', 'Water', '1', '1', '1', '0', '0', '100%'],
      ['Maadi', 'Electricity', '1', '1', '0', '1', '0', '0%'],
      ['Maadi', 'Water', '1', '1', '1', '0', '0', '100%'],
      ['Nasr City', 'Electricity', '1', '1', '1', '0', '0', '100%'],
      ['Nasr City', 'Water', '1', '1', '0', '1', '0', '0%'],
      ['New Cairo', 'Electricity', '1', '0', '0', '0', '1', '0%'],
    ],
  },
};

export const ROLE_DEFS: Record<string, { n: string; p: string[] }> = {
  ADM: { n: 'MDMS Administrator', p: ['md.edit', 'inst.edit', 'ing.run', 'ing.reprocess', 'vee.config', 'exc.assign', 'exc.work', 'meas.edit', 'usage.run', 'out.send', 'pii', 'audit', 'admin'] },
  OPS: { n: 'Metering Operations', p: ['md.edit', 'inst.edit', 'exc.assign', 'pii'] },
  DQA: { n: 'Data Quality Analyst', p: ['exc.assign', 'exc.work', 'meas.edit', 'pii'] },
  BIL: { n: 'Billing / Downstream Consumer', p: ['usage.run', 'out.send', 'pii'] },
  INT: { n: 'Integration / Support Operator', p: ['ing.run', 'ing.reprocess', 'out.send'] },
  AUD: { n: 'Auditor / Read-only', p: ['audit', 'pii'] },
};

export const PERM_LABELS: Record<string, string> = {
  'md.edit': 'Maintain meters, service points and configurations',
  'inst.edit': 'Record install, remove and exchange',
  'ing.run': 'Run feed, upload and compose messages',
  'ing.reprocess': 'Reprocess failed records',
  'vee.config': 'Change VEE rules',
  'exc.assign': 'Assign exceptions',
  'exc.work': 'Work and resolve exceptions',
  'meas.edit': 'Edit and estimate measurements',
  'usage.run': 'Calculate usage',
  'out.send': 'Send and retry downstream deliveries',
  pii: 'See customer names and addresses',
  audit: 'View audit log',
  admin: 'Users, roles and settings',
};

export const users = [
  { user: 'u.adm', name: 'Amr Fawzy', role: 'ADM', active: true },
  { user: 'u.ops', name: 'Salma Hegazy', role: 'OPS', active: true },
  { user: 'u.dqa', name: 'Khaled Ramzy', role: 'DQA', active: true },
  { user: 'u.dqa2', name: 'Nadia Wahba', role: 'DQA', active: true },
  { user: 'u.bil', name: 'Hossam Adel', role: 'BIL', active: true },
  { user: 'u.int', name: 'Rana Selim', role: 'INT', active: true },
  { user: 'u.aud', name: 'Magdy Lotfy', role: 'AUD', active: true },
];

export const audit = [
  { t: '2026-12-12 22:14', user: 'Khaled Ramzy', role: 'DQA', act: 'Edit intervals', ent: 'Measurement', id: 'EM100002.KWH15@2026-12-11', note: '2 intervals · reason: field check', before: 'Pending', after: 'Final' },
  { t: '2026-12-12 21:02', user: 'Salma Hegazy', role: 'OPS', act: 'Request command', ent: 'Command', id: 'CMD-55', note: 'DISCONNECT EM100088', before: null, after: 'Pending approval' },
  { t: '2026-12-12 18:40', user: 'Amr Fawzy', role: 'ADM', act: 'Activate rule set', ent: 'VEE', id: 'v3', note: 'Draft → Active', before: 'v2', after: 'v3' },
  { t: '2026-12-11 11:05', user: 'Rana Selim', role: 'INT', act: 'Import', ent: 'Import', id: 'IMP-23', note: 'Meters CSV · 8 ok / 1 fail', before: null, after: 'Partial' },
  { t: '2026-12-11 09:40', user: 'system', role: '—', act: 'VEE held', ent: 'IMD', id: 'IMD-10022', note: 'MISS long gap', before: 'Received', after: 'Held' },
  { t: '2026-12-10 14:22', user: 'Amr Fawzy', role: 'ADM', act: 'Change rule', ent: 'VEE', id: 'SPK', note: 'factor 20 → 8', before: '20', after: '8' },
];

export const IFS = [
  { id: 'IF-01', n: 'Electricity readings', src: 'Meter data source (electricity)', tgt: 'MDMS', data: 'Interval and register data, kWh / kVArh' },
  { id: 'IF-02', n: 'Water readings', src: 'Meter data source (water)', tgt: 'MDMS', data: 'Interval and register data, m³' },
  { id: 'IF-03', n: 'Master data sync', src: 'Utility master-data source', tgt: 'MDMS', data: 'Meters, service points, customer references' },
  { id: 'IF-04', n: 'Usage to billing', src: 'MDMS', tgt: 'Billing / CIS', data: 'Usage and bill determinants' },
  { id: 'IF-05', n: 'Identity and monitoring', src: 'MDMS', tgt: 'Identity provider / monitoring', data: 'Sign-in, heartbeat' },
];

export const operations = [
  { iface: 'IF-01 HES electricity', health: 'Healthy', last: '2026-12-12 22:15', thruput: '4.2 msg/s', fails: 3 },
  { iface: 'IF-02 HES water', health: 'Healthy', last: '2026-12-12 22:14', thruput: '1.1 msg/s', fails: 1 },
  { iface: 'IF-04 Billing outbox', health: 'Degraded', last: '2026-12-12 21:50', thruput: '—', fails: 2 },
  { iface: 'Worker ingestion', health: 'Healthy', last: '2026-12-12 22:15', thruput: 'batch 100', fails: 0 },
];

export const districtFinal = [
  { name: '6th October', pct: 94 },
  { name: 'Heliopolis', pct: 96 },
  { name: 'Maadi', pct: 97 },
  { name: 'Mohandessin', pct: 93 },
  { name: 'Nasr City', pct: 95 },
  { name: 'New Cairo', pct: 92 },
];

export const REQS: [string, string, string, string][] = [
  ['FR-MDM-001', 'Unique meter record; duplicate ID rejected', 'Must', 'meters'],
  ['FR-MDM-002', 'Configurations and measuring components', 'Must', 'configurations'],
  ['FR-MDM-003', 'Service points with service type', 'Must', 'service-points'],
  ['FR-MDM-004', 'Install / removal / exchange events with dates', 'Must', 'installations'],
  ['FR-MDM-005', 'Historical meter–service point relationships', 'Should', 'installations'],
  ['FR-MDM-006', 'Mandatory fields and referential integrity', 'Must', 'meters'],
  ['FR-MEAS-001', 'Accept data from approved source interfaces', 'Must', 'ingestion'],
  ['FR-MEAS-002', 'Store as IMD before processing', 'Must', 'ingestion'],
  ['FR-MEAS-003', 'Scalar and interval reading types', 'Must', 'measurements'],
  ['FR-MEAS-004', 'Timestamp, value, UOM, identity, source kept', 'Must', 'measurements'],
  ['FR-MEAS-005', 'Duplicate / idempotency rule', 'Must', 'ingestion'],
  ['FR-MEAS-006', 'Ingestion outcome and error details', 'Must', 'operations'],
  ['FR-MEAS-007', 'Reprocess eligible records, keep history', 'Should', 'ingestion'],
  ['FR-VEE-001', 'Configurable validation rules', 'Must', 'vee-rule-sets'],
  ['FR-VEE-002', 'Exceptions on rule failure', 'Must', 'exceptions'],
  ['FR-VEE-003', 'Rule-driven estimation, flagged', 'Must', 'measurements'],
  ['FR-VEE-004', 'Authorised editing with original and history', 'Must', 'measurements'],
  ['FR-VEE-005', 'Review, assign, resolve exceptions', 'Must', 'exceptions'],
  ['FR-VEE-006', 'Quality indicators V/E/D/R/P', 'Must', 'measurements'],
  ['FR-VEE-007', 'Rule sequencing and eligibility', 'Should', 'vee-rule-sets'],
  ['FR-OPS-001', 'Search and review of all records', 'Must', 'search'],
  ['FR-OPS-002', 'Values, units, period, source, quality shown', 'Must', 'measurements'],
  ['FR-OPS-003', 'Operational views of processing and exceptions', 'Should', 'dashboard'],
  ['FR-OPS-004', 'Approved reports and exports', 'TBD', 'reports'],
  ['FR-OPS-005', 'Role-based visibility and restrictions', 'Must', 'admin-users'],
  ['FR-OUT-001', 'Outputs to approved downstream consumers', 'TBD', 'usage'],
  ['FR-OUT-002', 'Usage and bill determinant calculation', 'TBD', 'usage'],
  ['FR-OUT-003', 'Delivery status and safe retry', 'Should', 'usage'],
  ['NFR-SEC-001', 'Authentication and role-based authorisation', 'Must', 'admin-users'],
  ['NFR-SEC-002', 'Protection in transit and at rest', 'Must', ''],
  ['NFR-SEC-003', 'Audit of security and data changes', 'Must', 'audit'],
  ['NFR-AV-001', 'Availability target', 'TBD', ''],
  ['NFR-PERF-001', 'Performance targets', 'TBD', ''],
  ['NFR-SCAL-001', 'Sizing for volumes and growth', 'TBD', ''],
  ['NFR-RES-001', 'Backup, restore, DR, RPO/RTO', 'TBD', 'admin-settings'],
  ['NFR-USE-001', 'Clear statuses and actionable errors', 'Should', 'exceptions'],
  ['NFR-MAINT-001', 'Controlled, audited configuration changes', 'Must', 'vee-rule-sets'],
];

export const QN = { V: 'Validated', E: 'Estimated', D: 'Edited', R: 'Rejected / invalid', P: 'Pending' } as const;
