/** Opaque identifiers — treat as strings; do not coerce to JS number without a verified contract. */
export type OpaqueId = string;

export type Commodity = 'electricity' | 'water';

export type AuthMode = 'Jwt' | 'Oidc' | 'None';

export interface AuthConfig {
  mode: AuthMode;
  oidc?: {
    authority: string;
    clientId: string;
    scope: string;
  };
  noneUsername?: string;
}

export interface SessionUser {
  id: OpaqueId;
  username: string;
  displayName: string;
  roles: string[];
  permissions: string[];
  locale: string;
  timeZone: string;
  identityKind: 'local' | 'sso' | 'demo';
}

export interface ProblemDetails {
  type?: string;
  title: string;
  status: number;
  detail?: string;
  instance?: string;
  code?: string;
  correlationId?: string;
  errors?: Record<string, string[]>;
}

export interface PageQuery {
  page?: number;
  size?: number;
  q?: string;
  sort?: string;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  size: number;
}

export interface DashboardSnapshot {
  asOfUtc: string;
  timeZone: string;
  meters: { electricity: number; water: number };
  completenessYesterday: {
    validatedChannelDays: number;
    installedChannels: number;
    /** null when denominator is zero or data absent — do not treat as 0% healthy */
    ratio: number | null;
  };
  openExceptions: { errors: number; warnings: number };
  landingBacklog: number;
  trend14Days: Array<{
    businessDate: string;
    validated: number;
    held: number;
    exceptions: number;
  }>;
  validatedConsumption: Array<{
    businessDate: string;
    electricityKwh: number | null;
    waterM3: number | null;
  }>;
  needsAttention: Array<{
    kind: 'event' | 'command';
    id: OpaqueId;
    summary: string;
    href: string;
  }>;
  billing30Days: Array<{
    status: string;
    count: number;
  }>;
}

export type ImdStatus = 'Valid' | 'Held' | 'Failed' | 'Duplicate' | 'Pending';

export interface ImdListItem {
  id: OpaqueId;
  receivedAtUtc: string;
  source: string;
  meterNo: string;
  commodity: Commodity;
  channelCode: string;
  businessDate: string;
  status: ImdStatus;
  detail: string | null;
  correlationId: string | null;
  reprocessEligible: boolean;
}

export interface ImdListQuery extends PageQuery {
  status?: ImdStatus | '';
  meterNo?: string;
  commodity?: Commodity | '';
  source?: string;
  correlationId?: string;
  fromUtc?: string;
  toUtc?: string;
}

export interface ImdBacklog {
  waiting: number;
  processing: number;
  processedLast2Days: number;
  failedLast2Days: number;
}

export interface ReprocessResult {
  accepted: OpaqueId[];
  ineligible: Array<{ id: OpaqueId; reason: string }>;
}

export interface LoginRequest {
  username: string;
  password: string;
}

export interface LoginResult {
  accessToken: string;
  expiresAtUtc: string;
  user: SessionUser;
}
