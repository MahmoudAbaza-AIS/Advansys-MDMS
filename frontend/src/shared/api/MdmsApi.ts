import type {
  DeviceEvent,
  EstimationMethod,
  ExceptionDetail,
  ExceptionFull,
  ExceptionQuery,
  ExceptionResolution,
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
  RuleUpdate,
  TrialResult,
  AccountDto,
  AccountInput,
  ConfigDto,
  DailyValue,
  DeviceDetail,
  DeviceDto,
  DeviceInput,
  ExchangeInput,
  ImportDetail,
  ImportJob,
  ImportType,
  InstallationDto,
  InstallInput,
  LandingKey,
  ListFilter,
  Lookups,
  MeasurementDay,
  PageQuery,
  ServicePointDto,
  ServicePointInput,
  UsageTxn,
  AuditEntry,
  AuditQuery,
  AuthConfig,
  Backlog,
  Dashboard,
  ExceptionSummary,
  LoginRequest,
  MeResponse,
  Paged,
  SearchResult,
  SimMessage,
  SimSettings,
  SimStatus,
  TokenResponse,
  UsageRequestInput,
  UsageRequestDto,
  UsageDetail,
  OutboxDto,
  CompletenessRow,
  ConsumptionRow,
  AgingRow,
  ValidationRow,
  ExistingReport,
  InventoryRow,
  InterfaceActivityRow,
  EstimatedEditedRow,
  InterfaceDto,
  SyncInput,
  SyncResult,
  UserDto,
  UserInput,
  RoleDto,
  RoleInput,
  PermissionDto,
  SettingDto,
  RetentionDto,
  JobRunDto,
  AuditVerification,
} from './types';

/**
 * Typed MDMS API surface (/api/v1). The HTTP adapter is used by the application; the mock adapter implements the
 * same interface for unit tests and the Playwright mock smoke only (resolveApiMode never picks it in a build).
 */
export interface MdmsApi {
  // auth
  getAuthConfig(signal?: AbortSignal): Promise<AuthConfig>;
  login(request: LoginRequest, signal?: AbortSignal): Promise<TokenResponse>;
  refresh(refreshToken: string, signal?: AbortSignal): Promise<TokenResponse>;
  logout(refreshToken: string | null, signal?: AbortSignal): Promise<void>;
  getMe(signal?: AbortSignal): Promise<MeResponse>;
  setMyLocale(locale: string, signal?: AbortSignal): Promise<void>;

  // overview
  getDashboard(days: number, signal?: AbortSignal): Promise<Dashboard>;
  getExceptionSummary(signal?: AbortSignal): Promise<ExceptionSummary>;
  getBacklog(signal?: AbortSignal): Promise<Backlog>;
  search(q: string, limit?: number, signal?: AbortSignal): Promise<SearchResult>;
  listAudit(query: AuditQuery, signal?: AbortSignal): Promise<Paged<AuditEntry>>;

  // master data
  getLookups(signal?: AbortSignal): Promise<Lookups>;
  listAccounts(query: PageQuery, signal?: AbortSignal): Promise<Paged<AccountDto>>;
  getAccount(id: number, signal?: AbortSignal): Promise<AccountDto>;
  saveAccount(id: number | null, account: AccountInput, rowVersion: number | null): Promise<number>;
  listServicePoints(query: ListFilter, signal?: AbortSignal): Promise<Paged<ServicePointDto>>;
  getServicePoint(id: number, signal?: AbortSignal): Promise<ServicePointDto>;
  saveServicePoint(id: number | null, servicePoint: ServicePointInput, rowVersion: number | null): Promise<number>;
  listDevices(query: ListFilter, signal?: AbortSignal): Promise<Paged<DeviceDto>>;
  getDevice(id: number, signal?: AbortSignal): Promise<DeviceDetail>;
  saveDevice(id: number | null, device: DeviceInput, rowVersion: number | null): Promise<number>;
  listConfigs(signal?: AbortSignal): Promise<ConfigDto[]>;
  listInstallations(filter: { meterNo?: string; spNo?: string }, signal?: AbortSignal): Promise<InstallationDto[]>;
  searchInstallations(query: ListFilter, signal?: AbortSignal): Promise<Paged<InstallationDto>>;
  install(input: InstallInput): Promise<number>;
  remove(installationId: number, effectiveToUtc: string, endRead: number | null, reason: string | null): Promise<boolean>;
  exchange(input: ExchangeInput): Promise<number>;
  listImports(query: PageQuery, signal?: AbortSignal): Promise<Paged<ImportJob>>;
  getImport(id: number, signal?: AbortSignal): Promise<ImportDetail>;
  runImport(type: ImportType, file: File): Promise<ImportDetail>;
  importTemplate(type: ImportType, format: 'csv' | 'xlsx'): Promise<Blob>;

