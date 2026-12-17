-- Advansys MDMS - 05_seed_reference.sql (SQL Server)
-- Reference and seed data (idempotent).
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT N'kWh', N'Kilowatt-hour', N'ENERGY', 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = N'kWh');
GO

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT N'Wh', N'Watt-hour', N'ENERGY', 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = N'Wh');
GO

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT N'kvarh', N'Kilovar-hour', N'REACTIVE', 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = N'kvarh');
GO

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT N'varh', N'Var-hour', N'REACTIVE', 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = N'varh');
GO

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT N'm3', N'Cubic metre', N'VOLUME', 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = N'm3');
GO

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT N'L', N'Litre', N'VOLUME', 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = N'L');
GO

INSERT INTO mdm.device_config (code, name, service_type)
SELECT N'ELEC-1P', N'Electricity single-phase, 15-minute', N'E'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = N'ELEC-1P');
GO

INSERT INTO mdm.device_config (code, name, service_type)
SELECT N'ELEC-3P', N'Electricity three-phase, 15-minute', N'E'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = N'ELEC-3P');
GO

INSERT INTO mdm.device_config (code, name, service_type)
SELECT N'WATER', N'Water, hourly', N'W'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = N'WATER');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'ELEC-1P'), N'E_AI', N'Active energy import', N'kWh', N'I', 15, 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'ELEC-1P') AND channel_code = N'E_AI');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'ELEC-1P'), N'E_RI', N'Reactive energy import', N'kvarh', N'I', 15, 2
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'ELEC-1P') AND channel_code = N'E_RI');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'ELEC-1P'), N'E_AI_REG', N'Active energy import register', N'kWh', N'S', 999999.999, 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'ELEC-1P') AND channel_code = N'E_AI_REG');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'ELEC-3P'), N'E_AI', N'Active energy import', N'kWh', N'I', 15, 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'ELEC-3P') AND channel_code = N'E_AI');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'ELEC-3P'), N'E_RI', N'Reactive energy import', N'kvarh', N'I', 15, 2
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'ELEC-3P') AND channel_code = N'E_RI');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'ELEC-3P'), N'E_AI_REG', N'Active energy import register', N'kWh', N'S', 999999.999, 3
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'ELEC-3P') AND channel_code = N'E_AI_REG');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'WATER'), N'W_VOL', N'Volume', N'm3', N'I', 60, 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'WATER') AND channel_code = N'W_VOL');
GO

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = N'WATER'), N'W_VOL_REG', N'Volume register', N'm3', N'S', 99999.999, 2
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = N'WATER') AND channel_code = N'W_VOL_REG');
GO

