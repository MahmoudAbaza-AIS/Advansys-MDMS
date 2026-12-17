-- Advansys MDMS - 05_seed_reference.sql (PostgreSQL)
-- Reference and seed data (idempotent).
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'kWh', 'Kilowatt-hour', 'ENERGY', 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'kWh');
-- @@batch

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'Wh', 'Watt-hour', 'ENERGY', 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'Wh');
-- @@batch

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'kvarh', 'Kilovar-hour', 'REACTIVE', 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'kvarh');
-- @@batch

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'varh', 'Var-hour', 'REACTIVE', 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'varh');
-- @@batch

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'm3', 'Cubic metre', 'VOLUME', 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'm3');
-- @@batch

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'L', 'Litre', 'VOLUME', 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'L');
-- @@batch

INSERT INTO mdm.device_config (code, name, service_type)
SELECT 'ELEC-1P', 'Electricity single-phase, 15-minute', 'E'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = 'ELEC-1P');
-- @@batch

INSERT INTO mdm.device_config (code, name, service_type)
SELECT 'ELEC-3P', 'Electricity three-phase, 15-minute', 'E'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = 'ELEC-3P');
-- @@batch

INSERT INTO mdm.device_config (code, name, service_type)
SELECT 'WATER', 'Water, hourly', 'W'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = 'WATER');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P'), 'E_AI', 'Active energy import', 'kWh', 'I', 15, 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P') AND channel_code = 'E_AI');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P'), 'E_RI', 'Reactive energy import', 'kvarh', 'I', 15, 2
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P') AND channel_code = 'E_RI');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P'), 'E_AI_REG', 'Active energy import register', 'kWh', 'S', 999999.999, 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P') AND channel_code = 'E_AI_REG');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P'), 'E_AI', 'Active energy import', 'kWh', 'I', 15, 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P') AND channel_code = 'E_AI');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P'), 'E_RI', 'Reactive energy import', 'kvarh', 'I', 15, 2
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P') AND channel_code = 'E_RI');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P'), 'E_AI_REG', 'Active energy import register', 'kWh', 'S', 999999.999, 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P') AND channel_code = 'E_AI_REG');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'WATER'), 'W_VOL', 'Volume', 'm3', 'I', 60, 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'WATER') AND channel_code = 'W_VOL');
-- @@batch

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'WATER'), 'W_VOL_REG', 'Volume register', 'm3', 'S', 99999.999, 2
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'WATER') AND channel_code = 'W_VOL_REG');
-- @@batch

