-- Advansys MDMS - 05_seed_reference.sql (Oracle, without partitioning)
-- Reference and seed data (idempotent).
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'kWh', 'Kilowatt-hour', 'ENERGY', 3 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'kWh')
/

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'Wh', 'Watt-hour', 'ENERGY', 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'Wh')
/

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'kvarh', 'Kilovar-hour', 'REACTIVE', 3 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'kvarh')
/

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'varh', 'Var-hour', 'REACTIVE', 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'varh')
/

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'm3', 'Cubic metre', 'VOLUME', 3 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'm3')
/

INSERT INTO mdm.uom (code, name, dimension, decimals)
SELECT 'L', 'Litre', 'VOLUME', 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.uom WHERE code = 'L')
/

INSERT INTO mdm.device_config (code, name, service_type)
SELECT 'ELEC-1P', 'Electricity single-phase, 15-minute', 'E' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = 'ELEC-1P')
/

INSERT INTO mdm.device_config (code, name, service_type)
SELECT 'ELEC-3P', 'Electricity three-phase, 15-minute', 'E' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = 'ELEC-3P')
/

INSERT INTO mdm.device_config (code, name, service_type)
SELECT 'WATER', 'Water, hourly', 'W' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.device_config WHERE code = 'WATER')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P'), 'E_AI', 'Active energy import', 'kWh', 'I', 15, 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P') AND channel_code = 'E_AI')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P'), 'E_RI', 'Reactive energy import', 'kvarh', 'I', 15, 2 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P') AND channel_code = 'E_RI')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P'), 'E_AI_REG', 'Active energy import register', 'kWh', 'S', 999999.999, 3 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-1P') AND channel_code = 'E_AI_REG')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P'), 'E_AI', 'Active energy import', 'kWh', 'I', 15, 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P') AND channel_code = 'E_AI')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P'), 'E_RI', 'Reactive energy import', 'kvarh', 'I', 15, 2 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P') AND channel_code = 'E_RI')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P'), 'E_AI_REG', 'Active energy import register', 'kWh', 'S', 999999.999, 3 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'ELEC-3P') AND channel_code = 'E_AI_REG')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, interval_minutes, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'WATER'), 'W_VOL', 'Volume', 'm3', 'I', 60, 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'WATER') AND channel_code = 'W_VOL')
/

INSERT INTO mdm.config_channel (device_config_id, channel_code, measurement_type, uom_code, channel_kind, dial_max, sort_no)
SELECT (SELECT id FROM mdm.device_config WHERE code = 'WATER'), 'W_VOL_REG', 'Volume register', 'm3', 'S', 99999.999, 2 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.config_channel WHERE device_config_id = (SELECT id FROM mdm.device_config WHERE code = 'WATER') AND channel_code = 'W_VOL_REG')
/

INSERT INTO mdm.tou_schedule (code, name, service_type)
SELECT 'TOU-E-EXAMPLE', 'Example peak/off-peak (PROPOSED, not a utility tariff)', 'E' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE')
/

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE'), 'OFFPEAK', 'Off-peak', 0, 1020 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE') AND period_code = 'OFFPEAK' AND start_minute = 0)
/

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE'), 'PEAK', 'Peak', 1020, 1320 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE') AND period_code = 'PEAK' AND start_minute = 1020)
/

INSERT INTO mdm.tou_period (tou_schedule_id, period_code, name, start_minute, end_minute)
SELECT (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE'), 'OFFPEAK', 'Off-peak', 1320, 1440 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.tou_period WHERE tou_schedule_id = (SELECT id FROM mdm.tou_schedule WHERE code = 'TOU-E-EXAMPLE') AND period_code = 'OFFPEAK' AND start_minute = 1320)
/

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-01', 'Electricity HES readings, events, commissioning, commands', 'TWO_WAY', 'Electricity HES (simulator in test)', 'MDMS', 'SQL landing schema hes' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-01')
/

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-02', 'Water HES readings, events, commissioning, commands', 'TWO_WAY', 'Water HES (simulator in test)', 'MDMS', 'SQL landing schema hes' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-02')
/

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-03', 'Master-data synchronisation', 'INBOUND', 'CIS / asset register', 'MDMS', 'REST /api/v1/sync, CSV/XLSX import' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-03')
/

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-04', 'Usage and billing determinants', 'OUTBOUND', 'MDMS', 'Billing (mock in test)', 'REST via outbox (contract Q-06)' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-04')
/