INSERT INTO mdm.tou_schedule (code, name, service_type)
SELECT N'TOU-E-EXAMPLE', N'Example peak/off-peak (PROPOSED, not a utility tariff)', N'E'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_schedule WHERE code = N'TOU-E-EXAMPLE');
GO

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = N'TOU-E-EXAMPLE'), N'OFFPEAK', N'Off-peak', 0, 1020
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = N'TOU-E-EXAMPLE') AND period_code = N'OFFPEAK' AND start_minute = 0);
GO

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = N'TOU-E-EXAMPLE'), N'PEAK', N'Peak', 1020, 1320
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = N'TOU-E-EXAMPLE') AND period_code = N'PEAK' AND start_minute = 1020);
GO

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = N'TOU-E-EXAMPLE'), N'OFFPEAK', N'Off-peak', 1320, 1440
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = N'TOU-E-EXAMPLE') AND period_code = N'OFFPEAK' AND start_minute = 1320);
GO

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT N'IF-01', N'Electricity HES readings, events, commissioning, commands', N'TWO_WAY', N'Electricity HES (simulator in test)', N'MDMS', N'SQL landing schema hes'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = N'IF-01');
GO

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT N'IF-02', N'Water HES readings, events, commissioning, commands', N'TWO_WAY', N'Water HES (simulator in test)', N'MDMS', N'SQL landing schema hes'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = N'IF-02');
GO

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT N'IF-03', N'Master-data synchronisation', N'INBOUND', N'CIS / asset register', N'MDMS', N'REST /api/v1/sync, CSV/XLSX import'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = N'IF-03');
GO

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT N'IF-04', N'Usage and billing determinants', N'OUTBOUND', N'MDMS', N'Billing (mock in test)', N'REST via outbox (contract Q-06)'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = N'IF-04');
GO

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT N'IF-05', N'Single sign-on', N'INBOUND', N'Identity provider', N'MDMS', N'OIDC'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = N'IF-05');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'display.time_zone', N'Africa/Cairo', N'STRING', N'IANA business and display time zone; local days and reports follow it.'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'display.time_zone');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'ingest.claim_batch_size', N'100', N'INT', N'Landing messages a worker claims per poll (implementation default, adjustable).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'ingest.claim_batch_size');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'ingest.stale_claim_minutes', N'10', N'INT', N'Claims older than this are released for another worker (implementation default, adjustable).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'ingest.stale_claim_minutes');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'ingest.max_attempts', N'5', N'INT', N'Claims after which a landing message goes to ERROR (implementation default, adjustable).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'ingest.max_attempts');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'vee.max_estimate_gap', N'4', N'INT', N'Informational only, not read by the engine: estimation limits are the MISS rule parameters maxEst and maxInterp of the active rule set (Q-07).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'vee.max_estimate_gap');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'billing.max_attempts', N'8', N'INT', N'Delivery attempts before an outbox row becomes DEAD (implementation default).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'billing.max_attempts');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'billing.allow_estimated', N'true', N'BOOL', N'PROPOSED (Q-06): whether estimated intervals may be billed.'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'billing.allow_estimated');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'billing.redeliver_corrections', N'false', N'BOOL', N'PROPOSED (Q-06): false = once a period is delivered, a recalculated version of the same service point and period is BLOCKED (prototype idempotency rule); true = deliver it as a correction with its own versioned key.'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'billing.redeliver_corrections');
GO

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT N'command.expiry_minutes', N'60', N'INT', N'Minutes after which an unapproved or undispatched simulated command expires (implementation default).'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = N'command.expiry_minutes');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'hes.read_batch', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'hes.read_batch');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'hes.interval_read', N'DAY', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'hes.interval_read');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'hes.register_read', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'hes.register_read');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'mdm.imd', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'mdm.imd');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'mdm.measurement_day', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'mdm.measurement_day');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'mdm.interval_value', N'DAY', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'mdm.interval_value');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'mdm.interval_change', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'mdm.interval_change');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'mdm.register_value', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'mdm.register_value');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'mdm.interface_message', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'mdm.interface_message');
GO

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT N'mdm.audit_log', N'MONTH', 1, 0
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = N'mdm.audit_log');
GO

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT N'OPS', N'Metering Operations', N'Master data, installations, events, commands and their approval, imports.', 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = N'OPS');
GO

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT N'DQA', N'Data Quality Analyst', N'Exceptions, editing and estimating values.', 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = N'DQA');
GO

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT N'BIL', N'Billing / Downstream Consumer', N'Usage calculation and delivery to billing.', 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = N'BIL');
GO

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT N'INT', N'Integration / Support Operator', N'Ingestion monitor, reprocessing, interface health.', 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = N'INT');
GO

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT N'AUD', N'Auditor / Read-only', N'Reports and the audit log.', 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = N'AUD');
GO

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT N'ADM', N'MDMS Administrator', N'Everything, plus users, roles and settings.', 1
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = N'ADM');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'md.view', N'View accounts, service points, devices, installations and configurations.', N'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'md.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'md.edit', N'Create and change accounts, service points, devices and configurations.', N'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'md.edit');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'inst.edit', N'Install, remove and exchange meters.', N'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'inst.edit');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'import.run', N'Run master-data imports and download templates.', N'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'import.run');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'sync.write', N'Push master data through the REST synchronisation interface (IF-03).', N'Master data'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'sync.write');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'ing.view', N'View the ingestion monitor, landing messages and interface log.', N'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'ing.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'ing.reprocess', N'Reprocess landing messages and IMD.', N'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'ing.reprocess');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'meas.view', N'View measurement days, intervals, registers and their history.', N'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'meas.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'meas.edit', N'Edit and estimate interval and register values.', N'Measurements'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'meas.edit');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'exc.view', N'View VEE exceptions.', N'Exceptions'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'exc.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'exc.work', N'Work on VEE exceptions.', N'Exceptions'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'exc.work');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'exc.assign', N'Assign VEE exceptions.', N'Exceptions'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'exc.assign');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'vee.view', N'View VEE rule sets.', N'VEE'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'vee.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'vee.config', N'Create, try and activate VEE rule set drafts.', N'VEE'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'vee.config');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'event.view', N'View device events.', N'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'event.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'event.ack', N'Acknowledge device events.', N'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'event.ack');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'cmd.view', N'View simulated remote commands.', N'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'cmd.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'cmd.request', N'Request simulated remote commands.', N'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'cmd.request');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'cmd.approve', N'Approve or reject simulated remote commands requested by another user.', N'Events and commands'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'cmd.approve');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'usage.view', N'View usage transactions, determinants and the billing outbox.', N'Usage and billing'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'usage.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'usage.run', N'Calculate usage and billing determinants.', N'Usage and billing'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'usage.run');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'out.send', N'Queue, resend or cancel deliveries to billing.', N'Usage and billing'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'out.send');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'report.view', N'View dashboards and reports and export them.', N'Reports'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'report.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'audit.view', N'View and verify the audit log.', N'Audit'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'audit.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'pii.view', N'See unmasked personal data.', N'Privacy'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'pii.view');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'admin.users', N'Manage users.', N'Administration'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'admin.users');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'admin.roles', N'Manage roles and permission grants.', N'Administration'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'admin.roles');
GO