INSERT INTO mdm.tou_schedule (code, name, service_type)
SELECT 'TOU-E-EXAMPLE', 'Example peak/off-peak (PROPOSED, not a utility tariff)', 'E'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE');
-- @@batch

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE'), 'OFFPEAK', 'Off-peak', 0, 1020
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE') AND period_code = 'OFFPEAK' AND start_minute = 0);
-- @@batch

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE'), 'PEAK', 'Peak', 1020, 1320
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE') AND period_code = 'PEAK' AND start_minute = 1020);
-- @@batch

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE'), 'OFFPEAK', 'Off-peak', 1320, 1440
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE') AND period_code = 'OFFPEAK' AND start_minute = 1320);
-- @@batch

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-01', 'Electricity HES readings, events, commissioning, commands', 'TWO_WAY', 'Electricity HES (simulator in test)', 'MDMS', 'SQL landing schema hes'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-01');
-- @@batch

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-02', 'Water HES readings, events, commissioning, commands', 'TWO_WAY', 'Water HES (simulator in test)', 'MDMS', 'SQL landing schema hes'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-02');
-- @@batch

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-03', 'Master-data synchronisation', 'INBOUND', 'CIS / asset register', 'MDMS', 'REST /api/v1/sync, CSV/XLSX import'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-03');
-- @@batch

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-04', 'Usage and billing determinants', 'OUTBOUND', 'MDMS', 'Billing (mock in test)', 'REST via outbox (contract Q-06)'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-04');
-- @@batch

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-05', 'Single sign-on', 'INBOUND', 'Identity provider', 'MDMS', 'OIDC'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-05');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'display.time_zone', 'Africa/Cairo', 'STRING', 'IANA business and display time zone; local days and reports follow it.'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'display.time_zone');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'ingest.claim_batch_size', '100', 'INT', 'Landing messages a worker claims per poll (implementation default, adjustable).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'ingest.claim_batch_size');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'ingest.stale_claim_minutes', '10', 'INT', 'Claims older than this are released for another worker (implementation default, adjustable).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'ingest.stale_claim_minutes');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'ingest.max_attempts', '5', 'INT', 'Claims after which a landing message goes to ERROR (implementation default, adjustable).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'ingest.max_attempts');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'vee.max_estimate_gap', '4', 'INT', 'Informational only, not read by the engine: estimation limits are the MISS rule parameters maxEst and maxInterp of the active rule set (Q-07).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'vee.max_estimate_gap');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'billing.max_attempts', '8', 'INT', 'Delivery attempts before an outbox row becomes DEAD (implementation default).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'billing.max_attempts');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'billing.allow_estimated', 'true', 'BOOL', 'PROPOSED (Q-06): whether estimated intervals may be billed.'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'billing.allow_estimated');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'billing.redeliver_corrections', 'false', 'BOOL', 'PROPOSED (Q-06): false = once a period is delivered, a recalculated version of the same service point and period is BLOCKED (prototype idempotency rule); true = deliver it as a correction with its own versioned key.'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'billing.redeliver_corrections');
-- @@batch

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'command.expiry_minutes', '60', 'INT', 'Minutes after which an unapproved or undispatched simulated command expires (implementation default).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'command.expiry_minutes');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'hes.read_batch', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'hes.read_batch');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'hes.interval_read', 'DAY', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'hes.interval_read');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'hes.register_read', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'hes.register_read');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.imd', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.imd');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.measurement_day', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.measurement_day');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.interval_value', 'DAY', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.interval_value');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.interval_change', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.interval_change');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.register_value', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.register_value');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.interface_message', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.interface_message');
-- @@batch

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.audit_log', 'MONTH', true, false
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.audit_log');
-- @@batch

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'OPS', 'Metering Operations', 'Master data, installations, events, commands and their approval, imports.', true
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'OPS');
-- @@batch

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'DQA', 'Data Quality Analyst', 'Exceptions, editing and estimating values.', true
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'DQA');
-- @@batch

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'BIL', 'Billing / Downstream Consumer', 'Usage calculation and delivery to billing.', true
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'BIL');
-- @@batch

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'INT', 'Integration / Support Operator', 'Ingestion monitor, reprocessing, interface health.', true
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'INT');
-- @@batch

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'AUD', 'Auditor / Read-only', 'Reports and the audit log.', true
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'AUD');
-- @@batch

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'ADM', 'MDMS Administrator', 'Everything, plus users, roles and settings.', true
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'ADM');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'md.view', 'View accounts, service points, devices, installations and configurations.', 'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'md.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'md.edit', 'Create and change accounts, service points, devices and configurations.', 'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'md.edit');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'inst.edit', 'Install, remove and exchange meters.', 'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'inst.edit');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'import.run', 'Run master-data imports and download templates.', 'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'import.run');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'sync.write', 'Push master data through the REST synchronisation interface (IF-03).', 'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'sync.write');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'ing.view', 'View the ingestion monitor, landing messages and interface log.', 'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'ing.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'ing.reprocess', 'Reprocess landing messages and IMD.', 'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'ing.reprocess');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'meas.view', 'View measurement days, intervals, registers and their history.', 'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'meas.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'meas.edit', 'Edit and estimate interval and register values.', 'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'meas.edit');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'exc.view', 'View VEE exceptions.', 'Exceptions'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'exc.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'exc.work', 'Work on VEE exceptions.', 'Exceptions'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'exc.work');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'exc.assign', 'Assign VEE exceptions.', 'Exceptions'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'exc.assign');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'vee.view', 'View VEE rule sets.', 'VEE'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'vee.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'vee.config', 'Create, try and activate VEE rule set drafts.', 'VEE'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'vee.config');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'event.view', 'View device events.', 'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'event.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'event.ack', 'Acknowledge device events.', 'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'event.ack');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'cmd.view', 'View simulated remote commands.', 'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'cmd.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'cmd.request', 'Request simulated remote commands.', 'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'cmd.request');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'cmd.approve', 'Approve or reject simulated remote commands requested by another user.', 'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'cmd.approve');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'usage.view', 'View usage transactions, determinants and the billing outbox.', 'Usage and billing'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'usage.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'usage.run', 'Calculate usage and billing determinants.', 'Usage and billing'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'usage.run');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'out.send', 'Queue, resend or cancel deliveries to billing.', 'Usage and billing'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'out.send');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'report.view', 'View dashboards and reports and export them.', 'Reports'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'report.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'audit.view', 'View and verify the audit log.', 'Audit'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'audit.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'pii.view', 'See unmasked personal data.', 'Privacy'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'pii.view');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'admin.users', 'Manage users.', 'Administration'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'admin.users');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'admin.roles', 'Manage roles and permission grants.', 'Administration'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'admin.roles');
-- @@batch

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'admin.settings', 'Change run-time settings, retention policies and archives.', 'Administration'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'admin.settings');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'md.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'md.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'md.edit', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'md.edit');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'inst.edit', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'inst.edit');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'import.run', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'import.run');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'meas.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'meas.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'event.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'event.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'event.ack', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'event.ack');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'cmd.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'cmd.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'cmd.request', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'cmd.request');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'cmd.approve', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'cmd.approve');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'report.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'report.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'md.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'md.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'ing.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'ing.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'meas.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'meas.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'meas.edit', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'meas.edit');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'exc.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'exc.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'exc.work', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'exc.work');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'exc.assign', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'exc.assign');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'vee.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'vee.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'vee.config', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'vee.config');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'report.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'report.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'md.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'md.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'meas.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'meas.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'usage.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'usage.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'usage.run', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'usage.run');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'out.send', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'out.send');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'report.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'report.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'md.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'md.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'ing.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'ing.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'ing.reprocess', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'ing.reprocess');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'import.run', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'import.run');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'sync.write', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'sync.write');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'event.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'event.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'cmd.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'cmd.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'usage.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'usage.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'report.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'report.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'md.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'md.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'ing.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'ing.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'meas.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'meas.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'exc.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'exc.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'vee.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'vee.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'event.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'event.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'cmd.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'cmd.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'usage.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'usage.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'report.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'report.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'audit.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'audit.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'md.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'md.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'md.edit', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'md.edit');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'inst.edit', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'inst.edit');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'import.run', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'import.run');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'sync.write', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'sync.write');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'ing.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'ing.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'ing.reprocess', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'ing.reprocess');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'meas.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'meas.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'meas.edit', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'meas.edit');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'exc.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'exc.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'exc.work', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'exc.work');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'exc.assign', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'exc.assign');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'vee.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'vee.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'vee.config', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'vee.config');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'event.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'event.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'event.ack', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'event.ack');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'cmd.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'cmd.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'cmd.request', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'cmd.request');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'cmd.approve', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'cmd.approve');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'usage.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'usage.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'usage.run', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'usage.run');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'out.send', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'out.send');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'report.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'report.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'audit.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'audit.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'pii.view', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'pii.view');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'admin.users', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'admin.users');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'admin.roles', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'admin.roles');
-- @@batch

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'admin.settings', 'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'admin.settings');
-- @@batch

