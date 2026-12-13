// Thin client for the simulator's own REST API (/api/v1/sim). No CDN, no external calls.

export type DefectType =
  | 'MissingIntervals'
  | 'Spike'
  | 'Negative'
  | 'ZeroDay'
  | 'WrongUnit'
  | 'Duplicate'
  | 'Malformed'
  | 'UnknownMeter'
  | 'RegisterDecrease'
  | 'RegisterMismatch';

export const ALL_DEFECTS: DefectType[] = [
  'MissingIntervals',
  'Spike',
  'Negative',
  'ZeroDay',
  'WrongUnit',
  'Duplicate',
  'Malformed',
  'UnknownMeter',
  'RegisterDecrease',
  'RegisterMismatch',
];

export interface FeedSettings {
  ratePerSecond: number;
  batchSize: number;
  defectPercent: number;
  defectTypes: DefectType[];
  latePercent: number;
  lateDelayMinutes: number;
  correctionPercent: number;
  eventsPerMeterPerDay: number;
  commissionPerDay: number;
  commandPollSeconds: number;
  commandFailurePercent: number;
}

export interface BackfillProgress {
  running: boolean;
  runId: number | null;
  from: string;
  to: string;
  meters: number;
  done: number;
  total: number;
  messages: number;
  error: string | null;
}

export interface Status {
  nowUtc: string;
  today: string;
  collectingDate: string;
  timeZone: string;
  provider: string;
  databaseConfigured: boolean;
  databaseError: string | null;
  seed: number;
  meters: number;
  feed: { running: boolean; runId: number | null; planned: number; remaining: number };
  counters: Record<string, number>;
  settings: FeedSettings;
  backfill: BackfillProgress | null;
  hesCounts: Record<string, number> | null;
}

export interface Scenario {
  name: string;
  sends: string;
  expectedInMdms: string;
}

export interface DstDay {
  date: string;
  hours: number;
  quarterHours: number;
  hourly: number;
}

export interface MessageInfo {
  sentAtUtc: string;
  batchRef: string;
  corrId: string;
  meterNo: string;
  readDate: string;
  intervals: number;
  isLate: boolean;
  isResend: boolean;
  defect: string | null;
  origin: string;
}

export interface CommandInfo {
  commandRef: string;
  meterNo: string;
  commandType: string;
  requestedAtUtc: string;
  status: string;
  resultCode: string | null;
  resultText: string | null;
  resultBatchRef: string | null;
}

export interface EventInfo {
  occurredAtUtc: string;
  eventRef: string;
  meterNo: string;
  eventCode: string;
  severity: string;
  details: string | null;
}

export interface FleetMeter {
  meterNo: string;
  serviceType: string;
  configCode: string;
  model: string;
  customerClass: string;
  relayState: string;
  isRollover: boolean;
  isCommissioned: boolean;
}

export interface LogLine {
  atUtc: string;
  level: string;
  text: string;
}

const BASE = 'api/v1/sim';
const KEY_STORAGE = 'hessim.apiKey';

export function getApiKey(): string {
  try {
    return sessionStorage.getItem(KEY_STORAGE) ?? '';
  } catch {
    return '';
  }
}

export function setApiKey(value: string): void {
  try {
    sessionStorage.setItem(KEY_STORAGE, value);
  } catch {
    /* storage unavailable: key is kept for this page only */
  }
}

export class ApiError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

async function request(path: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers);
  const key = getApiKey();
  if (key) headers.set('X-Api-Key', key);
  if (init.body) headers.set('Content-Type', 'application/json');
  const res = await fetch(`${BASE}${path}`, { ...init, headers });
  if (!res.ok) {
    let detail = res.statusText;
    try {
      const body = await res.json();
      detail = body.detail ?? body.message ?? detail;
    } catch {
      /* not JSON */
    }
    throw new ApiError(res.status, `${res.status} ${detail}`);
  }
  return res;
}

async function json<T>(path: string, init?: RequestInit): Promise<T> {
  return (await (await request(path, init)).json()) as T;
}

export const api = {
  status: () => json<Status>('/status'),
  start: () => json<unknown>('/start', { method: 'POST' }),
  stop: () => json<unknown>('/stop', { method: 'POST' }),
  saveSettings: (s: Partial<FeedSettings>) => json<FeedSettings>('/settings', { method: 'PUT', body: JSON.stringify(s) }),
  scenarios: () => json<Scenario[]>('/scenarios'),
  runScenario: (name: string) => json<{ summary: string; runId: number }>(`/scenarios/${encodeURIComponent(name)}`, { method: 'POST' }),
  backfill: (body: { from: string; to: string; meters?: number | null; defectPercent?: number | null }) =>
    json<unknown>('/backfill', { method: 'POST', body: JSON.stringify(body) }),
  dstDays: (year: number) => json<DstDay[]>(`/dst-days/${year}`),
  messages: () => json<MessageInfo[]>('/messages'),
  commands: () => json<CommandInfo[]>('/commands'),
  events: () => json<EventInfo[]>('/events'),
  log: () => json<LogLine[]>('/log'),
  fleet: (offset = 0, limit = 100, q = '') =>
    json<{ total: number; items: FleetMeter[] }>(`/fleet?offset=${offset}&limit=${limit}&q=${encodeURIComponent(q)}`),
  commission: (count: number) => json<{ meters: { meterNo: string }[] }>('/fleet/commission', { method: 'POST', body: JSON.stringify({ count }) }),
  masterdata: async () => (await request('/masterdata')).blob(),
};
