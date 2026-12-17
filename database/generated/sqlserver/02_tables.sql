-- Advansys MDMS - 02_tables.sql (SQL Server)
-- Tables, keys, constraints, indexes and comments.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

CREATE TABLE mdm.schema_version (
    version_no int NOT NULL,
    model_version nvarchar(40) NOT NULL,
    provider nvarchar(12) NOT NULL,
    script_hash nvarchar(64) NOT NULL,
    applied_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    applied_by nvarchar(64) NOT NULL,
    CONSTRAINT pk_schema_version PRIMARY KEY (version_no)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Installed model versions. Written by the setup identity only; the application reads it at start-up.', N'SCHEMA', N'mdm', N'TABLE', N'schema_version';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Sequential installation number.', N'SCHEMA', N'mdm', N'TABLE', N'schema_version', N'COLUMN', N'version_no';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Logical model version (MdmsModel.Version).', N'SCHEMA', N'mdm', N'TABLE', N'schema_version', N'COLUMN', N'model_version';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Database provider the scripts were generated for.', N'SCHEMA', N'mdm', N'TABLE', N'schema_version', N'COLUMN', N'provider';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'SHA-256 of the applied script set, to detect hand-edited scripts.', N'SCHEMA', N'mdm', N'TABLE', N'schema_version', N'COLUMN', N'script_hash';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Database login that ran the installation.', N'SCHEMA', N'mdm', N'TABLE', N'schema_version', N'COLUMN', N'applied_by';
GO

CREATE TABLE hes.meter (
    id bigint IDENTITY(1,1) NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    serial_no nvarchar(40) NOT NULL,
    service_type nvarchar(1) NOT NULL,
    manufacturer nvarchar(60) NOT NULL,
    model nvarchar(60) NOT NULL,
    firmware nvarchar(30),
    comm_address nvarchar(64),
    comm_status nvarchar(10) DEFAULT N'ONLINE' NOT NULL,
    relay_state nvarchar(12) DEFAULT N'CONNECTED' NOT NULL,
    last_contact_utc datetime2(3),
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    CONSTRAINT pk_meter PRIMARY KEY (id),
    CONSTRAINT uq_meter_1 UNIQUE (meter_no),
    CONSTRAINT uq_meter_2 UNIQUE (serial_no),
    CONSTRAINT ck_meter_service_type CHECK (service_type IN (N'E', N'W')),
    CONSTRAINT ck_meter_comm_status CHECK (comm_status IN (N'ONLINE', N'OFFLINE')),
    CONSTRAINT ck_meter_relay_state CHECK (relay_state IN (N'CONNECTED', N'DISCONNECTED', N'NONE'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Meter fleet as known by the head-end system (simulated): communication address, relay state, last contact.', N'SCHEMA', N'hes', N'TABLE', N'meter';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'hes', N'TABLE', N'meter', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Meter number; matches mdm.device.meter_no.', N'SCHEMA', N'hes', N'TABLE', N'meter', N'COLUMN', N'meter_no';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Manufacturer serial number.', N'SCHEMA', N'hes', N'TABLE', N'meter', N'COLUMN', N'serial_no';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'E = electricity, W = water.', N'SCHEMA', N'hes', N'TABLE', N'meter', N'COLUMN', N'service_type';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Network address of the meter or its communication module.', N'SCHEMA', N'hes', N'TABLE', N'meter', N'COLUMN', N'comm_address';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Supply relay state, changed by simulated remote commands.', N'SCHEMA', N'hes', N'TABLE', N'meter', N'COLUMN', N'relay_state';
GO

CREATE TABLE hes.read_batch (
    id bigint IDENTITY(1,1) NOT NULL,
    batch_ref nvarchar(64) NOT NULL,
    source_system nvarchar(16) DEFAULT N'HES_SIM' NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    read_date date NOT NULL,
    sent_at_utc datetime2(3),
    received_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    channel_count smallint DEFAULT 0 NOT NULL,
    payload_hash nvarchar(64),
    is_late bit DEFAULT 0 NOT NULL,
    is_resend bit DEFAULT 0 NOT NULL,
    status nvarchar(10) DEFAULT N'NEW' NOT NULL,
    attempt_count smallint DEFAULT 0 NOT NULL,
    picked_by nvarchar(64),
    picked_at_utc datetime2(3),
    processed_at_utc datetime2(3),
    error_text nvarchar(1000),
    corr_id nvarchar(40) NOT NULL,
    CONSTRAINT pk_read_batch PRIMARY KEY (id, read_date),
    CONSTRAINT ck_read_batch_source_system CHECK (source_system IN (N'HES_SIM', N'HES', N'UPLOAD', N'MANUAL', N'API', N'MIGRATION')),
    CONSTRAINT ck_read_batch_status CHECK (status IN (N'NEW', N'PICKED', N'PROCESSED', N'REJECTED', N'DUPLICATE', N'ERROR'))
) ON ps_mdms_month_date(read_date);
GO

CREATE INDEX ix_read_batch_claim ON hes.read_batch (status, received_at_utc);
GO

CREATE INDEX ix_read_batch_ref ON hes.read_batch (batch_ref);
GO

CREATE INDEX ix_read_batch_meter ON hes.read_batch (meter_no, read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'One inbound message: one meter, one measurement day, one or more channels. The worker claims rows with status NEW.', N'SCHEMA', N'hes', N'TABLE', N'read_batch';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Message ID from the source. Repeats are accepted here; MDMS detects duplicates.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'batch_ref';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Local business date the readings belong to (partition key).', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'read_date';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Time the source sent the message.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'sent_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'SHA-256 of the normalised payload, for duplicate-content detection.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'payload_hash';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'True when received after the normal collection window.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'is_late';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'True when the source flags the message as a resend or correction.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'is_resend';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Processing status.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'status';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Claims so far; rows over the limit go to ERROR.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'attempt_count';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Worker instance that claimed the row.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'picked_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Claim time; claims older than the stale limit are released.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'picked_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Unique per delivered message; carried through IMD, measurements and logs.', N'SCHEMA', N'hes', N'TABLE', N'read_batch', N'COLUMN', N'corr_id';
GO

CREATE TABLE hes.interval_read (
    batch_id bigint NOT NULL,
    read_date date NOT NULL,
    channel_code nvarchar(16) NOT NULL,
    uom_code nvarchar(10) NOT NULL,
    seq_no smallint NOT NULL,
    interval_start_utc datetime2(3) NOT NULL,
    interval_minutes smallint NOT NULL,
    value decimal(14,4),
    status_flags int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_interval_read PRIMARY KEY (batch_id, read_date, channel_code, seq_no)
) ON ps_mdms_day_date(read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Raw interval values of a read batch, exactly as received.', N'SCHEMA', N'hes', N'TABLE', N'interval_read';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Partition key, equal to the batch read_date.', N'SCHEMA', N'hes', N'TABLE', N'interval_read', N'COLUMN', N'read_date';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Interval number within the local day, from 1.', N'SCHEMA', N'hes', N'TABLE', N'interval_read', N'COLUMN', N'seq_no';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Null when the source sent no value.', N'SCHEMA', N'hes', N'TABLE', N'interval_read', N'COLUMN', N'value';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Head-end quality bits (power fail, clock adjusted, meter estimated).', N'SCHEMA', N'hes', N'TABLE', N'interval_read', N'COLUMN', N'status_flags';
GO

CREATE TABLE hes.register_read (
    batch_id bigint NOT NULL,
    read_date date NOT NULL,
    channel_code nvarchar(16) NOT NULL,
    uom_code nvarchar(10) NOT NULL,
    read_at_utc datetime2(3) NOT NULL,
    value decimal(18,6),
    status_flags int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_register_read PRIMARY KEY (batch_id, read_date, channel_code)
) ON ps_mdms_month_date(read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Raw register (cumulative) readings of a read batch.', N'SCHEMA', N'hes', N'TABLE', N'register_read';
GO

CREATE TABLE hes.device_event (
    id bigint IDENTITY(1,1) NOT NULL,
    event_ref nvarchar(64) NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    event_code nvarchar(24) NOT NULL,
    severity nvarchar(8) DEFAULT N'INFO' NOT NULL,
    occurred_at_utc datetime2(3) NOT NULL,
    received_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    details nvarchar(1000),
    status nvarchar(10) DEFAULT N'NEW' NOT NULL,
    attempt_count smallint DEFAULT 0 NOT NULL,
    picked_by nvarchar(64),
    picked_at_utc datetime2(3),
    processed_at_utc datetime2(3),
    error_text nvarchar(1000),
    corr_id nvarchar(40),
    CONSTRAINT pk_device_event PRIMARY KEY (id),
    CONSTRAINT uq_device_event_1 UNIQUE (event_ref),
    CONSTRAINT ck_device_event_event_code CHECK (event_code IN (N'POWER_OUT', N'POWER_RESTORE', N'TAMPER', N'COVER_OPEN', N'LOW_BATTERY', N'REVERSE_FLOW', N'LEAK', N'MAGNETIC', N'CLOCK_SYNC', N'RELAY_CHANGE')),
    CONSTRAINT ck_device_event_severity CHECK (severity IN (N'INFO', N'WARNING', N'CRITICAL')),
    CONSTRAINT ck_device_event_status CHECK (status IN (N'NEW', N'PICKED', N'PROCESSED', N'REJECTED', N'DUPLICATE', N'ERROR'))
);
GO

CREATE INDEX ix_device_event_claim ON hes.device_event (status, received_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Events reported by meters (outage, restore, tamper, leak, ...). The worker claims rows with status NEW.', N'SCHEMA', N'hes', N'TABLE', N'device_event';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'hes', N'TABLE', N'device_event', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Event ID from the source; unique.', N'SCHEMA', N'hes', N'TABLE', N'device_event', N'COLUMN', N'event_ref';
GO

CREATE TABLE hes.commissioning (
    id bigint IDENTITY(1,1) NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    serial_no nvarchar(40) NOT NULL,
    service_type nvarchar(1) NOT NULL,
    device_config_code nvarchar(20),
    manufacturer nvarchar(60) NOT NULL,
    model nvarchar(60) NOT NULL,
    firmware nvarchar(30),
    comm_address nvarchar(64),
    commissioned_at_utc datetime2(3) NOT NULL,
    received_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    status nvarchar(10) DEFAULT N'NEW' NOT NULL,
    attempt_count smallint DEFAULT 0 NOT NULL,
    picked_by nvarchar(64),
    picked_at_utc datetime2(3),
    processed_at_utc datetime2(3),
    error_text nvarchar(1000),
    corr_id nvarchar(40),
    CONSTRAINT pk_commissioning PRIMARY KEY (id),
    CONSTRAINT ck_commissioning_service_type CHECK (service_type IN (N'E', N'W')),
    CONSTRAINT ck_commissioning_status CHECK (status IN (N'NEW', N'PICKED', N'PROCESSED', N'REJECTED', N'DUPLICATE', N'ERROR'))
);
GO

CREATE INDEX ix_commissioning_claim ON hes.commissioning (status, received_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'New meters announced by the head-end before MDMS knows them. The worker creates them as devices in stock (source HES).', N'SCHEMA', N'hes', N'TABLE', N'commissioning';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'hes', N'TABLE', N'commissioning', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Configuration code; defaulted from the service type when absent.', N'SCHEMA', N'hes', N'TABLE', N'commissioning', N'COLUMN', N'device_config_code';
GO

CREATE TABLE hes.command_request (
    id bigint IDENTITY(1,1) NOT NULL,
    command_ref nvarchar(40) NOT NULL,
    mdm_command_id bigint NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    command_type nvarchar(20) NOT NULL,
    requested_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    expires_at_utc datetime2(3),
    status nvarchar(10) DEFAULT N'NEW' NOT NULL,
    picked_by nvarchar(64),
    picked_at_utc datetime2(3),
    executed_at_utc datetime2(3),
    result_code nvarchar(20),
    result_text nvarchar(1000),
    result_batch_ref nvarchar(64),
    result_taken bit DEFAULT 0 NOT NULL,
    corr_id nvarchar(40),
    CONSTRAINT pk_command_request PRIMARY KEY (id),
    CONSTRAINT uq_command_request_1 UNIQUE (command_ref),
    CONSTRAINT ck_command_request_co_8eacc96c CHECK (command_type IN (N'ON_DEMAND_READ', N'DISCONNECT', N'RECONNECT', N'TIME_SYNC')),
    CONSTRAINT ck_command_request_status CHECK (status IN (N'NEW', N'PICKED', N'EXECUTED', N'FAILED', N'EXPIRED'))
);
GO

CREATE INDEX ix_command_request_claim ON hes.command_request (status, requested_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Approved simulated remote commands written by MDMS for the head-end (simulator) to execute. Never sent to real devices.', N'SCHEMA', N'hes', N'TABLE', N'command_request';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'hes', N'TABLE', N'command_request', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Equals mdm.remote_command.command_no.', N'SCHEMA', N'hes', N'TABLE', N'command_request', N'COLUMN', N'command_ref';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Read batch produced by an on-demand read.', N'SCHEMA', N'hes', N'TABLE', N'command_request', N'COLUMN', N'result_batch_ref';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'True once MDMS has copied the result to mdm.remote_command.', N'SCHEMA', N'hes', N'TABLE', N'command_request', N'COLUMN', N'result_taken';
GO

CREATE TABLE hes.sim_run (
    id bigint IDENTITY(1,1) NOT NULL,
    run_type nvarchar(10) NOT NULL,
    scenario nvarchar(40),
    started_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    stopped_at_utc datetime2(3),
    meter_count int NOT NULL,
    seed int NOT NULL,
    defect_pct decimal(5,2) NOT NULL,
    defect_types nvarchar(300),
    messages_sent bigint DEFAULT 0 NOT NULL,
    started_by nvarchar(64),
    CONSTRAINT pk_sim_run PRIMARY KEY (id),
    CONSTRAINT ck_sim_run_run_type CHECK (run_type IN (N'FEED', N'BACKFILL', N'SCENARIO', N'COMMISSION', N'MIGRATION'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Runs of the HES simulator (feed, back-fill, scenarios), for traceability of generated test data.', N'SCHEMA', N'hes', N'TABLE', N'sim_run';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'hes', N'TABLE', N'sim_run', N'COLUMN', N'id';
GO

CREATE TABLE mdm.uom (
    code nvarchar(10) NOT NULL,
    name nvarchar(60) NOT NULL,
    dimension nvarchar(12) NOT NULL,
    decimals smallint DEFAULT 3 NOT NULL,
    CONSTRAINT pk_uom PRIMARY KEY (code),
    CONSTRAINT ck_uom_dimension CHECK (dimension IN (N'ENERGY', N'REACTIVE', N'POWER', N'VOLUME', N'FLOW', N'OTHER'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Units of measure.', N'SCHEMA', N'mdm', N'TABLE', N'uom';
GO

CREATE TABLE mdm.district (
    id bigint IDENTITY(1,1) NOT NULL,
    code nvarchar(20) NOT NULL,
    name nvarchar(80) NOT NULL,
    governorate nvarchar(80) NOT NULL,
    is_active bit DEFAULT 1 NOT NULL,
    CONSTRAINT pk_district PRIMARY KEY (id),
    CONSTRAINT uq_district_1 UNIQUE (code)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Districts used to group service points. Utility-specific; not seeded.', N'SCHEMA', N'mdm', N'TABLE', N'district';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'district', N'COLUMN', N'id';
GO

CREATE TABLE mdm.tariff (
    code nvarchar(20) NOT NULL,
    name nvarchar(100) NOT NULL,
    service_type nvarchar(1) NOT NULL,
    is_active bit DEFAULT 1 NOT NULL,
    CONSTRAINT pk_tariff PRIMARY KEY (code),
    CONSTRAINT ck_tariff_service_type CHECK (service_type IN (N'E', N'W'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Tariff codes passed to billing. Rates are owned by billing, not MDMS. Utility-specific; not seeded.', N'SCHEMA', N'mdm', N'TABLE', N'tariff';
GO

CREATE TABLE mdm.device_config (
    id bigint IDENTITY(1,1) NOT NULL,
    code nvarchar(20) NOT NULL,
    name nvarchar(100) NOT NULL,
    service_type nvarchar(1) NOT NULL,
    is_active bit DEFAULT 1 NOT NULL,
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    CONSTRAINT pk_device_config PRIMARY KEY (id),
    CONSTRAINT uq_device_config_1 UNIQUE (code),
    CONSTRAINT ck_device_config_service_type CHECK (service_type IN (N'E', N'W'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Meter configurations: which measuring channels a meter type carries.', N'SCHEMA', N'mdm', N'TABLE', N'device_config';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'device_config', N'COLUMN', N'id';
GO

CREATE TABLE mdm.config_channel (
    id bigint IDENTITY(1,1) NOT NULL,
    device_config_id bigint NOT NULL,
    channel_code nvarchar(16) NOT NULL,
    measurement_type nvarchar(60) NOT NULL,
    uom_code nvarchar(10) NOT NULL,
    channel_kind nvarchar(1) NOT NULL,
    interval_minutes smallint,
    dial_max decimal(18,6),
    sort_no smallint DEFAULT 0 NOT NULL,
    CONSTRAINT pk_config_channel PRIMARY KEY (id),
    CONSTRAINT uq_config_channel_1 UNIQUE (device_config_id, channel_code),
    CONSTRAINT ck_config_channel_channel_kind CHECK (channel_kind IN (N'I', N'S')),
    CONSTRAINT ck_config_channel_interval CHECK ((channel_kind = 'I' AND interval_minutes IN (5, 15, 30, 60)) OR (channel_kind = 'S' AND interval_minutes IS NULL)),
    CONSTRAINT fk_config_channel_dev_d1fef83a FOREIGN KEY (device_config_id) REFERENCES mdm.device_config (id),
    CONSTRAINT fk_config_channel_uom_code FOREIGN KEY (uom_code) REFERENCES mdm.uom (code)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Channel definitions of a configuration.', N'SCHEMA', N'mdm', N'TABLE', N'config_channel';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'config_channel', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'I = interval, S = scalar register.', N'SCHEMA', N'mdm', N'TABLE', N'config_channel', N'COLUMN', N'channel_kind';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'5, 15, 30 or 60 for interval channels.', N'SCHEMA', N'mdm', N'TABLE', N'config_channel', N'COLUMN', N'interval_minutes';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Register maximum before rollover.', N'SCHEMA', N'mdm', N'TABLE', N'config_channel', N'COLUMN', N'dial_max';
GO

CREATE TABLE mdm.tou_schedule (
    id bigint IDENTITY(1,1) NOT NULL,
    code nvarchar(20) NOT NULL,
    name nvarchar(100) NOT NULL,
    service_type nvarchar(1) NOT NULL,
    is_active bit DEFAULT 1 NOT NULL,
    CONSTRAINT pk_tou_schedule PRIMARY KEY (id),
    CONSTRAINT uq_tou_schedule_1 UNIQUE (code),
    CONSTRAINT ck_tou_schedule_service_type CHECK (service_type IN (N'E', N'W'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Time-of-use schedules that split consumption into billing periods. Utility-specific; one PROPOSED example is seeded.', N'SCHEMA', N'mdm', N'TABLE', N'tou_schedule';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'tou_schedule', N'COLUMN', N'id';
GO

CREATE TABLE mdm.tou_period (
    id bigint IDENTITY(1,1) NOT NULL,
    tou_schedule_id bigint NOT NULL,
    period_code nvarchar(20) NOT NULL,
    name nvarchar(60) NOT NULL,
    start_minute smallint NOT NULL,
    end_minute smallint NOT NULL,
    day_mask smallint DEFAULT 127 NOT NULL,
    CONSTRAINT pk_tou_period PRIMARY KEY (id),
    CONSTRAINT uq_tou_period_1 UNIQUE (tou_schedule_id, period_code, start_minute),
    CONSTRAINT ck_tou_period_minutes CHECK (start_minute >= 0 AND end_minute <= 1440 AND start_minute < end_minute),
    CONSTRAINT fk_tou_period_tou_schedule_id FOREIGN KEY (tou_schedule_id) REFERENCES mdm.tou_schedule (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Periods of a time-of-use schedule, in local minutes from midnight.', N'SCHEMA', N'mdm', N'TABLE', N'tou_period';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'tou_period', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Weekday bitmask, Sunday = 1 ... Saturday = 64.', N'SCHEMA', N'mdm', N'TABLE', N'tou_period', N'COLUMN', N'day_mask';
GO

CREATE TABLE mdm.interface_def (
    code nvarchar(10) NOT NULL,
    name nvarchar(100) NOT NULL,
    direction nvarchar(8) NOT NULL,
    source_name nvarchar(100) NOT NULL,
    target_name nvarchar(100) NOT NULL,
    protocol nvarchar(60) NOT NULL,
    is_active bit DEFAULT 1 NOT NULL,
    CONSTRAINT pk_interface_def PRIMARY KEY (code),
    CONSTRAINT ck_interface_def_direction CHECK (direction IN (N'INBOUND', N'OUTBOUND', N'TWO_WAY'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Interface inventory IF-01 to IF-05 (names from Arch §3.1; protocols per this build).', N'SCHEMA', N'mdm', N'TABLE', N'interface_def';
GO

CREATE TABLE mdm.app_setting (
    setting_key nvarchar(100) NOT NULL,
    setting_value nvarchar(2000) NOT NULL,
    value_type nvarchar(10) DEFAULT N'STRING' NOT NULL,
    description nvarchar(500),
    updated_by nvarchar(64),
    updated_at_utc datetime2(3),
    CONSTRAINT pk_app_setting PRIMARY KEY (setting_key),
    CONSTRAINT ck_app_setting_value_type CHECK (value_type IN (N'STRING', N'INT', N'DECIMAL', N'BOOL', N'JSON'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Settings that administrators change at run time (deployment settings stay in configuration files).', N'SCHEMA', N'mdm', N'TABLE', N'app_setting';
GO

CREATE TABLE mdm.retention_policy (
    table_name nvarchar(60) NOT NULL,
    keep_days int,
    partition_grain nvarchar(5) NOT NULL,
    archive_before_drop bit DEFAULT 1 NOT NULL,
    is_enabled bit DEFAULT 0 NOT NULL,
    updated_by nvarchar(64),
    updated_at_utc datetime2(3),
    CONSTRAINT pk_retention_policy PRIMARY KEY (table_name),
    CONSTRAINT ck_retention_policy_p_213e1d1f CHECK (partition_grain IN (N'DAY', N'MONTH', N'NONE')),
    CONSTRAINT ck_retention_policy_enabled CHECK (is_enabled = 0 OR keep_days IS NOT NULL)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Retention and archiving per partitioned table. Destructive retention is disabled by default; periods are undecided (SRS OD-09, Q-05) and left NULL.', N'SCHEMA', N'mdm', N'TABLE', N'retention_policy';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Days kept online. NULL until the utility decides the period (SRS OD-09, Q-05).', N'SCHEMA', N'mdm', N'TABLE', N'retention_policy', N'COLUMN', N'keep_days';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Partitions are archived, and the archive recorded, before any drop.', N'SCHEMA', N'mdm', N'TABLE', N'retention_policy', N'COLUMN', N'archive_before_drop';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Retention runs only when enabled and keep_days is set.', N'SCHEMA', N'mdm', N'TABLE', N'retention_policy', N'COLUMN', N'is_enabled';
GO

CREATE TABLE mdm.partition_archive (
    id bigint IDENTITY(1,1) NOT NULL,
    table_name nvarchar(60) NOT NULL,
    partition_name nvarchar(60) NOT NULL,
    range_from date NOT NULL,
    range_to date NOT NULL,
    status nvarchar(10) DEFAULT N'RUNNING' NOT NULL,
    archive_uri nvarchar(500),
    row_count bigint,
    checksum_sha256 nvarchar(64),
    error_text nvarchar(1000),
    started_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    finished_at_utc datetime2(3),
    started_by nvarchar(64) NOT NULL,
    CONSTRAINT pk_partition_archive PRIMARY KEY (id),
    CONSTRAINT ck_partition_archive_status CHECK (status IN (N'RUNNING', N'WRITTEN', N'VERIFIED', N'FAILED', N'DROPPED', N'RESTORED'))
);
GO

CREATE INDEX ix_partition_archive_tbl ON mdm.partition_archive (table_name, range_from);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Archive records. A partition may be dropped only after a row here reaches VERIFIED for it; a failed archive never leads to deletion.', N'SCHEMA', N'mdm', N'TABLE', N'partition_archive';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'partition_archive', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Where the archive file was written.', N'SCHEMA', N'mdm', N'TABLE', N'partition_archive', N'COLUMN', N'archive_uri';
GO

CREATE TABLE mdm.account (
    id bigint IDENTITY(1,1) NOT NULL,
    account_no nvarchar(20) NOT NULL,
    customer_name nvarchar(200) NOT NULL,
    phone nvarchar(30),
    email nvarchar(200),
    customer_class nvarchar(1) DEFAULT N'R' NOT NULL,
    status nvarchar(10) DEFAULT N'ACTIVE' NOT NULL,
    source nvarchar(10) DEFAULT N'MANUAL' NOT NULL,
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    created_by nvarchar(64),
    updated_at_utc datetime2(3),
    updated_by nvarchar(64),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_account PRIMARY KEY (id),
    CONSTRAINT uq_account_1 UNIQUE (account_no),
    CONSTRAINT ck_account_customer_class CHECK (customer_class IN (N'R', N'C', N'I', N'G')),
    CONSTRAINT ck_account_status CHECK (status IN (N'ACTIVE', N'INACTIVE', N'CLOSED')),
    CONSTRAINT ck_account_source CHECK (source IN (N'MANUAL', N'IMPORT', N'API'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Customer account reference used for billing outputs. Holds personal data.', N'SCHEMA', N'mdm', N'TABLE', N'account';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Customer or business name.', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'customer_name';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'R residential, C commercial, I industrial, G government.', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'customer_class';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was created (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'created_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that created the row.', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'created_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was last changed (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'updated_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that last changed the row.', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'updated_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Optimistic concurrency counter, incremented on every update.', N'SCHEMA', N'mdm', N'TABLE', N'account', N'COLUMN', N'row_version';
GO

CREATE TABLE mdm.service_point (
    id bigint IDENTITY(1,1) NOT NULL,
    sp_no nvarchar(32) NOT NULL,
    service_type nvarchar(1) NOT NULL,
    premise_class nvarchar(1) DEFAULT N'R' NOT NULL,
    district_id bigint NOT NULL,
    address_line nvarchar(300) NOT NULL,
    latitude decimal(9,6),
    longitude decimal(9,6),
    tariff_code nvarchar(20) NOT NULL,
    account_id bigint,
    status nvarchar(16) DEFAULT N'PENDING_INSTALL' NOT NULL,
    source nvarchar(10) DEFAULT N'MANUAL' NOT NULL,
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    created_by nvarchar(64),
    updated_at_utc datetime2(3),
    updated_by nvarchar(64),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_service_point PRIMARY KEY (id),
    CONSTRAINT uq_service_point_1 UNIQUE (sp_no),
    CONSTRAINT ck_service_point_service_type CHECK (service_type IN (N'E', N'W')),
    CONSTRAINT ck_service_point_premise_class CHECK (premise_class IN (N'R', N'C', N'I', N'G')),
    CONSTRAINT ck_service_point_status CHECK (status IN (N'PENDING_INSTALL', N'ACTIVE', N'INACTIVE')),
    CONSTRAINT ck_service_point_source CHECK (source IN (N'MANUAL', N'IMPORT', N'API')),
    CONSTRAINT fk_service_point_district_id FOREIGN KEY (district_id) REFERENCES mdm.district (id),
    CONSTRAINT fk_service_point_tariff_code FOREIGN KEY (tariff_code) REFERENCES mdm.tariff (code),
    CONSTRAINT fk_service_point_account_id FOREIGN KEY (account_id) REFERENCES mdm.account (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Location where electricity or water is supplied.', N'SCHEMA', N'mdm', N'TABLE', N'service_point';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'service_point', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was created (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'service_point', N'COLUMN', N'created_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that created the row.', N'SCHEMA', N'mdm', N'TABLE', N'service_point', N'COLUMN', N'created_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was last changed (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'service_point', N'COLUMN', N'updated_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that last changed the row.', N'SCHEMA', N'mdm', N'TABLE', N'service_point', N'COLUMN', N'updated_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Optimistic concurrency counter, incremented on every update.', N'SCHEMA', N'mdm', N'TABLE', N'service_point', N'COLUMN', N'row_version';
GO

CREATE TABLE mdm.device (
    id bigint IDENTITY(1,1) NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    service_type nvarchar(1) NOT NULL,
    device_config_id bigint NOT NULL,
    manufacturer nvarchar(60) NOT NULL,
    model nvarchar(60) NOT NULL,
    serial_no nvarchar(40) NOT NULL,
    firmware nvarchar(30),
    status nvarchar(10) DEFAULT N'IN_STOCK' NOT NULL,
    source nvarchar(10) DEFAULT N'MANUAL' NOT NULL,
    commissioned_at_utc datetime2(3),
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    created_by nvarchar(64),
    updated_at_utc datetime2(3),
    updated_by nvarchar(64),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_device PRIMARY KEY (id),
    CONSTRAINT uq_device_1 UNIQUE (meter_no),
    CONSTRAINT uq_device_2 UNIQUE (serial_no),
    CONSTRAINT ck_device_service_type CHECK (service_type IN (N'E', N'W')),
    CONSTRAINT ck_device_status CHECK (status IN (N'IN_STOCK', N'INSTALLED', N'REMOVED', N'FAULTY', N'RETIRED')),
    CONSTRAINT ck_device_source CHECK (source IN (N'MANUAL', N'IMPORT', N'API', N'HES')),
    CONSTRAINT fk_device_device_config_id FOREIGN KEY (device_config_id) REFERENCES mdm.device_config (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Electricity or water meter.', N'SCHEMA', N'mdm', N'TABLE', N'device';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'device', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was created (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'device', N'COLUMN', N'created_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that created the row.', N'SCHEMA', N'mdm', N'TABLE', N'device', N'COLUMN', N'created_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was last changed (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'device', N'COLUMN', N'updated_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that last changed the row.', N'SCHEMA', N'mdm', N'TABLE', N'device', N'COLUMN', N'updated_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Optimistic concurrency counter, incremented on every update.', N'SCHEMA', N'mdm', N'TABLE', N'device', N'COLUMN', N'row_version';
GO

CREATE TABLE mdm.measuring_component (
    id bigint IDENTITY(1,1) NOT NULL,
    device_id bigint NOT NULL,
    config_channel_id bigint NOT NULL,
    mc_code nvarchar(50) NOT NULL,
    channel_code nvarchar(16) NOT NULL,
    uom_code nvarchar(10) NOT NULL,
    channel_kind nvarchar(1) NOT NULL,
    interval_minutes smallint,
    dial_max decimal(18,6),
    is_active bit DEFAULT 1 NOT NULL,
    CONSTRAINT pk_measuring_component PRIMARY KEY (id),
    CONSTRAINT uq_measuring_component_1 UNIQUE (mc_code),
    CONSTRAINT uq_measuring_component_2 UNIQUE (device_id, channel_code),
    CONSTRAINT ck_measuring_componen_3febd416 CHECK (channel_kind IN (N'I', N'S')),
    CONSTRAINT fk_measuring_componen_c0dca946 FOREIGN KEY (device_id) REFERENCES mdm.device (id),
    CONSTRAINT fk_measuring_componen_5fb039b3 FOREIGN KEY (config_channel_id) REFERENCES mdm.config_channel (id),
    CONSTRAINT fk_measuring_componen_e1b2c65a FOREIGN KEY (uom_code) REFERENCES mdm.uom (code)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'One measurement channel of one meter, created from its configuration.', N'SCHEMA', N'mdm', N'TABLE', N'measuring_component';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'measuring_component', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Meter number + ''.'' + channel code.', N'SCHEMA', N'mdm', N'TABLE', N'measuring_component', N'COLUMN', N'mc_code';
GO

CREATE TABLE mdm.install_event (
    id bigint IDENTITY(1,1) NOT NULL,
    device_id bigint NOT NULL,
    service_point_id bigint NOT NULL,
    event_type nvarchar(10) DEFAULT N'INSTALL' NOT NULL,
    effective_from_utc datetime2(3) NOT NULL,
    effective_to_utc datetime2(3),
    install_reason nvarchar(200),
    removal_reason nvarchar(200),
    replaced_device_id bigint,
    start_read decimal(18,6),
    end_read decimal(18,6),
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    created_by nvarchar(64),
    updated_at_utc datetime2(3),
    updated_by nvarchar(64),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_install_event PRIMARY KEY (id),
    CONSTRAINT ck_install_event_event_type CHECK (event_type IN (N'INSTALL', N'EXCHANGE')),
    CONSTRAINT ck_install_event_period CHECK (effective_to_utc IS NULL OR effective_to_utc > effective_from_utc),
    CONSTRAINT fk_install_event_device_id FOREIGN KEY (device_id) REFERENCES mdm.device (id),
    CONSTRAINT fk_install_event_serv_bd64e313 FOREIGN KEY (service_point_id) REFERENCES mdm.service_point (id),
    CONSTRAINT fk_install_event_repl_ea3c9e37 FOREIGN KEY (replaced_device_id) REFERENCES mdm.device (id)
);
GO

CREATE INDEX ix_install_event_device ON mdm.install_event (device_id, effective_from_utc);
GO

CREATE INDEX ix_install_event_sp ON mdm.install_event (service_point_id, effective_from_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Installation of a meter at a service point for an effective period; decides which meter serves a service point on any day.', N'SCHEMA', N'mdm', N'TABLE', N'install_event';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Null while installed. Exclusive end.', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'effective_to_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Meter replaced by this one in an exchange.', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'replaced_device_id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was created (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'created_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that created the row.', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'created_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was last changed (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'updated_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that last changed the row.', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'updated_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Optimistic concurrency counter, incremented on every update.', N'SCHEMA', N'mdm', N'TABLE', N'install_event', N'COLUMN', N'row_version';
GO

CREATE TABLE mdm.inbound_message (
    batch_ref nvarchar(64) NOT NULL,
    first_seen_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    hes_batch_id bigint NOT NULL,
    read_date date NOT NULL,
    payload_hash nvarchar(64),
    outcome nvarchar(12) NOT NULL,
    CONSTRAINT pk_inbound_message PRIMARY KEY (batch_ref),
    CONSTRAINT ck_inbound_message_outcome CHECK (outcome IN (N'NEW', N'LATE', N'DUPLICATE', N'CORRECTION', N'REPROCESS'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Registry of message IDs already received; makes ingestion idempotent across partitions.', N'SCHEMA', N'mdm', N'TABLE', N'inbound_message';
GO

CREATE TABLE mdm.imd (
    id bigint IDENTITY(1,1) NOT NULL,
    hes_batch_id bigint NOT NULL,
    read_date date NOT NULL,
    batch_ref nvarchar(64) NOT NULL,
    corr_id nvarchar(40),
    source_system nvarchar(16) NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    channel_code nvarchar(16) NOT NULL,
    device_id bigint,
    mc_id bigint,
    uom_code nvarchar(10) NOT NULL,
    channel_kind nvarchar(1) NOT NULL,
    status nvarchar(10) DEFAULT N'RECEIVED' NOT NULL,
    error_text nvarchar(1000),
    payload_hash nvarchar(64),
    received_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    processed_at_utc datetime2(3),
    rule_set_version int,
    measurement_version smallint,
    reprocess_count smallint DEFAULT 0 NOT NULL,
    CONSTRAINT pk_imd PRIMARY KEY (id, read_date),
    CONSTRAINT ck_imd_channel_kind CHECK (channel_kind IN (N'I', N'S')),
    CONSTRAINT ck_imd_status CHECK (status IN (N'RECEIVED', N'VALID', N'HELD', N'FAILED', N'DUPLICATE'))
) ON ps_mdms_month_date(read_date);
GO

CREATE INDEX ix_imd_batch ON mdm.imd (hes_batch_id);
GO

CREATE INDEX ix_imd_mc ON mdm.imd (mc_id, read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Initial measurement data: one channel-day taken from a read batch, with its processing status. Preserves lineage to the landing message.', N'SCHEMA', N'mdm', N'TABLE', N'imd';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'imd', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Null when the meter is unknown.', N'SCHEMA', N'mdm', N'TABLE', N'imd', N'COLUMN', N'device_id';
GO

CREATE TABLE mdm.measurement_day (
    id bigint IDENTITY(1,1) NOT NULL,
    mc_id bigint NOT NULL,
    read_date date NOT NULL,
    channel_kind nvarchar(1) NOT NULL,
    status nvarchar(10) DEFAULT N'FINAL' NOT NULL,
    version_no smallint DEFAULT 1 NOT NULL,
    imd_id bigint,
    total_value decimal(18,6),
    interval_count smallint DEFAULT 0 NOT NULL,
    missing_count smallint DEFAULT 0 NOT NULL,
    estimated_count smallint DEFAULT 0 NOT NULL,
    edited_count smallint DEFAULT 0 NOT NULL,
    rejected_count smallint DEFAULT 0 NOT NULL,
    est_method nvarchar(10),
    rule_set_version int,
    is_rollover bit DEFAULT 0 NOT NULL,
    finalized_at_utc datetime2(3),
    updated_at_utc datetime2(3),
    updated_by nvarchar(64),
    CONSTRAINT pk_measurement_day PRIMARY KEY (id, read_date),
    CONSTRAINT uq_measurement_day_1 UNIQUE (mc_id, read_date),
    CONSTRAINT ck_measurement_day_ch_7ae4270b CHECK (channel_kind IN (N'I', N'S')),
    CONSTRAINT ck_measurement_day_status CHECK (status IN (N'FINAL', N'PENDING', N'REJECTED')),
    CONSTRAINT ck_measurement_day_est_method CHECK (est_method IN (N'INTERP', N'HIST', N'PROFILE')),
    CONSTRAINT fk_measurement_day_mc_id FOREIGN KEY (mc_id) REFERENCES mdm.measuring_component (id)
) ON ps_mdms_month_date(read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Header of one measuring component for one local day: status, version, totals and quality counts. Doubles as the daily-totals table.', N'SCHEMA', N'mdm', N'TABLE', N'measurement_day';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'measurement_day', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Sum of intervals, or register advance for scalar channels.', N'SCHEMA', N'mdm', N'TABLE', N'measurement_day', N'COLUMN', N'total_value';
GO

CREATE TABLE mdm.interval_value (
    mc_id bigint NOT NULL,
    interval_start_utc datetime2(3) NOT NULL,
    value decimal(14,4),
    quality nvarchar(1) DEFAULT N'V' NOT NULL,
    CONSTRAINT pk_interval_value PRIMARY KEY (mc_id, interval_start_utc),
    CONSTRAINT ck_interval_value_quality CHECK (quality IN (N'V', N'E', N'D', N'R', N'P'))
) ON ps_mdms_day_ts(interval_start_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Final interval values: one row per measuring component per interval. Kept lean: the largest table.', N'SCHEMA', N'mdm', N'TABLE', N'interval_value';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'V validated, E estimated, D edited, R rejected/invalid, P pending.', N'SCHEMA', N'mdm', N'TABLE', N'interval_value', N'COLUMN', N'quality';
GO

CREATE TABLE mdm.interval_change (
    id bigint IDENTITY(1,1) NOT NULL,
    mc_id bigint NOT NULL,
    interval_start_utc datetime2(3) NOT NULL,
    read_date date NOT NULL,
    version_no smallint NOT NULL,
    change_type nvarchar(10) NOT NULL,
    old_value decimal(14,4),
    new_value decimal(14,4),
    old_quality nvarchar(1),
    new_quality nvarchar(1),
    est_method nvarchar(10),
    reason nvarchar(500),
    changed_by nvarchar(64) NOT NULL,
    changed_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    corr_id nvarchar(40),
    CONSTRAINT pk_interval_change PRIMARY KEY (id, interval_start_utc),
    CONSTRAINT ck_interval_change_change_type CHECK (change_type IN (N'ESTIMATE', N'EDIT', N'CORRECTION', N'KEPT_EDIT', N'ACCEPT', N'REJECT')),
    CONSTRAINT ck_interval_change_old_quality CHECK (old_quality IN (N'V', N'E', N'D', N'R', N'P')),
    CONSTRAINT ck_interval_change_new_quality CHECK (new_quality IN (N'V', N'E', N'D', N'R', N'P')),
    CONSTRAINT ck_interval_change_est_method CHECK (est_method IN (N'INTERP', N'HIST', N'PROFILE'))
) ON ps_mdms_month_ts(interval_start_utc);
GO

CREATE INDEX ix_interval_change_mc ON mdm.interval_change (mc_id, read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'History of every change to an interval value (estimate, edit, correction, accept, reject). Keeps the original value; append-only.', N'SCHEMA', N'mdm', N'TABLE', N'interval_change';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'interval_change', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'measurement_day.version_no created by this change.', N'SCHEMA', N'mdm', N'TABLE', N'interval_change', N'COLUMN', N'version_no';
GO

CREATE TABLE mdm.register_value (
    mc_id bigint NOT NULL,
    read_date date NOT NULL,
    read_at_utc datetime2(3) NOT NULL,
    value decimal(18,6),
    quality nvarchar(1) DEFAULT N'V' NOT NULL,
    version_no smallint DEFAULT 1 NOT NULL,
    imd_id bigint,
    is_rollover bit DEFAULT 0 NOT NULL,
    original_value decimal(18,6),
    CONSTRAINT pk_register_value PRIMARY KEY (mc_id, read_date),
    CONSTRAINT ck_register_value_quality CHECK (quality IN (N'V', N'E', N'D', N'R', N'P'))
) ON ps_mdms_month_date(read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Final register readings, one per measuring component per local day.', N'SCHEMA', N'mdm', N'TABLE', N'register_value';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Value as first received, kept when the value is edited.', N'SCHEMA', N'mdm', N'TABLE', N'register_value', N'COLUMN', N'original_value';
GO

CREATE TABLE mdm.app_user (
    id bigint IDENTITY(1,1) NOT NULL,
    username nvarchar(64) NOT NULL,
    display_name nvarchar(120) NOT NULL,
    email nvarchar(200),
    auth_source nvarchar(5) DEFAULT N'LOCAL' NOT NULL,
    external_subject nvarchar(200),
    password_hash nvarchar(200),
    is_active bit DEFAULT 1 NOT NULL,
    locale nvarchar(10) DEFAULT N'en' NOT NULL,
    failed_login_count smallint DEFAULT 0 NOT NULL,
    locked_until_utc datetime2(3),
    last_login_utc datetime2(3),
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    created_by nvarchar(64),
    updated_at_utc datetime2(3),
    updated_by nvarchar(64),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_app_user PRIMARY KEY (id),
    CONSTRAINT uq_app_user_1 UNIQUE (username),
    CONSTRAINT ck_app_user_auth_source CHECK (auth_source IN (N'LOCAL', N'SSO'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Application user. Password hash only for local (JWT) sign-in; SSO users carry the identity provider subject.', N'SCHEMA', N'mdm', N'TABLE', N'app_user';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Subject claim from the identity provider.', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'external_subject';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Password hash; never the password.', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'password_hash';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was created (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'created_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that created the row.', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'created_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was last changed (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'updated_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that last changed the row.', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'updated_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Optimistic concurrency counter, incremented on every update.', N'SCHEMA', N'mdm', N'TABLE', N'app_user', N'COLUMN', N'row_version';
GO

CREATE TABLE mdm.app_role (
    id bigint IDENTITY(1,1) NOT NULL,
    code nvarchar(20) NOT NULL,
    name nvarchar(100) NOT NULL,
    description nvarchar(500),
    is_system bit DEFAULT 0 NOT NULL,
    CONSTRAINT pk_app_role PRIMARY KEY (id),
    CONSTRAINT uq_app_role_1 UNIQUE (code)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Role. The six SRS user classes are system roles; administrators can add more and change grants.', N'SCHEMA', N'mdm', N'TABLE', N'app_role';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'app_role', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'System roles cannot be deleted.', N'SCHEMA', N'mdm', N'TABLE', N'app_role', N'COLUMN', N'is_system';
GO

CREATE TABLE mdm.app_permission (
    code nvarchar(40) NOT NULL,
    description nvarchar(200) NOT NULL,
    category nvarchar(40) NOT NULL,
    CONSTRAINT pk_app_permission PRIMARY KEY (code)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Permission that can be granted to roles. Checked by the backend for every use case.', N'SCHEMA', N'mdm', N'TABLE', N'app_permission';
GO

CREATE TABLE mdm.role_permission (
    role_id bigint NOT NULL,
    permission_code nvarchar(40) NOT NULL,
    origin nvarchar(10) DEFAULT N'ADMIN' NOT NULL,
    CONSTRAINT pk_role_permission PRIMARY KEY (role_id, permission_code),
    CONSTRAINT ck_role_permission_origin CHECK (origin IN (N'PROPOSED', N'CONFIRMED', N'ADMIN')),
    CONSTRAINT fk_role_permission_role_id FOREIGN KEY (role_id) REFERENCES mdm.app_role (id),
    CONSTRAINT fk_role_permission_pe_b9394eff FOREIGN KEY (permission_code) REFERENCES mdm.app_permission (code)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Permissions granted to a role. origin records whether a grant is a seeded proposal or confirmed.', N'SCHEMA', N'mdm', N'TABLE', N'role_permission';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'PROPOSED = seeded, awaiting business confirmation (Q-04); CONFIRMED = agreed; ADMIN = changed by an administrator.', N'SCHEMA', N'mdm', N'TABLE', N'role_permission', N'COLUMN', N'origin';
GO

CREATE TABLE mdm.user_role (
    user_id bigint NOT NULL,
    role_id bigint NOT NULL,
    CONSTRAINT pk_user_role PRIMARY KEY (user_id, role_id),
    CONSTRAINT fk_user_role_user_id FOREIGN KEY (user_id) REFERENCES mdm.app_user (id),
    CONSTRAINT fk_user_role_role_id FOREIGN KEY (role_id) REFERENCES mdm.app_role (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Roles held by a user.', N'SCHEMA', N'mdm', N'TABLE', N'user_role';
GO

CREATE TABLE mdm.refresh_token (
    id bigint IDENTITY(1,1) NOT NULL,
    user_id bigint NOT NULL,
    token_hash nvarchar(64) NOT NULL,
    family_id nvarchar(40) NOT NULL,
    issued_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    expires_at_utc datetime2(3) NOT NULL,
    revoked_at_utc datetime2(3),
    replaced_by_hash nvarchar(64),
    created_ip nvarchar(45),
    CONSTRAINT pk_refresh_token PRIMARY KEY (id),
    CONSTRAINT uq_refresh_token_1 UNIQUE (token_hash),
    CONSTRAINT fk_refresh_token_user_id FOREIGN KEY (user_id) REFERENCES mdm.app_user (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Refresh tokens for local JWT sign-in, stored as SHA-256 hashes and rotated on use.', N'SCHEMA', N'mdm', N'TABLE', N'refresh_token';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'refresh_token', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Rotation family; reuse of a rotated token revokes the family.', N'SCHEMA', N'mdm', N'TABLE', N'refresh_token', N'COLUMN', N'family_id';
GO

CREATE TABLE mdm.vee_rule_set (
    id bigint IDENTITY(1,1) NOT NULL,
    version_no int NOT NULL,
    status nvarchar(10) DEFAULT N'DRAFT' NOT NULL,
    change_reason nvarchar(500),
    created_by nvarchar(64) NOT NULL,
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    activated_at_utc datetime2(3),
    activated_by nvarchar(64),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_vee_rule_set PRIMARY KEY (id),
    CONSTRAINT uq_vee_rule_set_1 UNIQUE (version_no),
    CONSTRAINT ck_vee_rule_set_status CHECK (status IN (N'DRAFT', N'ACTIVE', N'RETIRED'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Versioned VEE rule sets. Exactly one is ACTIVE; stored data keeps the version it was validated with.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule_set';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule_set', N'COLUMN', N'id';
GO

CREATE TABLE mdm.vee_rule (
    id bigint IDENTITY(1,1) NOT NULL,
    rule_set_id bigint NOT NULL,
    rule_code nvarchar(10) NOT NULL,
    name nvarchar(100) NOT NULL,
    description nvarchar(500),
    sequence_no smallint NOT NULL,
    service_type nvarchar(1) DEFAULT N'A' NOT NULL,
    channel_kind nvarchar(1) DEFAULT N'A' NOT NULL,
    severity nvarchar(8) NOT NULL,
    is_enabled bit DEFAULT 1 NOT NULL,
    is_locked bit DEFAULT 0 NOT NULL,
    stops_chain bit DEFAULT 0 NOT NULL,
    params nvarchar(max),
    CONSTRAINT pk_vee_rule PRIMARY KEY (id),
    CONSTRAINT uq_vee_rule_1 UNIQUE (rule_set_id, rule_code),
    CONSTRAINT ck_vee_rule_service_type CHECK (service_type IN (N'A', N'E', N'W')),
    CONSTRAINT ck_vee_rule_channel_kind CHECK (channel_kind IN (N'A', N'I', N'S')),
    CONSTRAINT ck_vee_rule_severity CHECK (severity IN (N'ERROR', N'WARNING')),
    CONSTRAINT ck_vee_rule_params CHECK (params IS NULL OR ISJSON(params) = 1),
    CONSTRAINT fk_vee_rule_rule_set_id FOREIGN KEY (rule_set_id) REFERENCES mdm.vee_rule_set (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'A rule within a rule set: order, scope, severity and JSON parameters.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'A both, E electricity, W water.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule', N'COLUMN', N'service_type';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'A all, I interval, S register.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule', N'COLUMN', N'channel_kind';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Locked rules guard data integrity and cannot be disabled.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule', N'COLUMN', N'is_locked';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the rule fails, later rules are not run for the channel-day.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule', N'COLUMN', N'stops_chain';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Rule parameters.', N'SCHEMA', N'mdm', N'TABLE', N'vee_rule', N'COLUMN', N'params';
GO

CREATE TABLE mdm.vee_exception (
    id bigint IDENTITY(1,1) NOT NULL,
    exception_no nvarchar(20) NOT NULL,
    rule_code nvarchar(10) NOT NULL,
    severity nvarchar(8) NOT NULL,
    status nvarchar(12) DEFAULT N'OPEN' NOT NULL,
    is_blocking bit DEFAULT 0 NOT NULL,
    device_id bigint,
    meter_no nvarchar(32) NOT NULL,
    mc_id bigint,
    service_point_id bigint,
    read_date date NOT NULL,
    imd_id bigint,
    measurement_day_id bigint,
    message nvarchar(500) NOT NULL,
    detail nvarchar(1000),
    assigned_to_user_id bigint,
    rule_set_version int,
    resolved_at_utc datetime2(3),
    resolution_code nvarchar(20),
    resolution_note nvarchar(1000),
    corr_id nvarchar(40),
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    created_by nvarchar(64),
    updated_at_utc datetime2(3),
    updated_by nvarchar(64),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_vee_exception PRIMARY KEY (id),
    CONSTRAINT uq_vee_exception_1 UNIQUE (exception_no),
    CONSTRAINT ck_vee_exception_severity CHECK (severity IN (N'ERROR', N'WARNING')),
    CONSTRAINT ck_vee_exception_status CHECK (status IN (N'OPEN', N'ASSIGNED', N'IN_PROGRESS', N'RESOLVED', N'WAIVED', N'CLOSED')),
    CONSTRAINT ck_vee_exception_reso_4efddf60 CHECK (resolution_code IN (N'ESTIMATED', N'EDITED', N'ACCEPTED', N'REPROCESSED', N'WAIVED', N'NO_ACTION', N'REJECTED', N'REJECTED_AT_SOURCE')),
    CONSTRAINT fk_vee_exception_device_id FOREIGN KEY (device_id) REFERENCES mdm.device (id),
    CONSTRAINT fk_vee_exception_serv_0aed3b12 FOREIGN KEY (service_point_id) REFERENCES mdm.service_point (id),
    CONSTRAINT fk_vee_exception_assi_e052dcd3 FOREIGN KEY (assigned_to_user_id) REFERENCES mdm.app_user (id)
);
GO

CREATE INDEX ix_vee_exception_status ON mdm.vee_exception (status, severity, created_at_utc);
GO

CREATE INDEX ix_vee_exception_mc ON mdm.vee_exception (mc_id, read_date);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Work item raised by a VEE or processing rule. Blocking exceptions hold the measurement day as PENDING.', N'SCHEMA', N'mdm', N'TABLE', N'vee_exception';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'vee_exception', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was created (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'vee_exception', N'COLUMN', N'created_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that created the row.', N'SCHEMA', N'mdm', N'TABLE', N'vee_exception', N'COLUMN', N'created_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'When the row was last changed (UTC).', N'SCHEMA', N'mdm', N'TABLE', N'vee_exception', N'COLUMN', N'updated_at_utc';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'User name that last changed the row.', N'SCHEMA', N'mdm', N'TABLE', N'vee_exception', N'COLUMN', N'updated_by';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Optimistic concurrency counter, incremented on every update.', N'SCHEMA', N'mdm', N'TABLE', N'vee_exception', N'COLUMN', N'row_version';
GO

CREATE TABLE mdm.exception_history (
    id bigint IDENTITY(1,1) NOT NULL,
    exception_id bigint NOT NULL,
    action nvarchar(30) NOT NULL,
    from_status nvarchar(12),
    to_status nvarchar(12),
    note nvarchar(1000),
    user_id bigint,
    username nvarchar(64) NOT NULL,
    at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    CONSTRAINT pk_exception_history PRIMARY KEY (id),
    CONSTRAINT fk_exception_history__6430846e FOREIGN KEY (exception_id) REFERENCES mdm.vee_exception (id)
);
GO

CREATE INDEX ix_exception_history_exc ON mdm.exception_history (exception_id, at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Every action on an exception: create, assign, start, comment, resolve, waive, close. Append-only.', N'SCHEMA', N'mdm', N'TABLE', N'exception_history';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'exception_history', N'COLUMN', N'id';
GO

CREATE TABLE mdm.device_event (
    id bigint IDENTITY(1,1) NOT NULL,
    device_id bigint,
    meter_no nvarchar(32) NOT NULL,
    hes_event_id bigint NOT NULL,
    event_ref nvarchar(64) NOT NULL,
    event_code nvarchar(24) NOT NULL,
    severity nvarchar(8) NOT NULL,
    occurred_at_utc datetime2(3) NOT NULL,
    received_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    details nvarchar(1000),
    status nvarchar(12) DEFAULT N'NEW' NOT NULL,
    acknowledged_by nvarchar(64),
    acknowledged_at_utc datetime2(3),
    ack_note nvarchar(500),
    corr_id nvarchar(40),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_device_event PRIMARY KEY (id),
    CONSTRAINT uq_device_event_1 UNIQUE (event_ref),
    CONSTRAINT ck_device_event_event_code CHECK (event_code IN (N'POWER_OUT', N'POWER_RESTORE', N'TAMPER', N'COVER_OPEN', N'LOW_BATTERY', N'REVERSE_FLOW', N'LEAK', N'MAGNETIC', N'CLOCK_SYNC', N'RELAY_CHANGE')),
    CONSTRAINT ck_device_event_severity CHECK (severity IN (N'INFO', N'WARNING', N'CRITICAL')),
    CONSTRAINT ck_device_event_status CHECK (status IN (N'NEW', N'ACKNOWLEDGED', N'CLOSED')),
    CONSTRAINT fk_device_event_device_id FOREIGN KEY (device_id) REFERENCES mdm.device (id)
);
GO

CREATE INDEX ix_device_event_meter ON mdm.device_event (meter_no, occurred_at_utc);
GO

CREATE INDEX ix_device_event_status ON mdm.device_event (status, severity, occurred_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Meter events taken over from the head-end, for review and acknowledgement.', N'SCHEMA', N'mdm', N'TABLE', N'device_event';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'device_event', N'COLUMN', N'id';
GO

CREATE TABLE mdm.remote_command (
    id bigint IDENTITY(1,1) NOT NULL,
    command_no nvarchar(40) NOT NULL,
    device_id bigint NOT NULL,
    meter_no nvarchar(32) NOT NULL,
    command_type nvarchar(20) NOT NULL,
    reason nvarchar(500) NOT NULL,
    status nvarchar(16) DEFAULT N'PENDING_APPROVAL' NOT NULL,
    requires_approval bit DEFAULT 1 NOT NULL,
    requested_by_user_id bigint NOT NULL,
    requested_by nvarchar(64) NOT NULL,
    requested_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    approved_by_user_id bigint,
    approved_by nvarchar(64),
    approved_at_utc datetime2(3),
    rejected_reason nvarchar(500),
    dispatched_at_utc datetime2(3),
    completed_at_utc datetime2(3),
    result_code nvarchar(20),
    result_text nvarchar(1000),
    expires_at_utc datetime2(3) NOT NULL,
    corr_id nvarchar(40),
    row_version int DEFAULT 0 NOT NULL,
    CONSTRAINT pk_remote_command PRIMARY KEY (id),
    CONSTRAINT uq_remote_command_1 UNIQUE (command_no),
    CONSTRAINT ck_remote_command_command_type CHECK (command_type IN (N'ON_DEMAND_READ', N'DISCONNECT', N'RECONNECT', N'TIME_SYNC')),
    CONSTRAINT ck_remote_command_status CHECK (status IN (N'PENDING_APPROVAL', N'APPROVED', N'REJECTED', N'DISPATCHED', N'EXECUTED', N'FAILED', N'EXPIRED', N'CANCELLED')),
    CONSTRAINT ck_remote_command_four_eyes CHECK (approved_by_user_id IS NULL OR approved_by_user_id <> requested_by_user_id),
    CONSTRAINT fk_remote_command_device_id FOREIGN KEY (device_id) REFERENCES mdm.device (id),
    CONSTRAINT fk_remote_command_req_458d8aa1 FOREIGN KEY (requested_by_user_id) REFERENCES mdm.app_user (id),
    CONSTRAINT fk_remote_command_app_1b865f8b FOREIGN KEY (approved_by_user_id) REFERENCES mdm.app_user (id)
);
GO

CREATE INDEX ix_remote_command_status ON mdm.remote_command (status, requested_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Simulated remote command requested in MDMS. Disconnect and reconnect need a second person to approve (four-eyes rule enforced by CHECK).', N'SCHEMA', N'mdm', N'TABLE', N'remote_command';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'remote_command', N'COLUMN', N'id';
GO

CREATE TABLE mdm.usage_request (
    id bigint IDENTITY(1,1) NOT NULL,
    request_no nvarchar(20) NOT NULL,
    service_point_id bigint,
    service_type nvarchar(1),
    period_start date NOT NULL,
    period_end date NOT NULL,
    auto_queue bit DEFAULT 1 NOT NULL,
    status nvarchar(10) DEFAULT N'NEW' NOT NULL,
    attempt_count smallint DEFAULT 0 NOT NULL,
    picked_by nvarchar(64),
    picked_at_utc datetime2(3),
    requested_by nvarchar(64) NOT NULL,
    requested_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    finished_at_utc datetime2(3),
    txn_count int DEFAULT 0 NOT NULL,
    held_count int DEFAULT 0 NOT NULL,
    error_text nvarchar(1000),
    corr_id nvarchar(40),
    CONSTRAINT pk_usage_request PRIMARY KEY (id),
    CONSTRAINT uq_usage_request_1 UNIQUE (request_no),
    CONSTRAINT ck_usage_request_service_type CHECK (service_type IN (N'E', N'W')),
    CONSTRAINT ck_usage_request_status CHECK (status IN (N'NEW', N'PICKED', N'DONE', N'FAILED')),
    CONSTRAINT ck_usage_request_period CHECK (period_end >= period_start)
);
GO

CREATE INDEX ix_usage_request_claim ON mdm.usage_request (status, requested_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Usage calculation requested through the API and executed by the worker (usage never runs inside the API).', N'SCHEMA', N'mdm', N'TABLE', N'usage_request';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'usage_request', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'One service point, or null for every active service point of the service type.', N'SCHEMA', N'mdm', N'TABLE', N'usage_request', N'COLUMN', N'service_point_id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Queue CALCULATED results to the billing outbox automatically.', N'SCHEMA', N'mdm', N'TABLE', N'usage_request', N'COLUMN', N'auto_queue';
GO

CREATE TABLE mdm.usage_txn (
    id bigint IDENTITY(1,1) NOT NULL,
    txn_no nvarchar(20) NOT NULL,
    service_point_id bigint NOT NULL,
    account_id bigint,
    service_type nvarchar(1) NOT NULL,
    period_start date NOT NULL,
    period_end date NOT NULL,
    status nvarchar(16) DEFAULT N'CALCULATED' NOT NULL,
    idempotency_key nvarchar(120) NOT NULL,
    version_no smallint DEFAULT 1 NOT NULL,
    tou_schedule_id bigint,
    allow_estimated bit DEFAULT 1 NOT NULL,
    estimated_count int DEFAULT 0 NOT NULL,
    edited_count int DEFAULT 0 NOT NULL,
    missing_count int DEFAULT 0 NOT NULL,
    issue_count int DEFAULT 0 NOT NULL,
    calculated_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    calculated_by nvarchar(64) NOT NULL,
    superseded_by_id bigint,
    corr_id nvarchar(40),
    CONSTRAINT pk_usage_txn PRIMARY KEY (id),
    CONSTRAINT uq_usage_txn_1 UNIQUE (txn_no),
    CONSTRAINT uq_usage_txn_2 UNIQUE (idempotency_key),
    CONSTRAINT ck_usage_txn_service_type CHECK (service_type IN (N'E', N'W')),
    CONSTRAINT ck_usage_txn_status CHECK (status IN (N'CALCULATED', N'HELD', N'QUEUED', N'DELIVERED', N'FAILED', N'SUPERSEDED', N'BLOCKED')),
    CONSTRAINT ck_usage_txn_period CHECK (period_end >= period_start),
    CONSTRAINT fk_usage_txn_service_point_id FOREIGN KEY (service_point_id) REFERENCES mdm.service_point (id),
    CONSTRAINT fk_usage_txn_account_id FOREIGN KEY (account_id) REFERENCES mdm.account (id),
    CONSTRAINT fk_usage_txn_tou_schedule_id FOREIGN KEY (tou_schedule_id) REFERENCES mdm.tou_schedule (id)
);
GO

CREATE INDEX ix_usage_txn_sp ON mdm.usage_txn (service_point_id, period_start);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Usage calculation for one service point and period. A recalculation creates a new version and supersedes the previous one.', N'SCHEMA', N'mdm', N'TABLE', N'usage_txn';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'usage_txn', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Inclusive last local day.', N'SCHEMA', N'mdm', N'TABLE', N'usage_txn', N'COLUMN', N'period_end';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'HELD = not eligible for billing; reasons in usage_issue. BLOCKED = the same period was already delivered (billing.redeliver_corrections = false).', N'SCHEMA', N'mdm', N'TABLE', N'usage_txn', N'COLUMN', N'status';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'service point | period start | period end | version; sent to billing.', N'SCHEMA', N'mdm', N'TABLE', N'usage_txn', N'COLUMN', N'idempotency_key';
GO

CREATE TABLE mdm.usage_determinant (
    id bigint IDENTITY(1,1) NOT NULL,
    usage_txn_id bigint NOT NULL,
    determinant_code nvarchar(20) NOT NULL,
    uom_code nvarchar(10),
    quantity decimal(18,6),
    tou_period_code nvarchar(20),
    sort_no smallint DEFAULT 0 NOT NULL,
    CONSTRAINT pk_usage_determinant PRIMARY KEY (id),
    CONSTRAINT fk_usage_determinant__c5db594b FOREIGN KEY (usage_txn_id) REFERENCES mdm.usage_txn (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Calculated quantities of a usage transaction (total, per TOU period, max demand, reactive, power factor, volume).', N'SCHEMA', N'mdm', N'TABLE', N'usage_determinant';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'usage_determinant', N'COLUMN', N'id';
GO

CREATE TABLE mdm.usage_issue (
    id bigint IDENTITY(1,1) NOT NULL,
    usage_txn_id bigint NOT NULL,
    issue_date date,
    issue_code nvarchar(20) NOT NULL,
    message nvarchar(300) NOT NULL,
    CONSTRAINT pk_usage_issue PRIMARY KEY (id),
    CONSTRAINT ck_usage_issue_issue_code CHECK (issue_code IN (N'MISSING', N'PENDING', N'ESTIMATED', N'NO_METER', N'NO_DATA', N'DELIVERED')),
    CONSTRAINT fk_usage_issue_usage_txn_id FOREIGN KEY (usage_txn_id) REFERENCES mdm.usage_txn (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Reasons a usage transaction is held, one per day or condition.', N'SCHEMA', N'mdm', N'TABLE', N'usage_issue';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'usage_issue', N'COLUMN', N'id';
GO

CREATE TABLE mdm.usage_txn_device (
    id bigint IDENTITY(1,1) NOT NULL,
    usage_txn_id bigint NOT NULL,
    device_id bigint NOT NULL,
    from_date date NOT NULL,
    to_date date NOT NULL,
    CONSTRAINT pk_usage_txn_device PRIMARY KEY (id),
    CONSTRAINT fk_usage_txn_device_u_0dd12c3f FOREIGN KEY (usage_txn_id) REFERENCES mdm.usage_txn (id),
    CONSTRAINT fk_usage_txn_device_device_id FOREIGN KEY (device_id) REFERENCES mdm.device (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Meters used in a usage period, including meters exchanged during it.', N'SCHEMA', N'mdm', N'TABLE', N'usage_txn_device';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'usage_txn_device', N'COLUMN', N'id';
GO

CREATE TABLE mdm.billing_outbox (
    id bigint IDENTITY(1,1) NOT NULL,
    usage_txn_id bigint NOT NULL,
    idempotency_key nvarchar(120) NOT NULL,
    payload nvarchar(max) NOT NULL,
    status nvarchar(10) DEFAULT N'PENDING' NOT NULL,
    attempt_count smallint DEFAULT 0 NOT NULL,
    next_attempt_utc datetime2(3),
    picked_by nvarchar(64),
    picked_at_utc datetime2(3),
    last_error nvarchar(1000),
    ack_ref nvarchar(60),
    corr_id nvarchar(40),
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    sent_at_utc datetime2(3),
    acked_at_utc datetime2(3),
    CONSTRAINT pk_billing_outbox PRIMARY KEY (id),
    CONSTRAINT uq_billing_outbox_1 UNIQUE (idempotency_key),
    CONSTRAINT ck_billing_outbox_status CHECK (status IN (N'PENDING', N'SENDING', N'ACKED', N'FAILED', N'DEAD', N'CANCELLED')),
    CONSTRAINT ck_billing_outbox_payload CHECK (payload IS NULL OR ISJSON(payload) = 1),
    CONSTRAINT fk_billing_outbox_usage_txn_id FOREIGN KEY (usage_txn_id) REFERENCES mdm.usage_txn (id)
);
GO

CREATE INDEX ix_billing_outbox_claim ON mdm.billing_outbox (status, next_attempt_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Determinants waiting for delivery to billing. The worker claims PENDING rows whose next attempt is due and posts them with the idempotency key.', N'SCHEMA', N'mdm', N'TABLE', N'billing_outbox';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'billing_outbox', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Receipt from billing.', N'SCHEMA', N'mdm', N'TABLE', N'billing_outbox', N'COLUMN', N'ack_ref';
GO

CREATE TABLE mdm.interface_message (
    id bigint IDENTITY(1,1) NOT NULL,
    interface_code nvarchar(10) NOT NULL,
    message_ref nvarchar(64),
    corr_id nvarchar(40),
    direction nvarchar(1) NOT NULL,
    outcome nvarchar(12) NOT NULL,
    entity_type nvarchar(30),
    entity_ref nvarchar(64),
    error_text nvarchar(1000),
    actor nvarchar(64),
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    CONSTRAINT pk_interface_message PRIMARY KEY (id, created_at_utc),
    CONSTRAINT ck_interface_message_direction CHECK (direction IN (N'I', N'O')),
    CONSTRAINT ck_interface_message_outcome CHECK (outcome IN (N'ACCEPTED', N'HELD', N'REJECTED', N'DUPLICATE', N'SENT', N'DELIVERED', N'FAILED', N'DEAD', N'INFO'))
) ON ps_mdms_month_ts(created_at_utc);
GO

CREATE INDEX ix_interface_message_corr ON mdm.interface_message (corr_id);
GO

CREATE INDEX ix_interface_message_ref ON mdm.interface_message (interface_code, message_ref);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Log of every interface message with correlation ID and outcome.', N'SCHEMA', N'mdm', N'TABLE', N'interface_message';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'interface_message', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'I inbound, O outbound.', N'SCHEMA', N'mdm', N'TABLE', N'interface_message', N'COLUMN', N'direction';
GO

CREATE TABLE mdm.import_job (
    id bigint IDENTITY(1,1) NOT NULL,
    job_no nvarchar(20) NOT NULL,
    import_type nvarchar(16) NOT NULL,
    file_format nvarchar(4) NOT NULL,
    file_name nvarchar(260) NOT NULL,
    status nvarchar(10) DEFAULT N'QUEUED' NOT NULL,
    total_rows int DEFAULT 0 NOT NULL,
    ok_rows int DEFAULT 0 NOT NULL,
    created_rows int DEFAULT 0 NOT NULL,
    updated_rows int DEFAULT 0 NOT NULL,
    unchanged_rows int DEFAULT 0 NOT NULL,
    failed_rows int DEFAULT 0 NOT NULL,
    created_by nvarchar(64) NOT NULL,
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    finished_at_utc datetime2(3),
    corr_id nvarchar(40),
    CONSTRAINT pk_import_job PRIMARY KEY (id),
    CONSTRAINT uq_import_job_1 UNIQUE (job_no),
    CONSTRAINT ck_import_job_import_type CHECK (import_type IN (N'ACCOUNT', N'SERVICE_POINT', N'DEVICE', N'INSTALL')),
    CONSTRAINT ck_import_job_file_format CHECK (file_format IN (N'CSV', N'XLSX')),
    CONSTRAINT ck_import_job_status CHECK (status IN (N'QUEUED', N'RUNNING', N'DONE', N'PARTIAL', N'FAILED'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Master-data import from CSV or XLSX.', N'SCHEMA', N'mdm', N'TABLE', N'import_job';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'import_job', N'COLUMN', N'id';
GO

CREATE TABLE mdm.import_error (
    id bigint IDENTITY(1,1) NOT NULL,
    import_job_id bigint NOT NULL,
    row_no int NOT NULL,
    field_name nvarchar(60),
    message nvarchar(500) NOT NULL,
    CONSTRAINT pk_import_error PRIMARY KEY (id),
    CONSTRAINT fk_import_error_import_job_id FOREIGN KEY (import_job_id) REFERENCES mdm.import_job (id)
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Row-level errors of an import job.', N'SCHEMA', N'mdm', N'TABLE', N'import_error';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'import_error', N'COLUMN', N'id';
GO

CREATE TABLE mdm.migration_batch (
    id bigint IDENTITY(1,1) NOT NULL,
    batch_no nvarchar(20) NOT NULL,
    source_name nvarchar(100) NOT NULL,
    period_from date NOT NULL,
    period_to date NOT NULL,
    status nvarchar(10) DEFAULT N'QUEUED' NOT NULL,
    rows_loaded bigint DEFAULT 0 NOT NULL,
    rows_rejected bigint DEFAULT 0 NOT NULL,
    recon_status nvarchar(12) DEFAULT N'PENDING' NOT NULL,
    recon_note nvarchar(2000),
    created_by nvarchar(64) NOT NULL,
    created_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    finished_at_utc datetime2(3),
    CONSTRAINT pk_migration_batch PRIMARY KEY (id),
    CONSTRAINT uq_migration_batch_1 UNIQUE (batch_no),
    CONSTRAINT ck_migration_batch_status CHECK (status IN (N'QUEUED', N'RUNNING', N'DONE', N'FAILED')),
    CONSTRAINT ck_migration_batch_re_9e281809 CHECK (recon_status IN (N'PENDING', N'MATCHED', N'MISMATCH'))
);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Historical data loads from a legacy system, with reconciliation results (SRS OD-11, scope Q-12).', N'SCHEMA', N'mdm', N'TABLE', N'migration_batch';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'migration_batch', N'COLUMN', N'id';
GO

CREATE TABLE mdm.job_run (
    id bigint IDENTITY(1,1) NOT NULL,
    job_name nvarchar(60) NOT NULL,
    worker_id nvarchar(64),
    started_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    finished_at_utc datetime2(3),
    status nvarchar(10) DEFAULT N'RUNNING' NOT NULL,
    items_processed bigint DEFAULT 0 NOT NULL,
    error_text nvarchar(2000),
    CONSTRAINT pk_job_run PRIMARY KEY (id),
    CONSTRAINT ck_job_run_status CHECK (status IN (N'RUNNING', N'OK', N'FAILED'))
);
GO

CREATE INDEX ix_job_run_job ON mdm.job_run (job_name, started_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Runs of background jobs (ingestion loops, partition maintenance, archive, billing delivery).', N'SCHEMA', N'mdm', N'TABLE', N'job_run';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'job_run', N'COLUMN', N'id';
GO

CREATE TABLE mdm.audit_log (
    id bigint IDENTITY(1,1) NOT NULL,
    occurred_at_utc datetime2(3) DEFAULT SYSUTCDATETIME() NOT NULL,
    user_id bigint,
    username nvarchar(64) NOT NULL,
    role_codes nvarchar(200),
    action nvarchar(60) NOT NULL,
    entity_type nvarchar(40) NOT NULL,
    entity_id nvarchar(64),
    before_data nvarchar(max),
    after_data nvarchar(max),
    note nvarchar(1000),
    client_ip nvarchar(45),
    corr_id nvarchar(40),
    chain_id nvarchar(40) NOT NULL,
    chain_seq bigint NOT NULL,
    prev_hash nvarchar(64),
    row_hash nvarchar(64) NOT NULL,
    CONSTRAINT pk_audit_log PRIMARY KEY (id, occurred_at_utc),
    CONSTRAINT uq_audit_log_1 UNIQUE (chain_id, chain_seq, occurred_at_utc),
    CONSTRAINT ck_audit_log_before_data CHECK (before_data IS NULL OR ISJSON(before_data) = 1),
    CONSTRAINT ck_audit_log_after_data CHECK (after_data IS NULL OR ISJSON(after_data) = 1)
) ON ps_mdms_month_ts(occurred_at_utc);
GO

CREATE INDEX ix_audit_log_entity ON mdm.audit_log (entity_type, entity_id);
GO

CREATE INDEX ix_audit_log_user ON mdm.audit_log (username, occurred_at_utc);
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Append-only audit trail of data-changing and security actions. Each row carries a SHA-256 hash chained to the previous row of its chain; the application may only insert.', N'SCHEMA', N'mdm', N'TABLE', N'audit_log';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Surrogate key.', N'SCHEMA', N'mdm', N'TABLE', N'audit_log', N'COLUMN', N'id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Hash chain of the writing process; parallel writers never fork a chain.', N'SCHEMA', N'mdm', N'TABLE', N'audit_log', N'COLUMN', N'chain_id';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'Position in the chain, from 1.', N'SCHEMA', N'mdm', N'TABLE', N'audit_log', N'COLUMN', N'chain_seq';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'row_hash of the previous row in the chain; null for the first.', N'SCHEMA', N'mdm', N'TABLE', N'audit_log', N'COLUMN', N'prev_hash';
GO

EXEC sys.sp_addextendedproperty N'MS_Description', N'SHA-256 over the row content and prev_hash.', N'SCHEMA', N'mdm', N'TABLE', N'audit_log', N'COLUMN', N'row_hash';
GO
