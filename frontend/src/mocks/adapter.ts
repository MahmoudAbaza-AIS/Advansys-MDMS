import { ApiError } from '@/shared/api/errors';
import type { HesSimApi, MdmsApi } from '@/shared/api/MdmsApi';
import type { MeResponse, SimSettings, SimStatus, TokenResponse } from '@/shared/api/types';
import { DEFECT_TYPES } from '@/shared/api/types';
import { createDashboardFixture, createSearchFixture, DEMO_ACCOUNTS } from './data';
import { downstreamAdminMock } from './downstreamAdmin';

/**
 * Test double of the MDMS API (unit tests and the Playwright mock smoke only; never used by a build).
 * Methods a test needs but this double does not implement throw `not_mocked` instead of inventing data:
 * tests override them with `Object.assign(api, { method: ... })`.
 */
export function createMockMdmsApi(): MdmsApi {
  let current: MeResponse | null = null;
  const requireUser = (): MeResponse => {
    if (!current) throw new ApiError({ kind: 'unauthorized', message: 'Not signed in', status: 401, code: 'auth.unauthorized' });
    return current;
  };
  const require = (permission: string): void => {
    if (!requireUser().permissions.includes(permission)) {
      throw new ApiError({ kind: 'forbidden', message: `Missing ${permission}`, status: 403, code: 'forbidden' });
    }
  };
  const tokens = (user: MeResponse): TokenResponse => ({
    accessToken: `mock.${user.username}.${Date.now()}`,
    expiresAtUtc: new Date(Date.now() + 15 * 60_000).toISOString(),
    refreshToken: `mock-refresh.${user.username}`,
    refreshExpiresAtUtc: new Date(Date.now() + 12 * 3_600_000).toISOString(),
    user,
  });

  const api: Partial<MdmsApi> = {
    ...downstreamAdminMock(),
    getAuthConfig: async () => ({ mode: 'Jwt', demoMode: true }),
    login: async ({ username, password }) => {
      const a = DEMO_ACCOUNTS.find((x) => x.username === username && x.password === password);
      if (!a) throw new ApiError({ kind: 'unauthorized', message: 'Invalid user name or password.', status: 401, code: 'invalid_credentials' });
      current = { ...a.user, permissions: [...a.user.permissions] };
      return tokens(current);
    },
    refresh: async () => tokens(requireUser()),
    logout: async () => {
      current = null;
    },
    getMe: async () => ({ ...requireUser() }),
    setMyLocale: async (locale) => {
      current = { ...requireUser(), locale };
    },
    getDashboard: async () => {
      require('report.view');
      return createDashboardFixture();
    },
    getExceptionSummary: async () => {
      requireUser();
      return { byStatus: [{ status: 'OPEN', count: 12 }], openByRule: [{ status: 'SUM', count: 4 }], openBlocking: 5 };
    },
    getBacklog: async () => {
      requireUser();
      return { landing: [{ status: 'PROCESSED', count: 100 }], events: [], commissioning: [], outbox: [], usageRequests: [], oldestNewUtc: null, imdInError: 3 };
    },
    search: async (q) => {
      requireUser();
      return createSearchFixture(q);
    },
  };
  const auditList = api.listAudit!;
  api.listAudit = async (query, signal) => {
    require('audit.view');
    return auditList(query, signal);
  };

  return new Proxy(api, {
    get(target, prop: string) {
      const value = (target as Record<string, unknown>)[prop];
      if (value !== undefined) return value;
      return async () => {
        throw new ApiError({ kind: 'server', message: `${prop} is not implemented in the mock API`, status: 501, code: 'not_mocked' });
      };
    },
  }) as MdmsApi;
}

/** Test double of the HES simulator control API. */
export function createMockSimApi(): HesSimApi {
  let running = false;
  let settings: SimSettings = {
    ratePerSecond: 1, batchSize: 100, defectPercent: 25, defectTypes: [...DEFECT_TYPES], latePercent: 5, lateDelayMinutes: 20,
    correctionPercent: 30, eventsPerMeterPerDay: 0.02, commissionPerDay: 2, commandPollSeconds: 5, commandFailurePercent: 5,
  };
  let sent = 0;
  const status = (): SimStatus => ({
    nowUtc: new Date().toISOString(), today: '2026-12-16', collectingDate: '2026-12-15', timeZone: 'Africa/Cairo',
    databaseConfigured: true, databaseError: null, meters: 2000,
    feed: { running, runId: running ? 1 : null, planned: 2000, remaining: 2000 - sent },
    counters: { sent }, settings, backfill: null, hesCounts: null,
  });
  return {
    enabled: true,
    status: async () => status(),
    start: async () => { running = true; },
    stop: async () => { running = false; },
    updateSettings: async (patch) => (settings = { ...settings, ...patch }),
    send: async (count) => { sent += count; return count; },
    backfill: async () => undefined,
    messages: async () => [],
    inject: async (messages) => messages.map((_, i) => ({ index: i + 1, msgId: `M${i + 1}`, outcome: 'Sent' as const, errors: [], corrId: null })),
    compose: async (meterNo, date) => ({ message: { msgId: 'MAN-1', meterId: meterNo, date, channels: [] }, defect: null }),
  };
}