INSERT INTO mdm.interface_def (code, name, direction, source_name, target_name, protocol)
SELECT 'IF-05', 'Single sign-on', 'INBOUND', 'Identity provider', 'MDMS', 'OIDC' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.interface_def WHERE code = 'IF-05')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'display.time_zone', 'Africa/Cairo', 'STRING', 'IANA business and display time zone; local days and reports follow it.' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'display.time_zone')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'ingest.claim_batch_size', '100', 'INT', 'Landing messages a worker claims per poll (implementation default, adjustable).' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'ingest.claim_batch_size')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'ingest.stale_claim_minutes', '10', 'INT', 'Claims older than this are released for another worker (implementation default, adjustable).' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'ingest.stale_claim_minutes')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'ingest.max_attempts', '5', 'INT', 'Claims after which a landing message goes to ERROR (implementation default, adjustable).' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'ingest.max_attempts')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'vee.max_estimate_gap', '4', 'INT', 'Informational only, not read by the engine: estimation limits are the MISS rule parameters maxEst and maxInterp of the active rule set (Q-07).' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'vee.max_estimate_gap')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'billing.max_attempts', '8', 'INT', 'Delivery attempts before an outbox row becomes DEAD (implementation default).' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'billing.max_attempts')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'billing.allow_estimated', 'true', 'BOOL', 'PROPOSED (Q-06): whether estimated intervals may be billed.' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'billing.allow_estimated')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'billing.redeliver_corrections', 'false', 'BOOL', 'PROPOSED (Q-06): false = once a period is delivered, a recalculated version of the same service point and period is BLOCKED (prototype idempotency rule); true = deliver it as a correction with its own versioned key.' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'billing.redeliver_corrections')
/

INSERT INTO mdm.app_setting (setting_key, setting_value, value_type, description)
SELECT 'command.expiry_minutes', '60', 'INT', 'Minutes after which an unapproved or undispatched simulated command expires (implementation default).' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_setting WHERE setting_key = 'command.expiry_minutes')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'hes.read_batch', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'hes.read_batch')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'hes.interval_read', 'DAY', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'hes.interval_read')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'hes.register_read', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'hes.register_read')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.imd', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.imd')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.measurement_day', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.measurement_day')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.interval_value', 'DAY', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.interval_value')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.interval_change', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.interval_change')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.register_value', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.register_value')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.interface_message', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.interface_message')
/

INSERT INTO mdm.retention_policy (table_name, partition_grain, archive_before_drop, is_enabled)
SELECT 'mdm.audit_log', 'MONTH', 1, 0 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.retention_policy WHERE table_name = 'mdm.audit_log')
/

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'OPS', 'Metering Operations', 'Master data, installations, events, commands and their approval, imports.', 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'OPS')
/

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'DQA', 'Data Quality Analyst', 'Exceptions, editing and estimating values.', 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'DQA')
/

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'BIL', 'Billing / Downstream Consumer', 'Usage calculation and delivery to billing.', 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'BIL')
/

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'INT', 'Integration / Support Operator', 'Ingestion monitor, reprocessing, interface health.', 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'INT')
/

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'AUD', 'Auditor / Read-only', 'Reports and the audit log.', 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'AUD')
/