INSERT INTO mdm.app_permission (code, description, category)
SELECT N'admin.settings', N'Change run-time settings, retention policies and archives.', N'Administration'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = N'admin.settings');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'md.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'md.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'md.edit', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'md.edit');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'inst.edit', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'inst.edit');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'import.run', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'import.run');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'meas.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'meas.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'event.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'event.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'event.ack', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'event.ack');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'cmd.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'cmd.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'cmd.request', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'cmd.request');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'cmd.approve', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'cmd.approve');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'OPS'), N'report.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'OPS') AND permission_code = N'report.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'md.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'md.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'ing.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'ing.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'meas.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'meas.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'meas.edit', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'meas.edit');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'exc.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'exc.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'exc.work', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'exc.work');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'exc.assign', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'exc.assign');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'vee.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'vee.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'vee.config', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'vee.config');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'DQA'), N'report.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'DQA') AND permission_code = N'report.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'BIL'), N'md.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'BIL') AND permission_code = N'md.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'BIL'), N'meas.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'BIL') AND permission_code = N'meas.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'BIL'), N'usage.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'BIL') AND permission_code = N'usage.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'BIL'), N'usage.run', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'BIL') AND permission_code = N'usage.run');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'BIL'), N'out.send', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'BIL') AND permission_code = N'out.send');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'BIL'), N'report.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'BIL') AND permission_code = N'report.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'md.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'md.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'ing.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'ing.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'ing.reprocess', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'ing.reprocess');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'import.run', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'import.run');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'sync.write', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'sync.write');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'event.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'event.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'cmd.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'cmd.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'usage.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'usage.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'INT'), N'report.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'INT') AND permission_code = N'report.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'md.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'md.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'ing.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'ing.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'meas.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'meas.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'exc.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'exc.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'vee.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'vee.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'event.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'event.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'cmd.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'cmd.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'usage.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'usage.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'report.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'report.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'AUD'), N'audit.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'AUD') AND permission_code = N'audit.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'md.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'md.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'md.edit', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'md.edit');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'inst.edit', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'inst.edit');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'import.run', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'import.run');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'sync.write', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'sync.write');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'ing.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'ing.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'ing.reprocess', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'ing.reprocess');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'meas.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'meas.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'meas.edit', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'meas.edit');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'exc.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'exc.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'exc.work', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'exc.work');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'exc.assign', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'exc.assign');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'vee.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'vee.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'vee.config', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'vee.config');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'event.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'event.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'event.ack', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'event.ack');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'cmd.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'cmd.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'cmd.request', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'cmd.request');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'cmd.approve', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'cmd.approve');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'usage.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'usage.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'usage.run', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'usage.run');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'out.send', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'out.send');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'report.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'report.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'audit.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'audit.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'pii.view', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'pii.view');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'admin.users', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'admin.users');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'admin.roles', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'admin.roles');
GO

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = N'ADM'), N'admin.settings', N'PROPOSED'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = N'ADM') AND permission_code = N'admin.settings');
GO