  // measurement data used by the 360 dialogs (full screens in group 3)
  getDaily(mcId: number, from: string, to: string, signal?: AbortSignal): Promise<DailyValue[]>;
  searchMeasurements(query: PageQuery & { meterNo?: string; from?: string; to?: string; status?: string }, signal?: AbortSignal): Promise<Paged<MeasurementDay>>;
  listExceptions(query: ExceptionQuery, signal?: AbortSignal): Promise<Paged<ExceptionFull>>;
  listUsage(query: PageQuery & { spNo?: string; status?: string }, signal?: AbortSignal): Promise<Paged<UsageTxn>>;
  imdInError(meterNo: string | null, signal?: AbortSignal): Promise<LandingKey[]>;
  reprocess(messages: LandingKey[], reason: string): Promise<number>;

  // measurement data (group 3)
  listImd(query: PageQuery & { status?: string; meterNo?: string; corrId?: string; from?: string; to?: string }, signal?: AbortSignal): Promise<Paged<ImdDto>>;
  getImd(id: number, readDate: string, signal?: AbortSignal): Promise<ImdDetail>;
  ingestionToday(signal?: AbortSignal): Promise<IngestionToday>;
  listLanding(query: PageQuery & { status?: string; meterNo?: string }, signal?: AbortSignal): Promise<Paged<LandingDto>>;
  listInterfaceMessages(query: PageQuery & { interfaceCode?: string; outcome?: string; corrId?: string }, signal?: AbortSignal): Promise<Paged<InterfaceMessage>>;
  searchMeasurementsFull(
    query: PageQuery & { meterNo?: string; from?: string; to?: string; status?: string; serviceType?: string; channel?: string },
    signal?: AbortSignal,
  ): Promise<Paged<MeasurementDay>>;
  getMeasurement(mcId: number, date: string, signal?: AbortSignal): Promise<MeasurementDetail>;
  editIntervals(mcId: number, date: string, versionNo: number, edits: { seq: number; value: number | null }[], reason: string): Promise<number>;
  estimateIntervals(mcId: number, date: string, versionNo: number, reason: string, method: EstimationMethod | null): Promise<number>;
  acceptDay(mcId: number, date: string, versionNo: number, note: string | null): Promise<number>;
  rejectDay(mcId: number, date: string, versionNo: number, reason: string): Promise<number>;
  getException(id: number, signal?: AbortSignal): Promise<ExceptionDetail>;
  exceptionAction(id: number, rowVersion: number, action: 'START' | 'COMMENT' | 'RESOLVE' | 'WAIVE' | 'CLOSE' | 'REOPEN', resolution: ExceptionResolution | null, note: string | null): Promise<string>;
  assignExceptions(ids: number[], username: string): Promise<number>;
  listAssignees(signal?: AbortSignal): Promise<{ username: string; displayName: string }[]>;
  listRuleSets(signal?: AbortSignal): Promise<RuleSet[]>;
  getRules(ruleSetId: number, signal?: AbortSignal): Promise<Rule[]>;
  createRuleDraft(reason: string): Promise<number>;
  updateRules(ruleSetId: number, rowVersion: number, rules: RuleUpdate[]): Promise<number>;
  activateRuleSet(ruleSetId: number, rowVersion: number): Promise<number>;
  deleteRuleDraft(ruleSetId: number): Promise<boolean>;
  testRules(ruleSetId: number, meterNo: string, date: string, scenario: string | null): Promise<TrialResult>;
  listEvents(query: PageQuery & { meterNo?: string; severity?: string; status?: string; eventCode?: string }, signal?: AbortSignal): Promise<Paged<DeviceEvent>>;
  acknowledgeEvents(ids: number[], note: string | null): Promise<number>;
  listCommands(query: PageQuery & { status?: string; meterNo?: string }, signal?: AbortSignal): Promise<Paged<RemoteCommand>>;
  requestCommand(meterNo: string, commandType: string, reason: string): Promise<RemoteCommand>;
  approveCommand(id: number, rowVersion: number): Promise<RemoteCommand>;
  rejectCommand(id: number, rowVersion: number, reason: string): Promise<RemoteCommand>;
  cancelCommand(id: number, rowVersion: number): Promise<RemoteCommand>;

