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

/** Typed MDMS API surface. Mock and HTTP adapters implement the same interface. */
export interface MdmsApi {
  getAuthConfig(signal?: AbortSignal): Promise<AuthConfig>;
  login(request: LoginRequest, signal?: AbortSignal): Promise<LoginResult>;
  logout(signal?: AbortSignal): Promise<void>;
  getMe(signal?: AbortSignal): Promise<SessionUser>;
  setMyLocale(locale: string, signal?: AbortSignal): Promise<SessionUser>;
  getDashboard(signal?: AbortSignal): Promise<DashboardSnapshot>;
  getImdBacklog(signal?: AbortSignal): Promise<ImdBacklog>;
  listImd(query: ImdListQuery, signal?: AbortSignal): Promise<PagedResult<ImdListItem>>;
  reprocessImd(ids: OpaqueId[], signal?: AbortSignal): Promise<ReprocessResult>;
}

export type ApiMode = 'mock' | 'real';

export function resolveApiMode(): ApiMode {
  const raw = (import.meta.env.VITE_API_MODE as string | undefined)?.toLowerCase();
  if (raw === 'real') return 'real';
  if (raw === 'mock') return 'mock';
  // Production must not default to mocks silently.
  if (import.meta.env.PROD) return 'real';
  return 'mock';
}
