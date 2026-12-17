import type { ProblemDetails } from './types';

export type ApiErrorKind =
  | 'validation'
  | 'unauthorized'
  | 'forbidden'
  | 'not_found'
  | 'conflict'
  | 'rate_limited'
  | 'server'
  | 'network'
  | 'aborted'
  | 'unknown';

export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status: number;
  readonly code?: string;
  readonly correlationId?: string;
  readonly fieldErrors: Record<string, string[]>;
  readonly retryAfterSeconds?: number;
  readonly problem?: ProblemDetails;

  constructor(init: {
    kind: ApiErrorKind;
    message: string;
    status: number;
    code?: string;
    correlationId?: string;
    fieldErrors?: Record<string, string[]>;
    retryAfterSeconds?: number;
    problem?: ProblemDetails;
  }) {
    super(init.message);
    this.name = 'ApiError';
    this.kind = init.kind;
    this.status = init.status;
    this.code = init.code;
    this.correlationId = init.correlationId;
    this.fieldErrors = init.fieldErrors ?? {};
    this.retryAfterSeconds = init.retryAfterSeconds;
    this.problem = init.problem;
  }
}

export function kindFromStatus(status: number): ApiErrorKind {
  if (status === 400) return 'validation';
  if (status === 401) return 'unauthorized';
  if (status === 403) return 'forbidden';
  if (status === 404) return 'not_found';
  if (status === 409) return 'conflict';
  if (status === 429) return 'rate_limited';
  if (status >= 500) return 'server';
  return 'unknown';
}

export function parseProblemBody(body: unknown, status: number): ProblemDetails {
  if (body && typeof body === 'object') {
    const o = body as Record<string, unknown>;
    const title =
      typeof o.title === 'string'
        ? o.title
        : typeof o.message === 'string'
          ? o.message
          : `HTTP ${status}`;
    // The MDMS API sends errors as [{ field, code, message }] (FieldError); RFC 9457 style maps are accepted too.
    let errors: Record<string, string[]> | undefined;
    if (Array.isArray(o.errors)) {
      errors = {};
      for (const e of o.errors as Array<Record<string, unknown>>) {
        const field = typeof e.field === 'string' ? e.field : '_';
        (errors[field] ??= []).push(typeof e.message === 'string' ? e.message : String(e.code ?? ''));
      }
    } else if (o.errors && typeof o.errors === 'object') {
      errors = o.errors as Record<string, string[]>;
    }
    return {
      type: typeof o.type === 'string' ? o.type : undefined,
      title,
      status,
      detail: typeof o.detail === 'string' ? o.detail : undefined,
      instance: typeof o.instance === 'string' ? o.instance : undefined,
      code: typeof o.code === 'string' ? o.code : undefined,
      correlationId:
        typeof o.correlationId === 'string'
          ? o.correlationId
          : typeof o.correlation_id === 'string'
            ? o.correlation_id
            : undefined,
      errors,
    };
  }
  return { title: `HTTP ${status}`, status };
}

export function userMessageFor(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.kind === 'network') return 'network';
    if (error.kind === 'aborted') return 'aborted';
    if (error.kind === 'rate_limited') return 'rate_limited';
    if (error.kind === 'unauthorized') return 'unauthorized';
    if (error.kind === 'forbidden') return 'forbidden';
    if (error.kind === 'not_found') return 'not_found';
    if (error.kind === 'conflict') return 'conflict';
    if (error.kind === 'server') return 'server';
    return 'unknown';
  }
  return 'unknown';
}
