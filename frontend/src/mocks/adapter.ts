import { ApiError } from '@/shared/api/errors';
import type { MdmsApi } from '@/shared/api/MdmsApi';
import type {
  AuthConfig,
  ImdListQuery,
  LoginRequest,
  OpaqueId,
  SessionUser,
} from '@/shared/api/types';
import {
  createDashboardFixture,
  createImdFixtures,
  DEMO_ACCOUNTS,
} from './data';

export interface MockAdapterOptions {
  /** Artificial delay for list calls (ms). */
  latencyMs?: number;
  /** When true, listImd fails once then succeeds (error/recovery tests). */
  failListOnce?: boolean;
}

function sleep(ms: number, signal?: AbortSignal): Promise<void> {
  if (ms <= 0) return Promise.resolve();
  return new Promise((resolve, reject) => {
    const t = window.setTimeout(() => resolve(), ms);
    signal?.addEventListener(
      'abort',
      () => {
        window.clearTimeout(t);
        reject(new ApiError({ kind: 'aborted', message: 'aborted', status: 0 }));
      },
      { once: true },
    );
  });
}

/**
 * Deterministic mock behind the same typed interface as HTTP.
 * Labeled for demo/UAT fixtures only — production builds must not fall back here silently.
 */
export function createMockMdmsApi(options: MockAdapterOptions = {}): MdmsApi {
  const latency = options.latencyMs ?? 80;
  let imd = createImdFixtures();
  let currentUser: SessionUser | null = null;
  let failListOnce = options.failListOnce ?? false;

  const requireUser = (): SessionUser => {
    if (!currentUser) {
      throw new ApiError({
        kind: 'unauthorized',
        message: 'Not signed in',
        status: 401,
        code: 'auth.unauthorized',
      });
    }
    return currentUser;
  };

  return {
    async getAuthConfig(): Promise<AuthConfig> {
      return { mode: 'Jwt' };
    },

    async login(request: LoginRequest) {
      await sleep(latency);
      const account = DEMO_ACCOUNTS.find(
        (a) => a.username === request.username && a.password === request.password,
      );
      if (!account) {
        throw new ApiError({
          kind: 'unauthorized',
          message: 'Invalid credentials',
          status: 401,
          code: 'auth.invalid_credentials',
        });
      }
      currentUser = { ...account.user, permissions: [...account.user.permissions] };
      const expires = new Date(Date.now() + 15 * 60_000).toISOString();
      return {
        accessToken: `mock.${account.username}.${Date.now()}`,
        expiresAtUtc: expires,
        user: currentUser,
      };
    },

    async logout() {
      currentUser = null;
    },

    async getMe() {
      return { ...requireUser() };
    },

    async setMyLocale(locale: string) {
      const user = requireUser();
      currentUser = { ...user, locale };
      return { ...currentUser };
    },

    async getDashboard(signal) {
      requireUser();
      await sleep(latency, signal);
      return createDashboardFixture();
    },

    async getImdBacklog(signal) {
      requireUser();
      await sleep(latency, signal);
      return {
        waiting: 7,
        processing: 1,
        processedLast2Days: 18420,
        failedLast2Days: 26,
      };
    },

    async listImd(query: ImdListQuery, signal) {
      requireUser();
      await sleep(latency, signal);
      if (failListOnce) {
        failListOnce = false;
        throw new ApiError({
          kind: 'server',
          message: 'Simulated ingestion list failure',
          status: 503,
          code: 'ingestion.unavailable',
          correlationId: 'mock-corr-fail',
        });
      }

      let items = [...imd];
      if (query.q) {
        const q = query.q.toLowerCase();
        items = items.filter(
          (r) =>
            r.meterNo.toLowerCase().includes(q) ||
            r.id.toLowerCase().includes(q) ||
            (r.correlationId?.toLowerCase().includes(q) ?? false),
        );
      }
      if (query.status) items = items.filter((r) => r.status === query.status);
      if (query.commodity) items = items.filter((r) => r.commodity === query.commodity);
      if (query.meterNo) items = items.filter((r) => r.meterNo === query.meterNo);
      if (query.source) items = items.filter((r) => r.source === query.source);
      if (query.correlationId)
        items = items.filter((r) => r.correlationId === query.correlationId);

      const page = query.page ?? 1;
      const size = Math.min(query.size ?? 25, 500);
      const start = (page - 1) * size;
      return {
        items: items.slice(start, start + size),
        total: items.length,
        page,
        size,
      };
    },

    async reprocessImd(ids: OpaqueId[], signal) {
      const user = requireUser();
      await sleep(latency, signal);
      if (!user.permissions.includes('ing.reprocess')) {
        throw new ApiError({
          kind: 'forbidden',
          message: 'Missing ing.reprocess',
          status: 403,
          code: 'auth.forbidden',
        });
      }
      const accepted: OpaqueId[] = [];
      const ineligible: Array<{ id: OpaqueId; reason: string }> = [];
      for (const id of ids) {
        const row = imd.find((r) => r.id === id);
        if (!row) {
          ineligible.push({ id, reason: 'not_found' });
        } else if (!row.reprocessEligible) {
          ineligible.push({ id, reason: 'not_eligible' });
        } else {
          accepted.push(id);
          imd = imd.map((r) =>
            r.id === id ? { ...r, status: 'Pending', detail: 'Requeued', reprocessEligible: false } : r,
          );
        }
      }
      return { accepted, ineligible };
    },
  };
}

/** Test helper: force next listImd to fail once. */
export function withFailListOnce(api: MdmsApi): void {
  const original = api.listImd.bind(api);
  let failed = false;
  api.listImd = async (query, signal) => {
    if (!failed) {
      failed = true;
      throw new ApiError({
        kind: 'server',
        message: 'Simulated ingestion list failure',
        status: 503,
        code: 'ingestion.unavailable',
        correlationId: 'mock-corr-fail',
      });
    }
    return original(query, signal);
  };
}
