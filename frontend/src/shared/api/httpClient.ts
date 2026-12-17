import { ApiError, kindFromStatus, parseProblemBody } from './errors';
import type { HesSimApi, MdmsApi } from './MdmsApi';
import { pageParams, toSearchParams } from './query';
import type {
  DeviceEvent,
  ExceptionDetail,
  ExceptionFull,
  ImdDetail,
  ImdDto,
  IngestionToday,
  InjectResult,
  InterfaceMessage,
  LandingDto,
  ManualMessage,
  MeasurementDetail,
  RemoteCommand,
  Rule,
  RuleSet,
  TrialResult,
  AccountDto,
  ConfigDto,
  DailyValue,
  DeviceDetail,
  DeviceDto,
  ImportDetail,
  ImportJob,
  InstallationDto,
  LandingKey,
  Lookups,
  MeasurementDay,
  ServicePointDto,
  UsageTxn,
  AuditEntry,
  AuthConfig,
  Backlog,
  Dashboard,
  ExceptionSummary,
  MeResponse,
  Paged,
  SearchResult,
  SimMessage,
  SimSettings,
  SimStatus,
  TokenResponse,
} from './types';

export interface HttpClientOptions {
  baseUrl: string;
  getAccessToken: () => string | null;
  onUnauthorized?: () => void;
}

export type QueryValues = Record<string, string | number | boolean | undefined | null>;

export interface RequestInit {
  body?: unknown;
  /** Multipart body (file upload); sent instead of JSON. */
  form?: FormData;
  /** Return the raw body as a Blob (file download). */
  blob?: boolean;
  signal?: AbortSignal;
  auth?: boolean;
  query?: QueryValues;
}

export type Requester = <T>(method: string, path: string, init?: RequestInit) => Promise<T>;

async function readBody(response: Response): Promise<unknown> {
  const text = await response.text();
  if (!text) return undefined;
  const ct = response.headers.get('content-type') ?? '';
  if (ct.includes('application/json') || ct.includes('application/problem+json')) {
    try {
      return JSON.parse(text) as unknown;
    } catch {
      throw new ApiError({ kind: 'server', message: 'Invalid JSON response', status: response.status });
    }
  }
  // Never surface HTML/stack traces to the UI.
  if (text.trimStart().startsWith('<')) {
    throw new ApiError({ kind: kindFromStatus(response.status), message: `HTTP ${response.status}`, status: response.status });
  }
  return text;
}

function retryAfterSeconds(response: Response): number | undefined {
  const raw = response.headers.get('Retry-After');
  if (!raw) return undefined;
  const n = Number(raw);
  return Number.isFinite(n) ? n : undefined;
}

/** Fetch wrapper: JSON in/out, bearer token, RFC 9457 problem details mapped to ApiError. */
export function createRequester(options: HttpClientOptions): Requester {
  const base = options.baseUrl.replace(/\/$/, '');
  return async function request<T>(method: string, path: string, init?: RequestInit): Promise<T> {
    const url = new URL(`${base}${path}`, window.location.origin);
    if (init?.query) {
      toSearchParams(init.query).forEach((v, k) => url.searchParams.set(k, v));
    }

    const headers: Record<string, string> = { Accept: init?.blob ? '*/*' : 'application/json, application/problem+json' };
    if (init?.body !== undefined && !init.form) headers['Content-Type'] = 'application/json';
    if (init?.auth !== false) {
      const token = options.getAccessToken();
      if (token) headers.Authorization = `Bearer ${token}`;
    }

    let response: Response;
    try {
      response = await fetch(url.toString(), {
        method,
        headers,
        body: init?.form ?? (init?.body !== undefined ? JSON.stringify(init.body) : undefined),
        signal: init?.signal,
      });
    } catch (err) {
      if (err instanceof DOMException && err.name === 'AbortError') {
        throw new ApiError({ kind: 'aborted', message: 'aborted', status: 0 });
      }
      throw new ApiError({ kind: 'network', message: 'network', status: 0 });
    }

    if (response.status === 204) return undefined as T;
    if (init?.blob && response.ok) return (await response.blob()) as T;
    const body = await readBody(response);
    if (!response.ok) {
      const problem = parseProblemBody(body, response.status);
      if (response.status === 401 && init?.auth !== false) options.onUnauthorized?.();
      throw new ApiError({
        kind: kindFromStatus(response.status),
        message: problem.detail ?? problem.title,
        status: response.status,
        code: problem.code,
        correlationId: problem.correlationId,
        fieldErrors: problem.errors ?? {},
        retryAfterSeconds: retryAfterSeconds(response),
        problem,
      });
    }

    return body as T;
  };
}