  // usage and billing (group 4)
  requestUsage(input: UsageRequestInput): Promise<UsageRequestDto>;
  listUsageRequests(query: PageQuery, signal?: AbortSignal): Promise<Paged<UsageRequestDto>>;
  getUsageRequest(id: number, signal?: AbortSignal): Promise<UsageRequestDto>;
  getUsage(id: number, signal?: AbortSignal): Promise<UsageDetail>;
  queueUsage(id: number): Promise<boolean>;
  listOutbox(query: PageQuery & { status?: string }, signal?: AbortSignal): Promise<Paged<OutboxDto>>;
  retryOutbox(id: number): Promise<boolean>;
  /** PROPOSED: GET /api/v1/usage/{id}/payload. Resolves to null when the endpoint is absent (404/405). */
  getUsagePayload(id: number, signal?: AbortSignal): Promise<unknown | null>;

  // reports (group 4); CSV methods return the server file
  reportCompleteness(from: string, to: string, signal?: AbortSignal): Promise<CompletenessRow[]>;
  reportConsumption(from: string, to: string, signal?: AbortSignal): Promise<ConsumptionRow[]>;
  reportExceptionAging(signal?: AbortSignal): Promise<AgingRow[]>;
  reportValidation(from: string, to: string, signal?: AbortSignal): Promise<ValidationRow[]>;
  reportCsv(report: ExistingReport, from: string | null, to: string | null): Promise<Blob>;
  /** PROPOSED: GET /api/v1/reports/meter-inventory. Null when absent. */
  reportMeterInventory(signal?: AbortSignal): Promise<InventoryRow[] | null>;
  /** PROPOSED: GET /api/v1/reports/interface-activity?from=&to=. Null when absent. */
  reportInterfaceActivity(from: string, to: string, signal?: AbortSignal): Promise<InterfaceActivityRow[] | null>;
  /** PROPOSED: GET /api/v1/reports/estimated-edited?from=&to=. Null when absent. */
  reportEstimatedEdited(from: string, to: string, signal?: AbortSignal): Promise<EstimatedEditedRow[] | null>;
  /** PROPOSED CSV of a proposed report endpoint. Null when absent. */
  proposedReportCsv(report: 'meter-inventory' | 'interface-activity' | 'estimated-edited', from: string | null, to: string | null): Promise<Blob | null>;

  // interfaces
  listInterfaces(signal?: AbortSignal): Promise<InterfaceDto[]>;
  syncMasterData(input: SyncInput): Promise<SyncResult>;

  // administration (group 5)
  listUsers(query: PageQuery, signal?: AbortSignal): Promise<Paged<UserDto>>;
  saveUser(id: number | null, user: UserInput, rowVersion: number | null): Promise<number>;
  unlockUser(id: number): Promise<boolean>;
  listRoles(signal?: AbortSignal): Promise<RoleDto[]>;
  saveRole(id: number | null, role: RoleInput): Promise<number>;
  deleteRole(id: number): Promise<boolean>;
  listPermissions(signal?: AbortSignal): Promise<PermissionDto[]>;
  listSettings(signal?: AbortSignal): Promise<SettingDto[]>;
  updateSetting(key: string, value: string): Promise<boolean>;
  listRetention(signal?: AbortSignal): Promise<RetentionDto[]>;
  updateRetention(table: string, keepDays: number | null, isEnabled: boolean): Promise<boolean>;
  listJobs(query: PageQuery & { jobName?: string }, signal?: AbortSignal): Promise<Paged<JobRunDto>>;
  verifyAudit(signal?: AbortSignal): Promise<AuditVerification>;
  /** PROPOSED: GET /api/v1/admin/audit/export with the audit filters. Null when absent. */
  exportAudit(query: AuditQuery): Promise<Blob | null>;
}

/** HES simulator control API (separate host; reached through VITE_SIM_BASE_URL, default /sim behind the dev proxy). */
export interface HesSimApi {
  readonly enabled: boolean;
  status(signal?: AbortSignal): Promise<SimStatus>;
  start(): Promise<void>;
  stop(): Promise<void>;
  updateSettings(patch: Partial<SimSettings>): Promise<SimSettings>;
  send(count: number): Promise<number>;
  backfill(request: { from: string; to: string; meters?: number; defectPercent?: number }): Promise<void>;
  messages(signal?: AbortSignal): Promise<SimMessage[]>;
  /** Validates and lands manual messages (Ingestion upload / compose, Q-17). */
  inject(messages: unknown[]): Promise<InjectResult[]>;
  /** Generates a message for a meter and day, optionally with one defect. */
  compose(meterNo: string, date: string, defect: string | null): Promise<{ message: ManualMessage; defect: string | null }>;
}

export type ApiMode = 'mock' | 'real';

export function resolveApiMode(): ApiMode {
  const raw = (import.meta.env.VITE_API_MODE as string | undefined)?.toLowerCase();
  if (raw === 'mock') return 'mock';
  return 'real';
}
