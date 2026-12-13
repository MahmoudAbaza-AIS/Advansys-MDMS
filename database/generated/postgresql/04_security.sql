-- Advansys MDMS - 04_security.sql (PostgreSQL)
-- Grants and masked reporting views.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

REVOKE ALL ON SCHEMA hes FROM PUBLIC;
-- @@batch

REVOKE ALL ON SCHEMA mdm FROM PUBLIC;
-- @@batch

GRANT USAGE ON SCHEMA hes TO hes_writer, mdm_app;
-- @@batch

GRANT USAGE ON SCHEMA mdm TO mdm_app, mdm_reader;
-- @@batch

CREATE VIEW mdm.v_account AS
SELECT
    id,
    account_no,
    CAST(NULL AS varchar(200)) AS customer_name,
    CAST(NULL AS varchar(30)) AS phone,
    CAST(NULL AS varchar(200)) AS email,
    customer_class,
    status,
    source,
    created_at_utc,
    created_by,
    updated_at_utc,
    updated_by,
    row_version
  FROM mdm.account;
-- @@batch

CREATE VIEW mdm.v_service_point AS
SELECT
    id,
    sp_no,
    service_type,
    premise_class,
    district_id,
    CAST(NULL AS varchar(300)) AS address_line,
    CAST(NULL AS numeric(9,6)) AS latitude,
    CAST(NULL AS numeric(9,6)) AS longitude,
    tariff_code,
    account_id,
    status,
    source,
    created_at_utc,
    created_by,
    updated_at_utc,
    updated_by,
    row_version
  FROM mdm.service_point;
-- @@batch

CREATE VIEW mdm.v_app_user AS
SELECT
    id,
    username,
    display_name,
    CAST(NULL AS varchar(200)) AS email,
    auth_source,
    is_active,
    locale,
    failed_login_count,
    locked_until_utc,
    last_login_utc,
    created_at_utc,
    created_by,
    updated_at_utc,
    updated_by,
    row_version
  FROM mdm.app_user;
-- @@batch

CREATE VIEW mdm.v_audit_log AS
SELECT
    id,
    occurred_at_utc,
    user_id,
    username,
    role_codes,
    action,
    entity_type,
    entity_id,
    before_data,
    after_data,
    note,
    CAST(NULL AS varchar(45)) AS client_ip,
    corr_id,
    chain_id,
    chain_seq,
    prev_hash,
    row_hash
  FROM mdm.audit_log;
-- @@batch

GRANT SELECT ON mdm.schema_version TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.schema_version TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.meter TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.meter TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.read_batch TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.read_batch TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.interval_read TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.interval_read TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.register_read TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.register_read TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.device_event TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.device_event TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.commissioning TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.commissioning TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.command_request TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.command_request TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.sim_run TO hes_writer;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON hes.sim_run TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.uom TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.uom TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.district TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.district TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.tariff TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.tariff TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.device_config TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.device_config TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.config_channel TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.config_channel TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.tou_schedule TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.tou_schedule TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.tou_period TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.tou_period TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.interface_def TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.interface_def TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.app_setting TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.app_setting TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.retention_policy TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.retention_policy TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.partition_archive TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.partition_archive TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.account TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.v_account TO mdm_reader;
-- @@batch

GRANT SELECT ON mdm.v_account TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.service_point TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.v_service_point TO mdm_reader;
-- @@batch

GRANT SELECT ON mdm.v_service_point TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.device TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.device TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.measuring_component TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.measuring_component TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.install_event TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.install_event TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.inbound_message TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.inbound_message TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.imd TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.imd TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.measurement_day TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.measurement_day TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.interval_value TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.interval_value TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT ON mdm.interval_change TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.interval_change TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.register_value TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.register_value TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.app_user TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.v_app_user TO mdm_reader;
-- @@batch

GRANT SELECT ON mdm.v_app_user TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.app_role TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.app_role TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.app_permission TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.app_permission TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.role_permission TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.role_permission TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.user_role TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.user_role TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.refresh_token TO mdm_app;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.vee_rule_set TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.vee_rule_set TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.vee_rule TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.vee_rule TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.vee_exception TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.vee_exception TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT ON mdm.exception_history TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.exception_history TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.device_event TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.device_event TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.remote_command TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.remote_command TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.usage_request TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.usage_request TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.usage_txn TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.usage_txn TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.usage_determinant TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.usage_determinant TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.usage_issue TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.usage_issue TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.usage_txn_device TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.usage_txn_device TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.billing_outbox TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.billing_outbox TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT ON mdm.interface_message TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.interface_message TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.import_job TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.import_job TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.import_error TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.import_error TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE ON mdm.migration_batch TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.migration_batch TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT, UPDATE, DELETE ON mdm.job_run TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.job_run TO mdm_reader;
-- @@batch

GRANT SELECT, INSERT ON mdm.audit_log TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.v_audit_log TO mdm_reader;
-- @@batch

GRANT SELECT ON mdm.v_audit_log TO mdm_app;
-- @@batch

GRANT SELECT ON mdm.v_partition TO mdm_app;
-- @@batch

GRANT EXECUTE ON FUNCTION hes.ensure_partitions(date, date) TO hes_writer, mdm_app;
-- @@batch

GRANT EXECUTE ON FUNCTION mdm.ensure_partitions(date, date) TO mdm_app;
-- @@batch

GRANT EXECUTE ON FUNCTION mdm.drop_archived_partition(text, text) TO mdm_app;
-- @@batch