export function createHttpMdmsApi(options: HttpClientOptions): MdmsApi {
  const request = createRequester(options);
  return {
    getAuthConfig: (signal) => request<AuthConfig>('GET', '/api/v1/auth/config', { auth: false, signal }),
    login: (body, signal) => request<TokenResponse>('POST', '/api/v1/auth/login', { body, auth: false, signal }),
    refresh: (refreshToken, signal) =>
      request<TokenResponse>('POST', '/api/v1/auth/refresh', { body: { refreshToken }, auth: false, signal }),
    logout: (refreshToken, signal) => request<void>('POST', '/api/v1/auth/logout', { body: { refreshToken }, signal }),
    getMe: (signal) => request<MeResponse>('GET', '/api/v1/auth/me', { signal }),
    setMyLocale: async (locale, signal) => {
      await request<boolean>('PUT', '/api/v1/auth/locale', { body: { locale }, signal });
    },

    getDashboard: (days, signal) => request<Dashboard>('GET', '/api/v1/dashboard', { query: { days }, signal }),
    getExceptionSummary: (signal) => request<ExceptionSummary>('GET', '/api/v1/exceptions/summary', { signal }),
    getBacklog: (signal) => request<Backlog>('GET', '/api/v1/ingestion/backlog', { signal }),
    search: (q, limit, signal) => request<SearchResult>('GET', '/api/v1/search', { query: { q, limit }, signal }),
    listAudit: (query, signal) =>
      request<Paged<AuditEntry>>('GET', '/api/v1/admin/audit', {
        query: { ...pageParams(query), username: query.username, action: query.action, entityType: query.entityType, entityId: query.entityId, fromUtc: query.fromUtc, toUtc: query.toUtc },
        signal,
      }),

    getLookups: (signal) => request<Lookups>('GET', '/api/v1/lookups', { signal }),
    listAccounts: (q, signal) => request<Paged<AccountDto>>('GET', '/api/v1/accounts', { query: pageParams(q), signal }),
    getAccount: (id, signal) => request<AccountDto>('GET', `/api/v1/accounts/${id}`, { signal }),
    saveAccount: (id, account, rowVersion) =>
      id === null
        ? request<number>('POST', '/api/v1/accounts', { body: { account } })
        : request<number>('PUT', `/api/v1/accounts/${id}`, { body: { account, rowVersion } }),
    listServicePoints: (q, signal) =>
      request<Paged<ServicePointDto>>('GET', '/api/v1/service-points', {
        query: { ...pageParams(q), serviceType: q.serviceType, districtCode: q.districtCode, status: q.status },
        signal,
      }),
    getServicePoint: (id, signal) => request<ServicePointDto>('GET', `/api/v1/service-points/${id}`, { signal }),
    saveServicePoint: (id, servicePoint, rowVersion) =>
      id === null
        ? request<number>('POST', '/api/v1/service-points', { body: { servicePoint } })
        : request<number>('PUT', `/api/v1/service-points/${id}`, { body: { servicePoint, rowVersion } }),
    listDevices: (q, signal) =>
      request<Paged<DeviceDto>>('GET', '/api/v1/devices', { query: { ...pageParams(q), serviceType: q.serviceType, status: q.status }, signal }),
    getDevice: (id, signal) => request<DeviceDetail>('GET', `/api/v1/devices/${id}`, { signal }),
    saveDevice: (id, device, rowVersion) =>
      id === null
        ? request<number>('POST', '/api/v1/devices', { body: { device } })
        : request<number>('PUT', `/api/v1/devices/${id}`, { body: { device, rowVersion } }),
    listConfigs: (signal) => request<ConfigDto[]>('GET', '/api/v1/configs', { signal }),
    listInstallations: (f, signal) =>
      request<InstallationDto[]>('GET', '/api/v1/installations', { query: { meterNo: f.meterNo, spNo: f.spNo }, signal }),
    searchInstallations: (q, signal) =>
      request<Paged<InstallationDto>>('GET', '/api/v1/installations/search', { query: { ...pageParams(q), state: q.state, eventType: q.eventType }, signal }),
    install: (body) => request<number>('POST', '/api/v1/installations', { body }),
    remove: (id, effectiveToUtc, endRead, reason) =>
      request<boolean>('POST', `/api/v1/installations/${id}/remove`, { body: { effectiveToUtc, endRead, reason } }),
    exchange: (body) => request<number>('POST', '/api/v1/installations/exchange', { body }),
    listImports: (q, signal) => request<Paged<ImportJob>>('GET', '/api/v1/imports', { query: pageParams(q), signal }),
    getImport: (id, signal) => request<ImportDetail>('GET', `/api/v1/imports/${id}`, { signal }),
    runImport: (type, file) => {
      const form = new FormData();
      form.append('file', file);
      form.append('importType', type);
      return request<ImportDetail>('POST', '/api/v1/imports', { form, body: {} });
    },
    importTemplate: (type, format) => request<Blob>('GET', `/api/v1/imports/templates/${type}`, { query: { format }, blob: true }),

    getDaily: (mcId, from, to, signal) => request<DailyValue[]>('GET', `/api/v1/measurements/${mcId}/daily`, { query: { from, to }, signal }),
    searchMeasurements: (q, signal) =>
      request<Paged<MeasurementDay>>('GET', '/api/v1/measurements', {
        query: { ...pageParams(q), meterNo: q.meterNo, from: q.from, to: q.to, status: q.status },
        signal,
      }),
    listExceptions: (q, signal) =>
      request<Paged<ExceptionFull>>('GET', '/api/v1/exceptions', {
        query: {
          ...pageParams(q), meterNo: q.meterNo, status: q.status, severity: q.severity, ruleCode: q.ruleCode, openOnly: q.openOnly,
          serviceType: q.serviceType, assignedTo: q.assignedTo, from: q.from, to: q.to,
        },
        signal,
      }),
    listUsage: (q, signal) => request<Paged<UsageTxn>>('GET', '/api/v1/usage', { query: { ...pageParams(q), spNo: q.spNo, status: q.status }, signal }),
    imdInError: (meterNo, signal) => request<LandingKey[]>('GET', '/api/v1/ingestion/imd-in-error', { query: { meterNo }, signal }),
    reprocess: (messages, reason) => request<number>('POST', '/api/v1/ingestion/reprocess', { body: { messages, reason } }),

    listImd: (q, signal) =>
      request<Paged<ImdDto>>('GET', '/api/v1/ingestion/imd', { query: { ...pageParams(q), status: q.status, meterNo: q.meterNo, corrId: q.corrId, from: q.from, to: q.to }, signal }),
    getImd: (id, readDate, signal) => request<ImdDetail>('GET', `/api/v1/ingestion/imd/${id}/${readDate}`, { signal }),
    ingestionToday: (signal) => request<IngestionToday>('GET', '/api/v1/ingestion/today', { signal }),
    listLanding: (q, signal) => request<Paged<LandingDto>>('GET', '/api/v1/ingestion/landing', { query: { ...pageParams(q), status: q.status, meterNo: q.meterNo }, signal }),
    listInterfaceMessages: (q, signal) =>
      request<Paged<InterfaceMessage>>('GET', '/api/v1/admin/interface-messages', { query: { ...pageParams(q), interfaceCode: q.interfaceCode, outcome: q.outcome, corrId: q.corrId }, signal }),
    searchMeasurementsFull: (q, signal) =>
      request<Paged<MeasurementDay>>('GET', '/api/v1/measurements', {
        query: { ...pageParams(q), meterNo: q.meterNo, from: q.from, to: q.to, status: q.status, serviceType: q.serviceType, channel: q.channel },
        signal,
      }),
    getMeasurement: (mcId, date, signal) => request<MeasurementDetail>('GET', `/api/v1/measurements/${mcId}/${date}`, { signal }),
    editIntervals: (mcId, date, versionNo, edits, reason) => request<number>('POST', `/api/v1/measurements/${mcId}/${date}/edit`, { body: { versionNo, edits, reason } }),
    estimateIntervals: (mcId, date, versionNo, reason, method) =>
      request<number>('POST', `/api/v1/measurements/${mcId}/${date}/estimate`, { body: { versionNo, reason, method } }),
    acceptDay: (mcId, date, versionNo, note) => request<number>('POST', `/api/v1/measurements/${mcId}/${date}/accept`, { body: { versionNo, note } }),
    rejectDay: (mcId, date, versionNo, reason) => request<number>('POST', `/api/v1/measurements/${mcId}/${date}/reject`, { body: { versionNo, reason } }),
    getException: (id, signal) => request<ExceptionDetail>('GET', `/api/v1/exceptions/${id}`, { signal }),
    exceptionAction: (id, rowVersion, action, resolution, note) =>
      request<string>('POST', `/api/v1/exceptions/${id}/actions`, { body: { rowVersion, action, resolution, note } }),
    assignExceptions: (ids, username) => request<number>('POST', '/api/v1/exceptions/assign', { body: { ids, username } }),
    listAssignees: (signal) => request<{ username: string; displayName: string }[]>('GET', '/api/v1/exceptions/assignees', { signal }),
    listRuleSets: (signal) => request<RuleSet[]>('GET', '/api/v1/vee/rule-sets', { signal }),
    getRules: (id, signal) => request<Rule[]>('GET', `/api/v1/vee/rule-sets/${id}/rules`, { signal }),
    createRuleDraft: (reason) => request<number>('POST', '/api/v1/vee/rule-sets', { body: { reason } }),
    updateRules: (id, rowVersion, rules) => request<number>('PUT', `/api/v1/vee/rule-sets/${id}/rules`, { body: { rowVersion, rules } }),
    activateRuleSet: (id, rowVersion) => request<number>('POST', `/api/v1/vee/rule-sets/${id}/activate`, { body: { rowVersion } }),
    deleteRuleDraft: (id) => request<boolean>('DELETE', `/api/v1/vee/rule-sets/${id}`),
    testRules: (id, meterNo, date, scenario) => request<TrialResult>('POST', `/api/v1/vee/rule-sets/${id}/test`, { body: { meterNo, date, scenario } }),
    listEvents: (q, signal) =>
      request<Paged<DeviceEvent>>('GET', '/api/v1/events', { query: { ...pageParams(q), meterNo: q.meterNo, severity: q.severity, status: q.status, eventCode: q.eventCode }, signal }),
    acknowledgeEvents: (ids, note) => request<number>('POST', '/api/v1/events/acknowledge', { body: { ids, note } }),
    listCommands: (q, signal) => request<Paged<RemoteCommand>>('GET', '/api/v1/commands', { query: { ...pageParams(q), status: q.status, meterNo: q.meterNo }, signal }),
    requestCommand: (meterNo, commandType, reason) => request<RemoteCommand>('POST', '/api/v1/commands', { body: { meterNo, commandType, reason } }),
    approveCommand: (id, rowVersion) => request<RemoteCommand>('POST', `/api/v1/commands/${id}/approve`, { body: { rowVersion } }),
    rejectCommand: (id, rowVersion, reason) => request<RemoteCommand>('POST', `/api/v1/commands/${id}/reject`, { body: { rowVersion, reason } }),
    cancelCommand: (id, rowVersion) => request<RemoteCommand>('POST', `/api/v1/commands/${id}/cancel`, { body: { rowVersion } }),
  };
}