INSERT INTO mdm.vee_rule_set (version_no, status, change_reason, created_by)
SELECT 1, 'ACTIVE', 'Initial rule set. PROPOSED order and parameters (Q-07): from the User Guide rule list (secondary); not agreed.', 'system'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule_set WHERE version_no = 1);
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'DEV', 'Device and channel lookup', 'Incoming data must match a known meter and a measuring component of its configuration.', 10, 'A', 'A', 'ERROR', true, true, true, '{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'DEV');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'INST', 'Active installation on measurement date', 'The meter must be installed at a service point on the measurement date (effective dating).', 20, 'A', 'A', 'ERROR', true, true, true, '{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'INST');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'UOM', 'Unit of measure match', 'The received unit must equal the channel unit.', 30, 'A', 'A', 'ERROR', true, false, true, '{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'UOM');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'CNT', 'Interval count', 'An interval day must hold the expected number of intervals for the local day (92/96/100 quarter-hours).', 40, 'A', 'I', 'ERROR', true, false, true, '{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'CNT');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'NEG', 'Negative values', 'Negative interval consumption is invalid and is passed to estimation.', 50, 'A', 'I', 'WARNING', true, false, false, '{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'NEG');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'SPK', 'Spike check', 'An interval above factor x the 7-day reference for the same interval is invalid.', 60, 'A', 'I', 'WARNING', true, false, false, '{"factor": 8, "historyDays": 7}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'SPK');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'MISS', 'Missing / invalid interval estimation', 'Estimate missing or invalidated intervals up to a limit; above the limit the day is held for review.', 70, 'A', 'I', 'ERROR', true, false, false, '{"maxEst": 8, "method": "INTERP", "maxInterp": 4, "warnOnEst": 0}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'MISS');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'ZERO', 'Zero consumption day', 'A whole day of zero consumption on an installed meter.', 80, 'A', 'I', 'WARNING', true, false, false, '{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'ZERO');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'HILO', 'High / low daily consumption', 'Daily total compared with the 7-day average.', 90, 'A', 'I', 'WARNING', true, false, false, '{"hi": 4, "lo": 0.15, "historyDays": 7}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'HILO');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'REG', 'Register decrease / rollover', 'A register reading below the previous one is an error unless it is a dial rollover.', 100, 'A', 'S', 'ERROR', true, false, false, '{"rollPct": 90}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'REG');
-- @@batch

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'SUM', 'Interval vs register consistency', 'The register advance must match the sum of the day''s intervals within tolerance.', 110, 'A', 'S', 'WARNING', true, false, false, '{"tol": 10}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'SUM');
-- @@batch
