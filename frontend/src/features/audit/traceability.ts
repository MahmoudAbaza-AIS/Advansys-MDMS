/**
 * Static requirement content copied from docs/project/requirements-traceability.md, section 3 "SRS requirements
 * (37 IDs — all secondary-derived)". Titles, implementation paths, implementation status and verification are as
 * recorded there (last updated 2026-12-13). Route names point to the Vue screen that shows the requirement.
 */
export interface TraceRow {
  id: string;
  title: string;
  source: string;
  path: string;
  status: string;
  verification: string;
  route: string;
}

export const TRACE_SOURCE_DATE = '2026-12-13';

export const TRACE_ROWS: TraceRow[] = [
  { id: 'FR-MDM-001', title: 'Unique meter record', source: 'TP §8; Arch §4.4', path: 'mdm.device unique meter_no, serial_no', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'meters' },
  { id: 'FR-MDM-002', title: 'Device configuration and channels', source: 'TP §8; Arch §4.4', path: 'device_config, config_channel (seeded, A-03), measuring_component', status: 'SCHEMA ONLY', verification: 'PASS (seed)', route: 'configurations' },
  { id: 'FR-MDM-003', title: 'Service points and service type', source: 'TP §8; Arch §4.4', path: 'mdm.service_point', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'service-points' },
  { id: 'FR-MDM-004', title: 'Installation, removal, exchange', source: 'TP §8; Arch §4.4', path: 'mdm.install_event (period CHECK)', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'installations' },
  { id: 'FR-MDM-005', title: 'History of meter / service-point relations', source: 'TP §8', path: 'install_event effective dating', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'installations' },
  { id: 'FR-MDM-006', title: 'Mandatory fields and validation; imports', source: 'TP §8; Arch §4.4', path: 'NOT NULL + CHECK constraints; import validation (M3)', status: 'PARTIAL (DB constraints)', verification: 'PASS (DB level)', route: 'imports' },
  { id: 'FR-MEAS-001', title: 'Accept data from approved sources', source: 'TP §8; Arch §4.4', path: 'hes landing + hes_writer login', status: 'PARTIAL (landing)', verification: 'PASS (landing)', route: 'ingestion' },
  { id: 'FR-MEAS-002', title: 'Store as initial measurement data', source: 'TP §8; Arch §4.4', path: 'mdm.imd', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'ingestion' },
  { id: 'FR-MEAS-003', title: 'Interval and register reading types', source: 'TP §8; Arch §4.4', path: 'channel_kind I/S; interval_value, register_value', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'measurements' },
  { id: 'FR-MEAS-004', title: 'Timestamp, value, unit, quality', source: 'TP §8', path: 'UTC columns, uom, quality V/E/D/R/P', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'measurements' },
  { id: 'FR-MEAS-005', title: 'Duplicate detection', source: 'TP §8; Arch §4.4', path: 'mdm.inbound_message, payload_hash', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'ingestion' },
  { id: 'FR-MEAS-006', title: 'Ingestion outcome and source', source: 'TP §8; Arch §4.4', path: 'read_batch.status, imd.status, source_system', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'operations' },
  { id: 'FR-MEAS-007', title: 'Reprocessing', source: 'TP §8; Arch §4.4', path: 'imd.reprocess_count, measurement_day.version_no', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'ingestion' },
  { id: 'FR-VEE-001', title: 'Configurable validation rules', source: 'TP §8; Arch §4.4', path: 'vee_rule_set, vee_rule', status: 'NOT STARTED', verification: 'NOT RUN', route: 'vee-rule-sets' },
  { id: 'FR-VEE-002', title: 'Exceptions on failure', source: 'TP §8; Arch §4.4', path: 'vee_exception', status: 'NOT STARTED', verification: 'NOT RUN', route: 'exceptions' },
  { id: 'FR-VEE-003', title: 'Estimation', source: 'TP §8; Arch §4.4', path: 'estimator; interval_change', status: 'NOT STARTED', verification: 'NOT RUN', route: 'measurements' },
  { id: 'FR-VEE-004', title: 'Authorised editing with history', source: 'TP §8; Arch §4.4', path: 'interval_change', status: 'NOT STARTED', verification: 'NOT RUN', route: 'measurements' },
  { id: 'FR-VEE-005', title: 'Review, assign, resolve exceptions', source: 'TP §8; Arch §4.4', path: 'exception workflow', status: 'NOT STARTED', verification: 'NOT RUN', route: 'exceptions' },
  { id: 'FR-VEE-006', title: 'Quality states', source: 'TP §8; Arch §4.4', path: 'quality CHECK V/E/D/R/P', status: 'SCHEMA ONLY', verification: 'NOT RUN', route: 'measurements' },
  { id: 'FR-VEE-007', title: 'Rule sequence and eligibility', source: 'TP §8; Arch §4.4', path: 'rule sequence (Q-07)', status: 'NOT STARTED', verification: 'NOT RUN', route: 'vee-rule-sets' },
  { id: 'FR-OPS-001', title: 'Search and review', source: 'TP §8', path: 'frontend', status: 'NOT STARTED', verification: 'NOT RUN', route: 'search' },
  { id: 'FR-OPS-002', title: 'Display values, units, period, quality', source: 'TP §8', path: 'frontend', status: 'NOT STARTED', verification: 'NOT RUN', route: 'measurements' },
  { id: 'FR-OPS-003', title: 'Operational views', source: 'TP §8', path: 'dashboard queries', status: 'NOT STARTED', verification: 'NOT RUN', route: 'dashboard' },
  { id: 'FR-OPS-004', title: 'Reports and exports (TBD in SRS per TP)', source: 'TP §8', path: 'reports', status: 'NOT STARTED', verification: 'NOT RUN', route: 'reports' },
  { id: 'FR-OPS-005', title: 'Role-based visibility', source: 'TP §8; Arch §4.4', path: 'roles, permissions, masked views', status: 'PARTIAL (DB masking)', verification: 'PASS (DB level)', route: 'admin-roles' },
  { id: 'FR-OUT-001', title: 'Outputs to downstream systems (TBD in SRS per TP)', source: 'TP §8; Arch §4.4', path: 'billing outbox (Q-06)', status: 'NOT STARTED', verification: 'NOT RUN', route: 'usage' },
  { id: 'FR-OUT-002', title: 'Usage calculation (TBD in SRS per TP)', source: 'TP §8', path: 'usage + TOU', status: 'NOT STARTED', verification: 'NOT RUN', route: 'usage' },
  { id: 'FR-OUT-003', title: 'Delivery status and safe retry', source: 'TP §8', path: 'outbox, idempotency', status: 'NOT STARTED', verification: 'NOT RUN', route: 'billing-delivery' },
  { id: 'NFR-SEC-001', title: 'Approved identity provider', source: 'TP §8', path: 'auth modes', status: 'NOT STARTED', verification: 'NOT RUN', route: 'admin-users' },
  { id: 'NFR-SEC-002', title: 'Protection in transit and at rest', source: 'TP §8', path: 'TLS, DB encryption', status: 'NOT STARTED', verification: 'NOT RUN', route: '' },
  { id: 'NFR-SEC-003', title: 'Security and change logging', source: 'TP §8; Arch §4.4', path: 'audit_log hash chain', status: 'NOT STARTED', verification: 'NOT RUN', route: 'audit' },
  { id: 'NFR-AV-001', title: 'Availability target (TBD per TP)', source: 'TP §8', path: 'health checks, multiple workers', status: 'NOT STARTED', verification: 'NOT RUN', route: '' },
  { id: 'NFR-PERF-001', title: 'Performance targets (TBD per TP)', source: 'TP §8', path: 'load test', status: 'NOT STARTED', verification: 'NOT RUN', route: '' },
  { id: 'NFR-SCAL-001', title: 'Sizing for meter count', source: 'TP §8', path: 'partitioning, claims, bulk COPY', status: 'PARTIAL (partitioning)', verification: 'PASS (partition create/route only)', route: '' },
  { id: 'NFR-RES-001', title: 'Backup, restore, RPO/RTO', source: 'TP §8', path: 'operations guide', status: 'NOT STARTED', verification: 'NOT RUN', route: 'admin-settings' },
  { id: 'NFR-USE-001', title: 'Understandable statuses and messages', source: 'TP §8', path: 'six locales', status: 'NOT STARTED', verification: 'NOT RUN', route: 'exceptions' },
  { id: 'NFR-MAINT-001', title: 'Change history of rules and settings', source: 'TP §8; Arch §4.4', path: 'generated DDL single source, schema_version; rule-set versions (M3)', status: 'PARTIAL', verification: 'PASS (schema versioning)', route: 'vee-rule-sets' },
];