export function createHttpSimApi(baseUrl: string | undefined): HesSimApi {
  const enabled = !!baseUrl;
  const request = createRequester({ baseUrl: baseUrl ?? '', getAccessToken: () => null });
  const sim = '/api/v1/sim';
  return {
    enabled,
    status: (signal) => request<SimStatus>('GET', `${sim}/status`, { auth: false, signal }),
    start: async () => {
      await request('POST', `${sim}/start`, { auth: false }).catch((e: unknown) => {
        if (!(e instanceof ApiError && e.status === 409)) throw e; // already running
      });
    },
    stop: async () => {
      await request('POST', `${sim}/stop`, { auth: false });
    },
    updateSettings: (patch) => request<SimSettings>('PUT', `${sim}/settings`, { body: patch, auth: false }),
    send: async (count) => (await request<{ sent: number }>('POST', `${sim}/send`, { body: { count }, auth: false })).sent,
    backfill: async (body) => {
      await request('POST', `${sim}/backfill`, { body, auth: false });
    },
    messages: (signal) => request<SimMessage[]>('GET', `${sim}/messages`, { auth: false, signal }),
    inject: (messages) => request<InjectResult[]>('POST', `${sim}/inject`, { body: { messages }, auth: false }),
    compose: (meterNo, date, defect) =>
      request<{ message: ManualMessage; defect: string | null }>('GET', `${sim}/compose`, { query: { meterNo, date, defect: defect ?? undefined }, auth: false }),
  };
}