INSERT INTO mdm.app_role (code, name, description, is_system)
SELECT 'ADM', 'MDMS Administrator', 'Everything, plus users, roles and settings.', 1 FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_role WHERE code = 'ADM')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'md.view', 'View accounts, service points, devices, installations and configurations.', 'Master data' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'md.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'md.edit', 'Create and change accounts, service points, devices and configurations.', 'Master data' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'md.edit')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'inst.edit', 'Install, remove and exchange meters.', 'Master data' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'inst.edit')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'import.run', 'Run master-data imports and download templates.', 'Master data' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'import.run')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'sync.write', 'Push master data through the REST synchronisation interface (IF-03).', 'Master data' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'sync.write')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'ing.view', 'View the ingestion monitor, landing messages and interface log.', 'Measurements' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'ing.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'ing.reprocess', 'Reprocess landing messages and IMD.', 'Measurements' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'ing.reprocess')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'meas.view', 'View measurement days, intervals, registers and their history.', 'Measurements' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'meas.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'meas.edit', 'Edit and estimate interval and register values.', 'Measurements' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'meas.edit')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'exc.view', 'View VEE exceptions.', 'Exceptions' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'exc.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'exc.work', 'Work on VEE exceptions.', 'Exceptions' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'exc.work')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'exc.assign', 'Assign VEE exceptions.', 'Exceptions' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'exc.assign')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'vee.view', 'View VEE rule sets.', 'VEE' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'vee.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'vee.config', 'Create, try and activate VEE rule set drafts.', 'VEE' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'vee.config')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'event.view', 'View device events.', 'Events and commands' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'event.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'event.ack', 'Acknowledge device events.', 'Events and commands' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'event.ack')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'cmd.view', 'View simulated remote commands.', 'Events and commands' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'cmd.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'cmd.request', 'Request simulated remote commands.', 'Events and commands' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'cmd.request')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'cmd.approve', 'Approve or reject simulated remote commands requested by another user.', 'Events and commands' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'cmd.approve')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'usage.view', 'View usage transactions, determinants and the billing outbox.', 'Usage and billing' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'usage.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'usage.run', 'Calculate usage and billing determinants.', 'Usage and billing' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'usage.run')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'out.send', 'Queue, resend or cancel deliveries to billing.', 'Usage and billing' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'out.send')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'report.view', 'View dashboards and reports and export them.', 'Reports' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'report.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'audit.view', 'View and verify the audit log.', 'Audit' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'audit.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'pii.view', 'See unmasked personal data.', 'Privacy' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'pii.view')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'admin.users', 'Manage users.', 'Administration' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'admin.users')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'admin.roles', 'Manage roles and permission grants.', 'Administration' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'admin.roles')
/

INSERT INTO mdm.app_permission (code, description, category)
SELECT 'admin.settings', 'Change run-time settings, retention policies and archives.', 'Administration' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.app_permission WHERE code = 'admin.settings')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'md.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'md.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'md.edit', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'md.edit')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'inst.edit', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'inst.edit')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'import.run', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'import.run')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'meas.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'meas.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'event.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'event.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'event.ack', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'event.ack')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'cmd.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'cmd.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'cmd.request', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'cmd.request')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'cmd.approve', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'cmd.approve')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'OPS'), 'report.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'OPS') AND permission_code = 'report.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'md.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'md.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'ing.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'ing.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'meas.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'meas.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'meas.edit', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'meas.edit')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'exc.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'exc.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'exc.work', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'exc.work')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'exc.assign', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'exc.assign')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'vee.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'vee.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'vee.config', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'vee.config')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'DQA'), 'report.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'DQA') AND permission_code = 'report.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'md.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'md.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'meas.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'meas.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'usage.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'usage.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'usage.run', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'usage.run')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'out.send', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'out.send')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'BIL'), 'report.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'BIL') AND permission_code = 'report.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'md.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'md.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'ing.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'ing.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'ing.reprocess', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'ing.reprocess')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'import.run', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'import.run')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'sync.write', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'sync.write')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'event.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'event.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'cmd.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'cmd.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'usage.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'usage.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'INT'), 'report.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'INT') AND permission_code = 'report.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'md.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'md.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'ing.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'ing.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'meas.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'meas.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'exc.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'exc.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'vee.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'vee.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'event.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'event.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'cmd.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'cmd.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'usage.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'usage.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'report.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'report.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'AUD'), 'audit.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'AUD') AND permission_code = 'audit.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'md.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'md.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'md.edit', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'md.edit')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'inst.edit', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'inst.edit')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'import.run', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'import.run')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'sync.write', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'sync.write')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'ing.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'ing.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'ing.reprocess', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'ing.reprocess')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'meas.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'meas.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'meas.edit', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'meas.edit')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'exc.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'exc.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'exc.work', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'exc.work')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'exc.assign', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'exc.assign')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'vee.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'vee.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'vee.config', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'vee.config')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'event.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'event.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'event.ack', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'event.ack')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'cmd.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'cmd.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'cmd.request', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'cmd.request')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'cmd.approve', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'cmd.approve')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'usage.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'usage.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'usage.run', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'usage.run')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'out.send', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'out.send')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'report.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'report.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'audit.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'audit.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'pii.view', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'pii.view')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'admin.users', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'admin.users')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'admin.roles', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'admin.roles')
/

