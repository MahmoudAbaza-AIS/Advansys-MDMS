import { ApiError, kindFromStatus, parseProblemBody } from './errors';
import type { MdmsApi } from './MdmsApi';
import { pageParams, toSearchParams } from './query';
import type {
  AuthConfig,
  DashboardSnapshot,
  ImdBacklog,
  ImdListItem,
  ImdListQuery,
  LoginRequest,
  LoginResult,
  OpaqueId,
  PagedResult,
  ReprocessResult,
  SessionUser,
} from './types';

export interface HttpClientOptions {
  baseUrl: string;
  getAccessToken: () => string | null;
  onUnauthorized?: () => void;
}

async function readBody(response: Response): Promise<unknown> {
  const text = await response.text();
  if (!text) return undefined;
  const ct = response.headers.get('content-type') ?? '';
  if (ct.includes('application/json') || ct.includes('application/problem+json')) {
    try {
      return JSON.parse(text) as unknown;
    } catch {
      throw new ApiError({
        kind: 'server',
        message: 'Invalid JSON response',
        status: response.status,
      });
    }
  }
  // Never surface HTML/stack traces to the UI.
  if (text.trimStart().startsWith('<')) {
    throw new ApiError({
      kind: kindFromStatus(response.status),
      message: `HTTP ${response.status}`,
      status: response.status,
    });
  }
  return text;
}

function retryAfterSeconds(response: Response): number | undefined {
  const raw = response.headers.get('Retry-After');
  if (!raw) return undefined;
  const n = Number(raw);
  return Number.isFinite(n) ? n : undefined;
}

export function createHttpMdmsApi(options: HttpClientOptions): MdmsApi {
  const base = options.baseUrl.replace(/\/$/, '');

  async function request<T>(
    method: string,
    path: string,
    init?: {
      body?: unknown;
      signal?: AbortSignal;
      auth?: boolean;
      query?: Record<string, string | number | boolean | undefined | null>;
    },
  ): Promise<T> {
    const url = new URL(`${base}${path}`, window.location.origin);
    if (init?.query) {
      const params = toSearchParams(init.query);
      params.forEach((v, k) => url.searchParams.set(k, v));
    }

    const headers: Record<string, string> = {
      Accept: 'application/json, application/problem+json',
    };
    if (init?.body !== undefined) {
      headers['Content-Type'] = 'application/json';
    }
    if (init?.auth !== false) {
      const token = options.getAccessToken();
      if (token) headers.Authorization = `Bearer ${token}`;
    }

    let response: Response;
    try {
      response = await fetch(url.toString(), {
        method,
        headers,
        body: init?.body !== undefined ? JSON.stringify(init.body) : undefined,
        signal: init?.signal,
      });
    } catch (err) {
      if (err instanceof DOMException && err.name === 'AbortError') {
        throw new ApiError({ kind: 'aborted', message: 'aborted', status: 0 });
      }
      throw new ApiError({ kind: 'network', message: 'network', status: 0 });
    }

    if (response.status === 204) {
      return undefined as T;
    }

    const body = await readBody(response);

    if (!response.ok) {
      const problem = parseProblemBody(body, response.status);
      if (response.status === 401) {
        options.onUnauthorized?.();
      }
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
  }

  return {
    getAuthConfig: (signal) => request<AuthConfig>('GET', '/api/v1/auth/config', { auth: false, signal }),
    login: (payload: LoginRequest, signal) =>
      request<LoginResult>('POST', '/api/v1/auth/login', { body: payload, auth: false, signal }),
    logout: (signal) => request<void>('POST', '/api/v1/auth/logout', { signal }),
    getMe: (signal) => request<SessionUser>('GET', '/api/v1/auth/me', { signal }),
    setMyLocale: (locale, signal) =>
      request<SessionUser>('PUT', '/api/v1/auth/locale', { body: { locale }, signal }),
    getDashboard: (signal) => request<DashboardSnapshot>('GET', '/api/v1/dashboard', { signal }),
    getImdBacklog: (signal) => request<ImdBacklog>('GET', '/api/v1/ingestion/backlog', { signal }),
    listImd: (query: ImdListQuery, signal) =>
      request<PagedResult<ImdListItem>>('GET', '/api/v1/ingestion/imd', {
        signal,
        query: {
          ...pageParams(query),
          status: query.status,
          meterNo: query.meterNo,
          commodity: query.commodity,
          source: query.source,
          correlationId: query.correlationId,
          fromUtc: query.fromUtc,
          toUtc: query.toUtc,
        },
      }),
    reprocessImd: (ids: OpaqueId[], signal) =>
      request<ReprocessResult>('POST', '/api/v1/ingestion/reprocess', { body: { ids }, signal }),
  };
}
