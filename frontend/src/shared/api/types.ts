/**
 * Types matching the MDMS API contracts (backend/src/Advansys.Mdms.Application, camelCase JSON) and the HES simulator API.
 * Database ids are 64-bit identities well below Number.MAX_SAFE_INTEGER, so they are numbers.
 */

export type Id = number;
export type IsoDate = string; // yyyy-MM-dd (local business date)
export type IsoUtc = string; // ISO date-time, UTC

export type ServiceType = 'E' | 'W';

// ---------- common ----------

export interface Paged<T> {
  items: T[];
  total: number;
  page: number;
  size: number;
}

export interface PageQuery {
  page?: number;
  size?: number;
  q?: string;
}

export interface StatusCount {
  status: string;
  count: number;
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

// ---------- auth (Features/Auth/Auth.cs) ----------

export type AuthMode = 'Jwt' | 'Oidc' | 'None';

export interface AuthConfig {
  mode: AuthMode;
  authority?: string | null;
  clientId?: string | null;
  scopes?: string | null;
  demoMode: boolean;
}

export interface MeResponse {
  id: Id;
  username: string;
  displayName: string;
  locale: string;
  roles: string[];
  permissions: string[];
  piiVisible: boolean;
  authMode: AuthMode;
  /** Display / business time zone (setting display.time_zone, default Africa/Cairo). */
  timeZone?: string | null;
}

export interface TokenResponse {
  accessToken: string;
  expiresAtUtc: IsoUtc;
  refreshToken: string;
  refreshExpiresAtUtc: IsoUtc;
  user: MeResponse;
}

export interface LoginRequest {
  username: string;
  password: string;
}

// ---------- dashboard (Features/Reports/Reports.cs) ----------

export interface TrendPoint {
  date: IsoDate;
  finalDays: number;
  pendingDays: number;
  electricityKwh: number | null;
  waterM3: number | null;
}

export interface RuleCount {
  ruleCode: string;
  name: string | null;
  severity: 'ERROR' | 'WARNING' | string;
  count: number;
}

export interface DistrictCompleteness {
  code: string;
  name: string;
  expectedChannelDays: number;
  finalChannelDays: number;
  pct: number | null;
}

export interface Dashboard {
  timeZone: string;
  today: IsoDate;
  meters: number;
  electricityMeters: number;
  waterMeters: number;
  installedMeters: number;
  completenessYesterdayPct: number;
  openExceptions: number;
  blockingExceptions: number;
  landingBacklog: number;
  eventsAwaitingAck: number;
  commandsAwaitingApproval: number;
  outboxPending: number;
  outboxDead: number;
  trend: TrendPoint[];
  electricityFinalPctYesterday: number | null;
  waterFinalPctYesterday: number | null;
  openErrors: number;
  openWarnings: number;
  heldDays: number;
  firstPassPctToday: number | null;
  imdToday: number;
  deliveredToday: number;
  deliveredLast30Days: number;
  failedDeliveries: number;
  openByRule: RuleCount[] | null;
  districtsYesterday: DistrictCompleteness[] | null;
}

export interface ExceptionSummary {
  byStatus: StatusCount[];
  openByRule: StatusCount[];
  openBlocking: number;
}

export interface Backlog {
  landing: StatusCount[];
  events: StatusCount[];
  commissioning: StatusCount[];
  outbox: StatusCount[];
  usageRequests: StatusCount[];
  oldestNewUtc: IsoUtc | null;
  /** Messages with an open DEV, INST, UOM or CNT exception ("IMD in error"). */
  imdInError: number;
}

// ---------- search (Features/Search/Search.cs) ----------

export type SearchKind = 'meter' | 'service-point' | 'account' | 'exception' | 'imd' | 'usage' | 'message';

export interface SearchHit {
  kind: SearchKind;
  id: Id;
  /** What a detail view opens; for IMD "id|yyyy-MM-dd". */
  key: string;
  title: string;
  detail: string | null;
  status: string | null;
  date: IsoDate | null;
}

export interface SearchResult {
  query: string;
  meters: SearchHit[];
  servicePoints: SearchHit[];
  accounts: SearchHit[];
  exceptions: SearchHit[];
  imd: SearchHit[];
  usage: SearchHit[];
  messages: SearchHit[];
}

// ---------- audit (Features/Admin/Admin.cs) ----------

export interface AuditEntry {
  id: Id;
  occurredAtUtc: IsoUtc;
  username: string;
  roleCodes: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  beforeData: string | null;
  afterData: string | null;
  note: string | null;
  clientIp: string | null;
  corrId: string | null;
  chainId: string;
  chainSeq: number;
  prevHash: string | null;
  rowHash: string;
}

export interface AuditQuery extends PageQuery {
  username?: string;
  action?: string;
  entityType?: string;
  entityId?: string;
  fromUtc?: IsoUtc;
  toUtc?: IsoUtc;
}

// ---------- HES simulator (hes-simulator/.../Api/SimApi.cs) ----------

export const DEFECT_TYPES = [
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
] as const;
export type DefectType = (typeof DEFECT_TYPES)[number];

export interface SimSettings {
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

export interface SimStatus {
  nowUtc: IsoUtc;
  today: IsoDate;
  collectingDate: IsoDate;
  timeZone: string;
  databaseConfigured: boolean;
  databaseError: string | null;
  meters: number;
  feed: { running: boolean; runId: number | null; planned: number; remaining: number };
  counters: Record<string, number>;
  settings: SimSettings;
  backfill: unknown;
  hesCounts: Record<string, number> | null;
}

export interface SimMessage {
  sentAtUtc: IsoUtc;
  batchRef: string;
  corrId: string;
  meterNo: string;
  readDate: IsoDate;
  intervals: number;
  isLate: boolean;
  isResend: boolean;
  defect: string | null;
  origin: string;
}

// ---------- master data (Features/MasterData) ----------

export interface Lookup {
  code: string;
  name: string;
}

export interface Lookups {
  districts: Lookup[];
  tariffs: Lookup[];
  configs: Lookup[];
  uoms: Lookup[];
  touSchedules: Lookup[];
  timeZone: string;
}

export interface AccountDto {
  id: Id;
  accountNo: string;
  customerName: string | null;
  phone: string | null;
  email: string | null;
  customerClass: string;
  status: string;
  source: string;
  rowVersion: number;
  masked: boolean;
}

export interface AccountInput {
  accountNo: string;
  customerName: string;
  phone?: string | null;
  email?: string | null;
  customerClass: string;
  status: string;
}

export interface ServicePointDto {
  id: Id;
  spNo: string;
  serviceType: ServiceType;
  premiseClass: string;
  districtCode: string;
  addressLine: string | null;
  latitude: number | null;
  longitude: number | null;
  tariffCode: string;
  accountNo: string | null;
  status: string;
  source: string;
  meterNo: string | null;
  rowVersion: number;
  masked: boolean;
  customerName: string | null;
}

export interface ServicePointInput {
  spNo: string;
  serviceType: ServiceType;
  districtCode: string;
  addressLine: string;
  tariffCode: string;
  accountNo?: string | null;
  premiseClass: string;
  latitude?: number | null;
  longitude?: number | null;
  status?: string;
}

export interface DeviceDto {
  id: Id;
  meterNo: string;
  serviceType: ServiceType;
  configCode: string;
  manufacturer: string;
  model: string;
  serialNo: string;
  firmware: string | null;
  status: string;
  source: string;
  commissionedAtUtc: IsoUtc | null;
  spNo: string | null;
  rowVersion: number;
  /** D-1 data status of the primary channel (FINAL / PENDING), null = missing. */
  d1Status: string | null;
}

export interface ChannelDto {
  id: Id;
  mcCode: string;
  channelCode: string;
  uomCode: string;
  channelKind: 'I' | 'S';
  intervalMinutes: number | null;
  dialMax: number | null;
  isActive: boolean;
}

export interface InstallationDto {
  id: Id;
  meterNo: string;
  spNo: string;
  eventType: string;
  effectiveFromUtc: IsoUtc;
  effectiveToUtc: IsoUtc | null;
  startRead: number | null;
  endRead: number | null;
  replacedMeterNo: string | null;
  installReason: string | null;
  removalReason: string | null;
  createdBy: string | null;
  createdAtUtc: IsoUtc;
}

export interface DeviceDetail {
  device: DeviceDto;
  channels: ChannelDto[];
  installations: InstallationDto[];
}

export interface DeviceInput {
  meterNo: string;
  serialNo: string;
  configCode: string;
  manufacturer: string;
  model: string;
  firmware?: string | null;
  status?: string;
}

export interface ConfigChannel {
  id: Id;
  channelCode: string;
  measurementType: string;
  uomCode: string;
  channelKind: 'I' | 'S';
  intervalMinutes: number | null;
  dialMax: number | null;
}

export interface ConfigDto {
  id: Id;
  code: string;
  name: string;
  serviceType: ServiceType;
  isActive: boolean;
  channels: ConfigChannel[];
  meterCount: number;
  componentCount: number;
}

export interface InstallInput {
  meterNo: string;
  spNo: string;
  effectiveFromUtc: IsoUtc;
  startRead?: number | null;
  reason?: string | null;
}

export interface ExchangeInput {
  oldMeterNo: string;
  newMeterNo: string;
  effectiveAtUtc: IsoUtc;
  oldEndRead?: number | null;
  newStartRead?: number | null;
  reason?: string | null;
}

export interface ListFilter extends PageQuery {
  serviceType?: string;
  status?: string;
  districtCode?: string;
  state?: string;
  eventType?: string;
}

export interface ImportJob {
  id: Id;
  jobNo: string;
  importType: string;
  fileFormat: string;
  fileName: string;
  status: string;
  totalRows: number;
  okRows: number;
  createdRows: number;
  updatedRows: number;
  unchangedRows: number;
  failedRows: number;
  createdBy: string;
  createdAtUtc: IsoUtc;
  finishedAtUtc: IsoUtc | null;
}

export interface ImportDetail {
  job: ImportJob;
  errors: { rowNo: number; fieldName: string | null; message: string }[];
}

export type ImportType = 'ACCOUNT' | 'SERVICE_POINT' | 'DEVICE' | 'INSTALL';

// ---------- measurements / exceptions / usage used by the 360° dialogs ----------

export interface DailyValue {
  readDate: IsoDate;
  totalValue: number | null;
  status: string;
  missingCount: number;
  estimatedCount: number;
  editedCount: number;
  rejectedCount: number;
}

export interface MeasurementDay {
  id: Id;
  mcId: Id;
  mcCode: string;
  meterNo: string;
  channelCode: string;
  uomCode: string;
  channelKind: 'I' | 'S';
  readDate: IsoDate;
  status: string;
  versionNo: number;
  totalValue: number | null;
  intervalCount: number;
  missingCount: number;
  estimatedCount: number;
  editedCount: number;
  rejectedCount: number;
  ruleSetVersion: number | null;
  isRollover: boolean;
}

export interface ExceptionDto {
  id: Id;
  exceptionNo: string;
  ruleCode: string;
  severity: string;
  status: string;
  isBlocking: boolean;
  meterNo: string;
  mcId: Id | null;
  readDate: IsoDate;
  message: string;
  detail: string | null;
  assignedTo: string | null;
  ruleSetVersion: number | null;
  resolutionCode: string | null;
  createdAtUtc: IsoUtc;
  resolvedAtUtc: IsoUtc | null;
  rowVersion: number;
}

export interface UsageTxn {
  id: Id;
  txnNo: string;
  spNo: string;
  accountNo: string | null;
  serviceType: ServiceType;
  periodStart: IsoDate;
  periodEnd: IsoDate;
  status: string;
  idempotencyKey: string;
  versionNo: number;
  estimatedCount: number;
  editedCount: number;
  missingCount: number;
  issueCount: number;
  calculatedAtUtc: IsoUtc;
  calculatedBy: string;
}

export interface LandingKey {
  id: Id;
  readDate: IsoDate;
}

// ---------- ingestion (Features/Measurements, Features/Admin) ----------

export interface ImdDto {
  id: Id;
  hesBatchId: Id;
  readDate: IsoDate;
  batchRef: string;
  corrId: string | null;
  sourceSystem: string;
  meterNo: string;
  channelCode: string;
  mcId: Id | null;
  uomCode: string;
  status: string;
  errorText: string | null;
  receivedAtUtc: IsoUtc;
  processedAtUtc: IsoUtc | null;
  ruleSetVersion: number | null;
  measurementVersion: number | null;
  reprocessCount: number;
}

export interface LandingDto {
  id: Id;
  readDate: IsoDate;
  batchRef: string;
  meterNo: string;
  sourceSystem: string;
  status: string;
  attemptCount: number;
  isLate: boolean;
  isResend: boolean;
  corrId: string;
  receivedAtUtc: IsoUtc;
  processedAtUtc: IsoUtc | null;
  errorText: string | null;
}

export interface DayException {
  id: Id;
  exceptionNo: string;
  ruleCode: string;
  severity: string;
  status: string;
  isBlocking: boolean;
  message: string;
}

export interface ImdDetail {
  imd: ImdDto;
  landing: LandingDto | null;
  raw: { seq: number; value: number | null }[];
  rawRegister: number | null;
  history: ImdDto[];
  exceptions: DayException[];
}

export interface IngestionToday {
  outcomes: StatusCount[];
  imdInError: number;
}

export interface InterfaceMessage {
  id: Id;
  interfaceCode: string;
  messageRef: string | null;
  corrId: string | null;
  direction: string;
  outcome: string;
  entityType: string | null;
  entityRef: string | null;
  errorText: string | null;
  actor: string | null;
  createdAtUtc: IsoUtc;
}

/** Prototype manual message format (Ingestion upload / compose; landed through the HES simulator, Q-17). */
export interface ManualMessage {
  msgId: string;
  meterId: string;
  date: string;
  channels: { code: string; uom: string; intervalMinutes?: number | null; values?: (number | string | null)[] | null; reading?: number | null }[];
}

export interface InjectResult {
  index: number;
  msgId: string | null;
  outcome: 'Sent' | 'Rejected';
  errors: string[];
  corrId: string | null;
}

// ---------- measurement detail ----------

export interface IntervalPoint {
  seq: number;
  startUtc: IsoUtc;
  startLocal: string;
  value: number | null;
  quality: string;
}

export interface ChangeEntry {
  intervalStartUtc: IsoUtc;
  versionNo: number;
  changeType: string;
  oldValue: number | null;
  newValue: number | null;
  oldQuality: string | null;
  newQuality: string | null;
  estMethod: string | null;
  reason: string | null;
  changedBy: string;
  changedAtUtc: IsoUtc;
}

export interface RegisterReading {
  readAtUtc: IsoUtc;
  value: number | null;
  quality: string;
  versionNo: number;
  isRollover: boolean;
  originalValue: number | null;
}

export interface MeasurementDetail {
  day: MeasurementDay;
  timeZone: string;
  expectedIntervals: number;
  intervals: IntervalPoint[];
  register: RegisterReading | null;
  history: ChangeEntry[];
  exceptions: DayException[];
}

export type EstimationMethod = 'INTERP' | 'HIST' | 'PROFILE';

// ---------- exceptions ----------

export interface ExceptionFull extends ExceptionDto {
  imdId: Id | null;
  serviceType: ServiceType | null;
  spNo: string | null;
  ruleName: string | null;
  ruleDescription: string | null;
  resolutionNote: string | null;
}

export interface ExceptionHistoryEntry {
  action: string;
  fromStatus: string | null;
  toStatus: string | null;
  note: string | null;
  username: string;
  atUtc: IsoUtc;
}

export interface ExceptionDetail {
  exception: ExceptionFull;
  history: ExceptionHistoryEntry[];
}

export type ExceptionResolution = 'ACCEPTED' | 'ESTIMATED' | 'EDITED' | 'REJECTED' | 'REPROCESSED' | 'REJECTED_AT_SOURCE' | 'NO_ACTION';

export interface ExceptionQuery extends PageQuery {
  meterNo?: string;
  status?: string;
  severity?: string;
  ruleCode?: string;
  openOnly?: boolean;
  serviceType?: string;
  assignedTo?: string;
  from?: string;
  to?: string;
}

// ---------- VEE ----------

export interface RuleSet {
  id: Id;
  versionNo: number;
  status: string;
  changeReason: string | null;
  createdBy: string;
  createdAtUtc: IsoUtc;
  activatedAtUtc: IsoUtc | null;
  activatedBy: string | null;
  rowVersion: number;
}

export interface Rule {
  id: Id;
  ruleCode: string;
  name: string;
  description: string | null;
  sequenceNo: number;
  serviceType: string;
  channelKind: string;
  severity: string;
  isEnabled: boolean;
  isLocked: boolean;
  stopsChain: boolean;
  params: string | null;
}

export interface RuleUpdate {
  ruleCode: string;
  sequenceNo: number;
  severity: string;
  isEnabled: boolean;
  stopsChain: boolean;
  params: string | null;
}

export interface TrialChannel {
  channelCode: string;
  outcome: string;
  total: number | null;
  estimated: number;
  rejected: number;
  missing: number;
  findings: { ruleCode: string; severity: string; blocking: boolean; message: string; detail: string | null }[];
  intervals: IntervalPoint[];
  trace: { ruleCode: string; outcome: string }[] | null;
  estimationMethod: string | null;
}

export interface TrialResult {
  ruleSetVersion: number;
  meterNo: string;
  date: IsoDate;
  landingId: Id | null;
  channels: TrialChannel[];
  persisted: boolean;
}

// ---------- device events / remote commands ----------

export interface DeviceEvent {
  id: Id;
  meterNo: string;
  eventRef: string;
  eventCode: string;
  severity: string;
  occurredAtUtc: IsoUtc;
  receivedAtUtc: IsoUtc;
  details: string | null;
  status: string;
  acknowledgedBy: string | null;
  acknowledgedAtUtc: IsoUtc | null;
  ackNote: string | null;
  corrId: string | null;
}

// ---------- usage and billing (Features/Usage/UsageApi.cs) ----------

export interface UsageRequestInput {
  spNo: string | null;
  serviceType: ServiceType | null;
  periodStart: IsoDate;
  periodEnd: IsoDate;
  autoQueue: boolean;
}

export interface UsageRequestDto {
  id: Id;
  requestNo: string;
  spNo: string | null;
  serviceType: ServiceType | null;
  periodStart: IsoDate;
  periodEnd: IsoDate;
  autoQueue: boolean;
  status: string;
  requestedBy: string;
  requestedAtUtc: IsoUtc;
  finishedAtUtc: IsoUtc | null;
  txnCount: number;
  heldCount: number;
  errorText: string | null;
}

export interface DeterminantDto {
  determinantCode: string;
  uomCode: string | null;
  quantity: number | null;
  touPeriodCode: string | null;
}

export interface UsageIssueDto {
  issueDate: IsoDate | null;
  issueCode: string;
  message: string;
}

export interface UsageDeviceDto {
  meterNo: string;
  fromDate: IsoDate;
  toDate: IsoDate;
}

export interface OutboxDto {
  id: Id;
  usageTxnId: Id;
  idempotencyKey: string;
  status: string;
  attemptCount: number;
  nextAttemptUtc: IsoUtc | null;
  lastError: string | null;
  ackRef: string | null;
  createdAtUtc: IsoUtc;
  sentAtUtc: IsoUtc | null;
  ackedAtUtc: IsoUtc | null;
  corrId: string | null;
}

export interface UsageDetail {
  txn: UsageTxn;
  determinants: DeterminantDto[];
  issues: UsageIssueDto[];
  devices: UsageDeviceDto[];
  deliveries: OutboxDto[];
}

// ---------- reports (Features/Reports/Reports.cs) ----------

export interface CompletenessRow {
  date: IsoDate;
  serviceType: ServiceType;
  expectedChannelDays: number;
  receivedChannelDays: number;
  finalChannelDays: number;
  completenessPct: number;
}

export interface ConsumptionRow {
  districtCode: string;
  districtName: string;
  serviceType: ServiceType;
  uomCode: string;
  servicePoints: number;
  total: number | null;
}

export interface AgingRow {
  bucket: string;
  severity: string;
  count: number;
}

export interface ValidationRow {
  ruleCode: string;
  severity: string;
  raised: number;
  openCount: number;
  resolved: number;
  waived: number;
}

export type ExistingReport = 'completeness' | 'consumption' | 'exception-aging' | 'validation';

/** PROPOSED contract: GET /api/v1/reports/meter-inventory?format=csv */
export interface InventoryRow {
  serviceType: ServiceType;
  configCode: string;
  manufacturer: string;
  model: string;
  installed: number;
  inStock: number;
  removed: number;
  faulty: number;
  retired: number;
  total: number;
}

/** PROPOSED contract: GET /api/v1/reports/interface-activity?from=&to=&format=csv */
export interface InterfaceActivityRow {
  interfaceCode: string;
  name: string;
  messages: number;
  accepted: number;
  rejected: number;
  duplicate: number;
  delivered: number;
  failed: number;
}

/** PROPOSED contract: GET /api/v1/reports/estimated-edited?from=&to=&format=csv */
export interface EstimatedEditedRow {
  meterNo: string;
  channelCode: string;
  readDate: IsoDate;
  estimatedCount: number;
  editedCount: number;
  estMethod: string | null;
  status: string;
  versionNo: number;
}

// ---------- administration (Features/Admin/Admin.cs) ----------

export interface UserDto {
  id: Id;
  username: string;
  displayName: string;
  email: string | null;
  authSource: string;
  isActive: boolean;
  locale: string;
  failedLoginCount: number;
  lockedUntilUtc: IsoUtc | null;
  lastLoginUtc: IsoUtc | null;
  roles: string[];
  rowVersion: number;
}

export interface UserInput {
  username: string;
  displayName: string;
  email: string | null;
  authSource: 'LOCAL' | 'SSO';
  isActive: boolean;
  roles: string[];
  password: string | null;
}

export interface RoleGrant {
  code: string;
  origin: string;
}

export interface RoleDto {
  id: Id;
  code: string;
  name: string;
  description: string | null;
  isSystem: boolean;
  permissions: RoleGrant[];
  users: number;
}

export interface RoleInput {
  code: string;
  name: string;
  description: string | null;
  permissions: string[];
}

export interface PermissionDto {
  code: string;
  description: string;
  category: string;
}

export interface SettingDto {
  settingKey: string;
  settingValue: string;
  valueType: string;
  description: string | null;
  updatedBy: string | null;
  updatedAtUtc: IsoUtc | null;
}

export interface RetentionDto {
  tableName: string;
  keepDays: number | null;
  partitionGrain: string;
  archiveBeforeDrop: boolean;
  isEnabled: boolean;
  updatedBy: string | null;
  updatedAtUtc: IsoUtc | null;
}

export interface JobRunDto {
  id: Id;
  jobName: string;
  workerId: string | null;
  startedAtUtc: IsoUtc;
  finishedAtUtc: IsoUtc | null;
  status: string;
  itemsProcessed: number;
  errorText: string | null;
}

export interface InterfaceDto {
  code: string;
  name: string;
  direction: string;
  sourceName: string;
  targetName: string;
  protocol: string;
  isActive: boolean;
  last24h: number;
  failed24h: number;
}

export interface AuditVerification {
  valid: boolean;
  rowsChecked: number;
  chains: number;
  problems: string[];
  checkedAtUtc: IsoUtc;
}

// ---------- master data synchronisation (IF-03, Features/MasterData/Intake.cs) ----------

export interface SyncInput {
  messageRef: string | null;
  accounts?: AccountInput[] | null;
  servicePoints?: ServicePointInput[] | null;
  devices?: DeviceInput[] | null;
  installations?: InstallInput[] | null;
}

export interface SyncResult {
  messageRef: string | null;
  corrId: string;
  created: number;
  updated: number;
  unchanged: number;
  rejected: number;
  items: { entity: string; key: string; outcome: string; errors: { field: string; code: string; message: string }[] }[];
}

export interface RemoteCommand {
  id: Id;
  commandNo: string;
  meterNo: string;
  commandType: string;
  reason: string;
  status: string;
  requiresApproval: boolean;
  requestedBy: string;
  requestedAtUtc: IsoUtc;
  approvedBy: string | null;
  approvedAtUtc: IsoUtc | null;
  rejectedReason: string | null;
  dispatchedAtUtc: IsoUtc | null;
  completedAtUtc: IsoUtc | null;
  resultCode: string | null;
  resultText: string | null;
  expiresAtUtc: IsoUtc;
  corrId: string | null;
  rowVersion: number;
}