INSERT INTO mdm.role_permission (role_id, permission_code, origin)
SELECT (SELECT id FROM mdm.app_role WHERE code = 'ADM'), 'admin.settings', 'PROPOSED' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.role_permission WHERE role_id = (SELECT id FROM mdm.app_role WHERE code = 'ADM') AND permission_code = 'admin.settings')
/

INSERT INTO mdm.vee_rule_set (version_no, status, change_reason, created_by)
SELECT 1, 'ACTIVE', 'Initial rule set. PROPOSED order and parameters (Q-07): from the User Guide rule list (secondary); not agreed.', 'system' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule_set WHERE version_no = 1)
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'DEV', 'Device and channel lookup', 'Incoming data must match a known meter and a measuring component of its configuration.', 10, 'A', 'A', 'ERROR', 1, 1, 1, '{}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'DEV')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'INST', 'Active installation on measurement date', 'The meter must be installed at a service point on the measurement date (effective dating).', 20, 'A', 'A', 'ERROR', 1, 1, 1, '{}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'INST')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'UOM', 'Unit of measure match', 'The received unit must equal the channel unit.', 30, 'A', 'A', 'ERROR', 1, 0, 1, '{}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'UOM')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'CNT', 'Interval count', 'An interval day must hold the expected number of intervals for the local day (92/96/100 quarter-hours).', 40, 'A', 'I', 'ERROR', 1, 0, 1, '{}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'CNT')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'NEG', 'Negative values', 'Negative interval consumption is invalid and is passed to estimation.', 50, 'A', 'I', 'WARNING', 1, 0, 0, '{}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'NEG')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'SPK', 'Spike check', 'An interval above factor x the 7-day reference for the same interval is invalid.', 60, 'A', 'I', 'WARNING', 1, 0, 0, '{"factor": 8, "historyDays": 7}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'SPK')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'MISS', 'Missing / invalid interval estimation', 'Estimate missing or invalidated intervals up to a limit; above the limit the day is held for review.', 70, 'A', 'I', 'ERROR', 1, 0, 0, '{"maxEst": 8, "method": "INTERP", "maxInterp": 4, "warnOnEst": 0}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'MISS')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'ZERO', 'Zero consumption day', 'A whole day of zero consumption on an installed meter.', 80, 'A', 'I', 'WARNING', 1, 0, 0, '{}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'ZERO')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'HILO', 'High / low daily consumption', 'Daily total compared with the 7-day average.', 90, 'A', 'I', 'WARNING', 1, 0, 0, '{"hi": 4, "lo": 0.15, "historyDays": 7}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'HILO')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'REG', 'Register decrease / rollover', 'A register reading below the previous one is an error unless it is a dial rollover.', 100, 'A', 'S', 'ERROR', 1, 0, 0, '{"rollPct": 90}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'REG')
/

INSERT INTO mdm.vee_rule (rule_set_id, rule_code, name, description, sequence_no, service_type, channel_kind, severity, is_enabled, is_locked, stops_chain, params)
SELECT (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1'), 'SUM', 'Interval vs register consistency', 'The register advance must match the sum of the day''s intervals within tolerance.', 110, 'A', 'S', 'WARNING', 1, 0, 0, '{"tol": 10}' FROM dual
 WHERE NOT EXISTS (SELECT 1 FROM mdm.vee_rule WHERE rule_set_id = (SELECT id FROM mdm.vee_rule_set WHERE version_no = '1') AND rule_code = 'SUM')
/