INSERT INTO mdm.vee_rule_set (version_no, status, change_reason, created_by)
SELECT 1, N'ACTIVE', N'Initial rule set. PROPOSED order and parameters (Q-07): from the User Guide rule list (secondary); not agreed.', N'system'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule_set WHERE version_no = 1);
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'DEV', N'Device and channel lookup', N'Incoming data must match a known meter and a measuring component of its configuration.', 10, N'A', N'A', N'ERROR', 1, 1, 1, N'{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'DEV');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'INST', N'Active installation on measurement date', N'The meter must be installed at a service point on the measurement date (effective dating).', 20, N'A', N'A', N'ERROR', 1, 1, 1, N'{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'INST');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'UOM', N'Unit of measure match', N'The received unit must equal the channel unit.', 30, N'A', N'A', N'ERROR', 1, 0, 1, N'{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'UOM');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'CNT', N'Interval count', N'An interval day must hold the expected number of intervals for the local day (92/96/100 quarter-hours).', 40, N'A', N'I', N'ERROR', 1, 0, 1, N'{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'CNT');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'NEG', N'Negative values', N'Negative interval consumption is invalid and is passed to estimation.', 50, N'A', N'I', N'WARNING', 1, 0, 0, N'{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'NEG');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'SPK', N'Spike check', N'An interval above factor x the 7-day reference for the same interval is invalid.', 60, N'A', N'I', N'WARNING', 1, 0, 0, N'{"factor": 8, "historyDays": 7}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'SPK');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'MISS', N'Missing / invalid interval estimation', N'Estimate missing or invalidated intervals up to a limit; above the limit the day is held for review.', 70, N'A', N'I', N'ERROR', 1, 0, 0, N'{"maxEst": 8, "method": "INTERP", "maxInterp": 4, "warnOnEst": 0}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'MISS');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'ZERO', N'Zero consumption day', N'A whole day of zero consumption on an installed meter.', 80, N'A', N'I', N'WARNING', 1, 0, 0, N'{}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'ZERO');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'HILO', N'High / low daily consumption', N'Daily total compared with the 7-day average.', 90, N'A', N'I', N'WARNING', 1, 0, 0, N'{"hi": 4, "lo": 0.15, "historyDays": 7}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'HILO');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'REG', N'Register decrease / rollover', N'A register reading below the previous one is an error unless it is a dial rollover.', 100, N'A', N'S', N'ERROR', 1, 0, 0, N'{"rollPct": 90}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'REG');
GO

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1'), N'SUM', N'Interval vs register consistency', N'The register advance must match the sum of the day''s intervals within tolerance.', 110, N'A', N'S', N'WARNING', 1, 0, 0, N'{"tol": 10}'
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = N'1') AND rule_code = N'SUM');
GO
