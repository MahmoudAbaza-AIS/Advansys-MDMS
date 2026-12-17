<!-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand. -->
# Data dictionary

Model version `0.2.0-m1b` — **PARTIAL (M1 increment A)**. 55 tables in schemas `hes` and `mdm`.
PK primary key, FK enforced foreign key, ref logical reference (not enforced, high-volume or partitioned), PII personal data (masked for reporting), SECRET never exposed to reporting.

## Operations

### mdm.schema_version

Installed model versions. Written by the setup identity only; the application reads it at start-up.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| version_no | int | no |  | PK | Sequential installation number. |
| model_version | text(40) | no |  |  | Logical model version (MdmsModel.Version). |
| provider | text(12) | no |  |  | Database provider the scripts were generated for. |
| script_hash | text(64) | no |  |  | SHA-256 of the applied script set, to detect hand-edited scripts. |
| applied_at_utc | timestamp UTC | no | now (UTC) |  |  |
| applied_by | text(64) | no |  |  | Database login that ran the installation. |

## HES landing area

### hes.meter

Meter fleet as known by the head-end system (simulated): communication address, relay state, last contact.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| meter_no | text(32) | no |  |  | Meter number; matches mdm.device.meter_no. |
| serial_no | text(40) | no |  |  | Manufacturer serial number. |
| service_type | code(1) | no |  |  | E = electricity, W = water. Values: E, W. |
| manufacturer | text(60) | no |  |  |  |
| model | text(60) | no |  |  |  |
| firmware | text(30) | yes |  |  |  |
| comm_address | text(64) | yes |  |  | Network address of the meter or its communication module. |
| comm_status | code(10) | no | ONLINE |  | Values: ONLINE, OFFLINE. |
| relay_state | code(12) | no | CONNECTED |  | Supply relay state, changed by simulated remote commands. Values: CONNECTED, DISCONNECTED, NONE. |
| last_contact_utc | timestamp UTC | yes |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  |  |

Unique: (meter_no)

Unique: (serial_no)

### hes.read_batch

One inbound message: one meter, one measurement day, one or more channels. The worker claims rows with status NEW.

Partitioned by `read_date`, one partition per month.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| batch_ref | text(64) | no |  |  | Message ID from the source. Repeats are accepted here; MDMS detects duplicates. |
| source_system | code(16) | no | HES_SIM |  | Values: HES_SIM, HES, UPLOAD, MANUAL, API, MIGRATION. |
| meter_no | text(32) | no |  |  |  |
| read_date | date | no |  | PK | Local business date the readings belong to (partition key). |
| sent_at_utc | timestamp UTC | yes |  |  | Time the source sent the message. |
| received_at_utc | timestamp UTC | no | now (UTC) |  |  |
| channel_count | smallint | no | 0 |  |  |
| payload_hash | text(64) | yes |  |  | SHA-256 of the normalised payload, for duplicate-content detection. |
| is_late | bool | no | false |  | True when received after the normal collection window. |
| is_resend | bool | no | false |  | True when the source flags the message as a resend or correction. |
| status | code(10) | no | NEW |  | Processing status. Values: NEW, PICKED, PROCESSED, REJECTED, DUPLICATE, ERROR. |
| attempt_count | smallint | no | 0 |  | Claims so far; rows over the limit go to ERROR. |
| picked_by | text(64) | yes |  |  | Worker instance that claimed the row. |
| picked_at_utc | timestamp UTC | yes |  |  | Claim time; claims older than the stale limit are released. |
| processed_at_utc | timestamp UTC | yes |  |  |  |
| error_text | text(1000) | yes |  |  |  |
| corr_id | text(40) | no |  |  | Unique per delivered message; carried through IMD, measurements and logs. |

### hes.interval_read

Raw interval values of a read batch, exactly as received.

Partitioned by `read_date`, one partition per day.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| batch_id | bigint | no |  | PK, ref hes.read_batch |  |
| read_date | date | no |  | PK | Partition key, equal to the batch read_date. |
| channel_code | text(16) | no |  | PK |  |
| uom_code | text(10) | no |  |  |  |
| seq_no | smallint | no |  | PK | Interval number within the local day, from 1. |
| interval_start_utc | timestamp UTC | no |  |  |  |
| interval_minutes | smallint | no |  |  |  |
| value | decimal(14,4) | yes |  |  | Null when the source sent no value. |
| status_flags | int | no | 0 |  | Head-end quality bits (power fail, clock adjusted, meter estimated). |

### hes.register_read

Raw register (cumulative) readings of a read batch.

Partitioned by `read_date`, one partition per month.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| batch_id | bigint | no |  | PK, ref hes.read_batch |  |
| read_date | date | no |  | PK |  |
| channel_code | text(16) | no |  | PK |  |
| uom_code | text(10) | no |  |  |  |
| read_at_utc | timestamp UTC | no |  |  |  |
| value | decimal(18,6) | yes |  |  |  |
| status_flags | int | no | 0 |  |  |

### hes.device_event

Events reported by meters (outage, restore, tamper, leak, ...). The worker claims rows with status NEW.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| event_ref | text(64) | no |  |  | Event ID from the source; unique. |
| meter_no | text(32) | no |  |  |  |
| event_code | code(24) | no |  |  | Values: POWER_OUT, POWER_RESTORE, TAMPER, COVER_OPEN, LOW_BATTERY, REVERSE_FLOW, LEAK, MAGNETIC, CLOCK_SYNC, RELAY_CHANGE. |
| severity | code(8) | no | INFO |  | Values: INFO, WARNING, CRITICAL. |
| occurred_at_utc | timestamp UTC | no |  |  |  |
| received_at_utc | timestamp UTC | no | now (UTC) |  |  |
| details | text(1000) | yes |  |  |  |
| status | code(10) | no | NEW |  | Values: NEW, PICKED, PROCESSED, REJECTED, DUPLICATE, ERROR. |
| attempt_count | smallint | no | 0 |  |  |
| picked_by | text(64) | yes |  |  |  |
| picked_at_utc | timestamp UTC | yes |  |  |  |
| processed_at_utc | timestamp UTC | yes |  |  |  |
| error_text | text(1000) | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |

Unique: (event_ref)

### hes.commissioning

New meters announced by the head-end before MDMS knows them. The worker creates them as devices in stock (source HES).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| meter_no | text(32) | no |  |  |  |
| serial_no | text(40) | no |  |  |  |
| service_type | code(1) | no |  |  | Values: E, W. |
| device_config_code | text(20) | yes |  |  | Configuration code; defaulted from the service type when absent. |
| manufacturer | text(60) | no |  |  |  |
| model | text(60) | no |  |  |  |
| firmware | text(30) | yes |  |  |  |
| comm_address | text(64) | yes |  |  |  |
| commissioned_at_utc | timestamp UTC | no |  |  |  |
| received_at_utc | timestamp UTC | no | now (UTC) |  |  |
| status | code(10) | no | NEW |  | Values: NEW, PICKED, PROCESSED, REJECTED, DUPLICATE, ERROR. |
| attempt_count | smallint | no | 0 |  |  |
| picked_by | text(64) | yes |  |  |  |
| picked_at_utc | timestamp UTC | yes |  |  |  |
| processed_at_utc | timestamp UTC | yes |  |  |  |
| error_text | text(1000) | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |

### hes.command_request

Approved simulated remote commands written by MDMS for the head-end (simulator) to execute. Never sent to real devices.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| command_ref | text(40) | no |  |  | Equals mdm.remote_command.command_no. |
| mdm_command_id | bigint | no |  | ref mdm.remote_command |  |
| meter_no | text(32) | no |  |  |  |
| command_type | code(20) | no |  |  | Values: ON_DEMAND_READ, DISCONNECT, RECONNECT, TIME_SYNC. |
| requested_at_utc | timestamp UTC | no | now (UTC) |  |  |
| expires_at_utc | timestamp UTC | yes |  |  |  |
| status | code(10) | no | NEW |  | Values: NEW, PICKED, EXECUTED, FAILED, EXPIRED. |
| picked_by | text(64) | yes |  |  |  |
| picked_at_utc | timestamp UTC | yes |  |  |  |
| executed_at_utc | timestamp UTC | yes |  |  |  |
| result_code | text(20) | yes |  |  |  |
| result_text | text(1000) | yes |  |  |  |
| result_batch_ref | text(64) | yes |  |  | Read batch produced by an on-demand read. |
| result_taken | bool | no | false |  | True once MDMS has copied the result to mdm.remote_command. |
| corr_id | text(40) | yes |  |  |  |

Unique: (command_ref)

### hes.sim_run

Runs of the HES simulator (feed, back-fill, scenarios), for traceability of generated test data.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| run_type | code(10) | no |  |  | Values: FEED, BACKFILL, SCENARIO, COMMISSION, MIGRATION. |
| scenario | text(40) | yes |  |  |  |
| started_at_utc | timestamp UTC | no | now (UTC) |  |  |
| stopped_at_utc | timestamp UTC | yes |  |  |  |
| meter_count | int | no |  |  |  |
| seed | int | no |  |  |  |
| defect_pct | decimal(5,2) | no |  |  |  |
| defect_types | text(300) | yes |  |  |  |
| messages_sent | bigint | no | 0 |  |  |
| started_by | text(64) | yes |  |  |  |

## Reference and configuration

### mdm.uom

Units of measure.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| code | text(10) | no |  | PK |  |
| name | text(60) | no |  |  |  |
| dimension | code(12) | no |  |  | Values: ENERGY, REACTIVE, POWER, VOLUME, FLOW, OTHER. |
| decimals | smallint | no | 3 |  |  |

Seed rows: 6.

### mdm.district

Districts used to group service points. Utility-specific; not seeded.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| code | text(20) | no |  |  |  |
| name | text(80) | no |  |  |  |
| governorate | text(80) | no |  |  |  |
| is_active | bool | no | true |  |  |

Unique: (code)

### mdm.tariff

Tariff codes passed to billing. Rates are owned by billing, not MDMS. Utility-specific; not seeded.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| code | text(20) | no |  | PK |  |
| name | text(100) | no |  |  |  |
| service_type | code(1) | no |  |  | Values: E, W. |
| is_active | bool | no | true |  |  |

### mdm.device_config

Meter configurations: which measuring channels a meter type carries.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| code | text(20) | no |  |  |  |
| name | text(100) | no |  |  |  |
| service_type | code(1) | no |  |  | Values: E, W. |
| is_active | bool | no | true |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  |  |

Unique: (code)

Seed rows: 3.

### mdm.config_channel

Channel definitions of a configuration.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| device_config_id | bigint | no |  | FK mdm.device_config |  |
| channel_code | text(16) | no |  |  |  |
| measurement_type | text(60) | no |  |  |  |
| uom_code | text(10) | no |  | FK mdm.uom |  |
| channel_kind | code(1) | no |  |  | I = interval, S = scalar register. Values: I, S. |
| interval_minutes | smallint | yes |  |  | 5, 15, 30 or 60 for interval channels. |
| dial_max | decimal(18,6) | yes |  |  | Register maximum before rollover. |
| sort_no | smallint | no | 0 |  |  |

Unique: (device_config_id, channel_code)

Rule `ck_config_channel_interval`: `(channel_kind = 'I' AND interval_minutes IN (5, 15, 30, 60)) OR (channel_kind = 'S' AND interval_minutes IS NULL)`

Seed rows: 8.

### mdm.tou_schedule

Time-of-use schedules that split consumption into billing periods. Utility-specific; one PROPOSED example is seeded.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| code | text(20) | no |  |  |  |
| name | text(100) | no |  |  |  |
| service_type | code(1) | no |  |  | Values: E, W. |
| is_active | bool | no | true |  |  |

Unique: (code)

Seed rows: 1.

### mdm.tou_period

Periods of a time-of-use schedule, in local minutes from midnight.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| tou_schedule_id | bigint | no |  | FK mdm.tou_schedule |  |
| period_code | text(20) | no |  |  |  |
| name | text(60) | no |  |  |  |
| start_minute | smallint | no |  |  |  |
| end_minute | smallint | no |  |  |  |
| day_mask | smallint | no | 127 |  | Weekday bitmask, Sunday = 1 ... Saturday = 64. |

Unique: (tou_schedule_id, period_code, start_minute)

Rule `ck_tou_period_minutes`: `start_minute >= 0 AND end_minute <= 1440 AND start_minute < end_minute`

Seed rows: 3.

### mdm.interface_def

Interface inventory IF-01 to IF-05 (names from Arch §3.1; protocols per this build).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| code | text(10) | no |  | PK |  |
| name | text(100) | no |  |  |  |
| direction | code(8) | no |  |  | Values: INBOUND, OUTBOUND, TWO_WAY. |
| source_name | text(100) | no |  |  |  |
| target_name | text(100) | no |  |  |  |
| protocol | text(60) | no |  |  |  |
| is_active | bool | no | true |  |  |

Seed rows: 5.

### mdm.app_setting

Settings that administrators change at run time (deployment settings stay in configuration files).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| setting_key | text(100) | no |  | PK |  |
| setting_value | text(2000) | no |  |  |  |
| value_type | code(10) | no | STRING |  | Values: STRING, INT, DECIMAL, BOOL, JSON. |
| description | text(500) | yes |  |  |  |
| updated_by | text(64) | yes |  |  |  |
| updated_at_utc | timestamp UTC | yes |  |  |  |

Seed rows: 9.

### mdm.retention_policy

Retention and archiving per partitioned table. Destructive retention is disabled by default; periods are undecided (SRS OD-09, Q-05) and left NULL.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| table_name | text(60) | no |  | PK |  |
| keep_days | int | yes |  |  | Days kept online. NULL until the utility decides the period (SRS OD-09, Q-05). |
| partition_grain | code(5) | no |  |  | Values: DAY, MONTH, NONE. |
| archive_before_drop | bool | no | true |  | Partitions are archived, and the archive recorded, before any drop. |
| is_enabled | bool | no | false |  | Retention runs only when enabled and keep_days is set. |
| updated_by | text(64) | yes |  |  |  |
| updated_at_utc | timestamp UTC | yes |  |  |  |

Rule `ck_retention_policy_enabled`: `is_enabled = {false} OR keep_days IS NOT NULL`

Seed rows: 10.

### mdm.partition_archive

Archive records. A partition may be dropped only after a row here reaches VERIFIED for it; a failed archive never leads to deletion.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| table_name | text(60) | no |  |  |  |
| partition_name | text(60) | no |  |  |  |
| range_from | date | no |  |  |  |
| range_to | date | no |  |  |  |
| status | code(10) | no | RUNNING |  | Values: RUNNING, WRITTEN, VERIFIED, FAILED, DROPPED, RESTORED. |
| archive_uri | text(500) | yes |  |  | Where the archive file was written. |
| row_count | bigint | yes |  |  |  |
| checksum_sha256 | text(64) | yes |  |  |  |
| error_text | text(1000) | yes |  |  |  |
| started_at_utc | timestamp UTC | no | now (UTC) |  |  |
| finished_at_utc | timestamp UTC | yes |  |  |  |
| started_by | text(64) | no |  |  |  |

## Master data

### mdm.account

Customer account reference used for billing outputs. Holds personal data.

Reporting access: Masked (view `mdm.v_account`).

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| account_no | text(20) | no |  |  |  |
| customer_name | text(200) | no |  | PII | Customer or business name. |
| phone | text(30) | yes |  | PII |  |
| email | text(200) | yes |  | PII |  |
| customer_class | code(1) | no | R |  | R residential, C commercial, I industrial, G government. Values: R, C, I, G. |
| status | code(10) | no | ACTIVE |  | Values: ACTIVE, INACTIVE, CLOSED. |
| source | code(10) | no | MANUAL |  | Values: MANUAL, IMPORT, API. |
| created_at_utc | timestamp UTC | no | now (UTC) |  | When the row was created (UTC). |
| created_by | text(64) | yes |  |  | User name that created the row. |
| updated_at_utc | timestamp UTC | yes |  |  | When the row was last changed (UTC). |
| updated_by | text(64) | yes |  |  | User name that last changed the row. |
| row_version | int | no | 0 |  | Optimistic concurrency counter, incremented on every update. |

Unique: (account_no)

### mdm.service_point

Location where electricity or water is supplied.

Reporting access: Masked (view `mdm.v_service_point`).

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| sp_no | text(32) | no |  |  |  |
| service_type | code(1) | no |  |  | Values: E, W. |
| premise_class | code(1) | no | R |  | Values: R, C, I, G. |
| district_id | bigint | no |  | FK mdm.district |  |
| address_line | text(300) | no |  | PII |  |
| latitude | decimal(9,6) | yes |  | PII |  |
| longitude | decimal(9,6) | yes |  | PII |  |
| tariff_code | text(20) | no |  | FK mdm.tariff |  |
| account_id | bigint | yes |  | FK mdm.account |  |
| status | code(16) | no | PENDING_INSTALL |  | Values: PENDING_INSTALL, ACTIVE, INACTIVE. |
| source | code(10) | no | MANUAL |  | Values: MANUAL, IMPORT, API. |
| created_at_utc | timestamp UTC | no | now (UTC) |  | When the row was created (UTC). |
| created_by | text(64) | yes |  |  | User name that created the row. |
| updated_at_utc | timestamp UTC | yes |  |  | When the row was last changed (UTC). |
| updated_by | text(64) | yes |  |  | User name that last changed the row. |
| row_version | int | no | 0 |  | Optimistic concurrency counter, incremented on every update. |

Unique: (sp_no)

### mdm.device

Electricity or water meter.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| meter_no | text(32) | no |  |  |  |
| service_type | code(1) | no |  |  | Values: E, W. |
| device_config_id | bigint | no |  | FK mdm.device_config |  |
| manufacturer | text(60) | no |  |  |  |
| model | text(60) | no |  |  |  |
| serial_no | text(40) | no |  |  |  |
| firmware | text(30) | yes |  |  |  |
| status | code(10) | no | IN_STOCK |  | Values: IN_STOCK, INSTALLED, REMOVED, FAULTY, RETIRED. |
| source | code(10) | no | MANUAL |  | Values: MANUAL, IMPORT, API, HES. |
| commissioned_at_utc | timestamp UTC | yes |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  | When the row was created (UTC). |
| created_by | text(64) | yes |  |  | User name that created the row. |
| updated_at_utc | timestamp UTC | yes |  |  | When the row was last changed (UTC). |
| updated_by | text(64) | yes |  |  | User name that last changed the row. |
| row_version | int | no | 0 |  | Optimistic concurrency counter, incremented on every update. |

Unique: (meter_no)

Unique: (serial_no)

### mdm.measuring_component

One measurement channel of one meter, created from its configuration.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| device_id | bigint | no |  | FK mdm.device |  |
| config_channel_id | bigint | no |  | FK mdm.config_channel |  |
| mc_code | text(50) | no |  |  | Meter number + '.' + channel code. |
| channel_code | text(16) | no |  |  |  |
| uom_code | text(10) | no |  | FK mdm.uom |  |
| channel_kind | code(1) | no |  |  | Values: I, S. |
| interval_minutes | smallint | yes |  |  |  |
| dial_max | decimal(18,6) | yes |  |  |  |
| is_active | bool | no | true |  |  |

Unique: (mc_code)

Unique: (device_id, channel_code)

### mdm.install_event

Installation of a meter at a service point for an effective period; decides which meter serves a service point on any day.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| device_id | bigint | no |  | FK mdm.device |  |
| service_point_id | bigint | no |  | FK mdm.service_point |  |
| event_type | code(10) | no | INSTALL |  | Values: INSTALL, EXCHANGE. |
| effective_from_utc | timestamp UTC | no |  |  |  |
| effective_to_utc | timestamp UTC | yes |  |  | Null while installed. Exclusive end. |
| install_reason | text(200) | yes |  |  |  |
| removal_reason | text(200) | yes |  |  |  |
| replaced_device_id | bigint | yes |  | FK mdm.device | Meter replaced by this one in an exchange. |
| start_read | decimal(18,6) | yes |  |  |  |
| end_read | decimal(18,6) | yes |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  | When the row was created (UTC). |
| created_by | text(64) | yes |  |  | User name that created the row. |
| updated_at_utc | timestamp UTC | yes |  |  | When the row was last changed (UTC). |
| updated_by | text(64) | yes |  |  | User name that last changed the row. |
| row_version | int | no | 0 |  | Optimistic concurrency counter, incremented on every update. |

Rule `ck_install_event_period`: `effective_to_utc IS NULL OR effective_to_utc > effective_from_utc`

## Measurement data

### mdm.inbound_message

Registry of message IDs already received; makes ingestion idempotent across partitions.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| batch_ref | text(64) | no |  | PK |  |
| first_seen_utc | timestamp UTC | no | now (UTC) |  |  |
| hes_batch_id | bigint | no |  | ref hes.read_batch |  |
| read_date | date | no |  |  |  |
| payload_hash | text(64) | yes |  |  |  |
| outcome | code(12) | no |  |  | Values: NEW, LATE, DUPLICATE, CORRECTION, REPROCESS. |

### mdm.imd

Initial measurement data: one channel-day taken from a read batch, with its processing status. Preserves lineage to the landing message.

Partitioned by `read_date`, one partition per month.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| hes_batch_id | bigint | no |  | ref hes.read_batch |  |
| read_date | date | no |  | PK |  |
| batch_ref | text(64) | no |  |  |  |
| corr_id | text(40) | yes |  |  |  |
| source_system | text(16) | no |  |  |  |
| meter_no | text(32) | no |  |  |  |
| channel_code | text(16) | no |  |  |  |
| device_id | bigint | yes |  | ref mdm.device | Null when the meter is unknown. |
| mc_id | bigint | yes |  | ref mdm.measuring_component |  |
| uom_code | text(10) | no |  |  |  |
| channel_kind | code(1) | no |  |  | Values: I, S. |
| status | code(10) | no | RECEIVED |  | Values: RECEIVED, VALID, HELD, FAILED, DUPLICATE. |
| error_text | text(1000) | yes |  |  |  |
| payload_hash | text(64) | yes |  |  |  |
| received_at_utc | timestamp UTC | no | now (UTC) |  |  |
| processed_at_utc | timestamp UTC | yes |  |  |  |
| rule_set_version | int | yes |  |  |  |
| measurement_version | smallint | yes |  |  |  |
| reprocess_count | smallint | no | 0 |  |  |

### mdm.measurement_day

Header of one measuring component for one local day: status, version, totals and quality counts. Doubles as the daily-totals table.

Partitioned by `read_date`, one partition per month.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| mc_id | bigint | no |  | FK mdm.measuring_component |  |
| read_date | date | no |  | PK |  |
| channel_kind | code(1) | no |  |  | Values: I, S. |
| status | code(10) | no | FINAL |  | Values: FINAL, PENDING, REJECTED. |
| version_no | smallint | no | 1 |  |  |
| imd_id | bigint | yes |  | ref mdm.imd |  |
| total_value | decimal(18,6) | yes |  |  | Sum of intervals, or register advance for scalar channels. |
| interval_count | smallint | no | 0 |  |  |
| missing_count | smallint | no | 0 |  |  |
| estimated_count | smallint | no | 0 |  |  |
| edited_count | smallint | no | 0 |  |  |
| rejected_count | smallint | no | 0 |  |  |
| est_method | code(10) | yes |  |  | Values: INTERP, HIST, PROFILE. |
| rule_set_version | int | yes |  |  |  |
| is_rollover | bool | no | false |  |  |
| finalized_at_utc | timestamp UTC | yes |  |  |  |
| updated_at_utc | timestamp UTC | yes |  |  |  |
| updated_by | text(64) | yes |  |  |  |

Unique: (mc_id, read_date)

### mdm.interval_value

Final interval values: one row per measuring component per interval. Kept lean: the largest table.

Partitioned by `interval_start_utc`, one partition per day.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| mc_id | bigint | no |  | PK, ref mdm.measuring_component |  |
| interval_start_utc | timestamp UTC | no |  | PK |  |
| value | decimal(14,4) | yes |  |  |  |
| quality | code(1) | no | V |  | V validated, E estimated, D edited, R rejected/invalid, P pending. Values: V, E, D, R, P. |

### mdm.interval_change

History of every change to an interval value (estimate, edit, correction, accept, reject). Keeps the original value; append-only.

Partitioned by `interval_start_utc`, one partition per month.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| mc_id | bigint | no |  | ref mdm.measuring_component |  |
| interval_start_utc | timestamp UTC | no |  | PK |  |
| read_date | date | no |  |  |  |
| version_no | smallint | no |  |  | measurement_day.version_no created by this change. |
| change_type | code(10) | no |  |  | Values: ESTIMATE, EDIT, CORRECTION, KEPT_EDIT, ACCEPT, REJECT. |
| old_value | decimal(14,4) | yes |  |  |  |
| new_value | decimal(14,4) | yes |  |  |  |
| old_quality | code(1) | yes |  |  | Values: V, E, D, R, P. |
| new_quality | code(1) | yes |  |  | Values: V, E, D, R, P. |
| est_method | code(10) | yes |  |  | Values: INTERP, HIST, PROFILE. |
| reason | text(500) | yes |  |  |  |
| changed_by | text(64) | no |  |  |  |
| changed_at_utc | timestamp UTC | no | now (UTC) |  |  |
| corr_id | text(40) | yes |  |  |  |

### mdm.register_value

Final register readings, one per measuring component per local day.

Partitioned by `read_date`, one partition per month.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| mc_id | bigint | no |  | PK, ref mdm.measuring_component |  |
| read_date | date | no |  | PK |  |
| read_at_utc | timestamp UTC | no |  |  |  |
| value | decimal(18,6) | yes |  |  |  |
| quality | code(1) | no | V |  | Values: V, E, D, R, P. |
| version_no | smallint | no | 1 |  |  |
| imd_id | bigint | yes |  | ref mdm.imd |  |
| is_rollover | bool | no | false |  |  |
| original_value | decimal(18,6) | yes |  |  | Value as first received, kept when the value is edited. |

## Security

### mdm.app_user

Application user. Password hash only for local (JWT) sign-in; SSO users carry the identity provider subject.

Reporting access: Masked (view `mdm.v_app_user`).

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| username | text(64) | no |  |  |  |
| display_name | text(120) | no |  |  |  |
| email | text(200) | yes |  | PII |  |
| auth_source | code(5) | no | LOCAL |  | Values: LOCAL, SSO. |
| external_subject | text(200) | yes |  | SECRET | Subject claim from the identity provider. |
| password_hash | text(200) | yes |  | SECRET | Password hash; never the password. |
| is_active | bool | no | true |  |  |
| locale | text(10) | no | en |  |  |
| failed_login_count | smallint | no | 0 |  |  |
| locked_until_utc | timestamp UTC | yes |  |  |  |
| last_login_utc | timestamp UTC | yes |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  | When the row was created (UTC). |
| created_by | text(64) | yes |  |  | User name that created the row. |
| updated_at_utc | timestamp UTC | yes |  |  | When the row was last changed (UTC). |
| updated_by | text(64) | yes |  |  | User name that last changed the row. |
| row_version | int | no | 0 |  | Optimistic concurrency counter, incremented on every update. |

Unique: (username)

### mdm.app_role

Role. The six SRS user classes are system roles; administrators can add more and change grants.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| code | text(20) | no |  |  |  |
| name | text(100) | no |  |  |  |
| description | text(500) | yes |  |  |  |
| is_system | bool | no | false |  | System roles cannot be deleted. |

Unique: (code)

Seed rows: 6.

### mdm.app_permission

Permission that can be granted to roles. Checked by the backend for every use case.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| code | text(40) | no |  | PK |  |
| description | text(200) | no |  |  |  |
| category | text(40) | no |  |  |  |

Seed rows: 28.

### mdm.role_permission

Permissions granted to a role. origin records whether a grant is a seeded proposal or confirmed.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| role_id | bigint | no |  | PK, FK mdm.app_role |  |
| permission_code | text(40) | no |  | PK, FK mdm.app_permission |  |
| origin | code(10) | no | ADMIN |  | PROPOSED = seeded, awaiting business confirmation (Q-04); CONFIRMED = agreed; ADMIN = changed by an administrator. Values: PROPOSED, CONFIRMED, ADMIN. |

Seed rows: 74.

### mdm.user_role

Roles held by a user.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| user_id | bigint | no |  | PK, FK mdm.app_user |  |
| role_id | bigint | no |  | PK, FK mdm.app_role |  |

### mdm.refresh_token

Refresh tokens for local JWT sign-in, stored as SHA-256 hashes and rotated on use.

Reporting access: None.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| user_id | bigint | no |  | FK mdm.app_user |  |
| token_hash | text(64) | no |  | SECRET |  |
| family_id | text(40) | no |  |  | Rotation family; reuse of a rotated token revokes the family. |
| issued_at_utc | timestamp UTC | no | now (UTC) |  |  |
| expires_at_utc | timestamp UTC | no |  |  |  |
| revoked_at_utc | timestamp UTC | yes |  |  |  |
| replaced_by_hash | text(64) | yes |  | SECRET |  |
| created_ip | text(45) | yes |  | PII |  |

Unique: (token_hash)

### mdm.audit_log

Append-only audit trail of data-changing and security actions. Each row carries a SHA-256 hash chained to the previous row of its chain; the application may only insert.

Partitioned by `occurred_at_utc`, one partition per month.

Reporting access: Masked (view `mdm.v_audit_log`).

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| occurred_at_utc | timestamp UTC | no | now (UTC) | PK |  |
| user_id | bigint | yes |  |  |  |
| username | text(64) | no |  |  |  |
| role_codes | text(200) | yes |  |  |  |
| action | text(60) | no |  |  |  |
| entity_type | text(40) | no |  |  |  |
| entity_id | text(64) | yes |  |  |  |
| before_data | json | yes |  |  |  |
| after_data | json | yes |  |  |  |
| note | text(1000) | yes |  |  |  |
| client_ip | text(45) | yes |  | PII |  |
| corr_id | text(40) | yes |  |  |  |
| chain_id | text(40) | no |  |  | Hash chain of the writing process; parallel writers never fork a chain. |
| chain_seq | bigint | no |  |  | Position in the chain, from 1. |
| prev_hash | text(64) | yes |  |  | row_hash of the previous row in the chain; null for the first. |
| row_hash | text(64) | no |  |  | SHA-256 over the row content and prev_hash. |

Unique: (chain_id, chain_seq, occurred_at_utc)

## VEE and exceptions

### mdm.vee_rule_set

Versioned VEE rule sets. Exactly one is ACTIVE; stored data keeps the version it was validated with.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| version_no | int | no |  |  |  |
| status | code(10) | no | DRAFT |  | Values: DRAFT, ACTIVE, RETIRED. |
| change_reason | text(500) | yes |  |  |  |
| created_by | text(64) | no |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  |  |
| activated_at_utc | timestamp UTC | yes |  |  |  |
| activated_by | text(64) | yes |  |  |  |
| row_version | int | no | 0 |  |  |

Unique: (version_no)

Seed rows: 1.

### mdm.vee_rule

A rule within a rule set: order, scope, severity and JSON parameters.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| rule_set_id | bigint | no |  | FK mdm.vee_rule_set |  |
| rule_code | text(10) | no |  |  |  |
| name | text(100) | no |  |  |  |
| description | text(500) | yes |  |  |  |
| sequence_no | smallint | no |  |  |  |
| service_type | code(1) | no | A |  | A both, E electricity, W water. Values: A, E, W. |
| channel_kind | code(1) | no | A |  | A all, I interval, S register. Values: A, I, S. |
| severity | code(8) | no |  |  | Values: ERROR, WARNING. |
| is_enabled | bool | no | true |  |  |
| is_locked | bool | no | false |  | Locked rules guard data integrity and cannot be disabled. |
| stops_chain | bool | no | false |  | When the rule fails, later rules are not run for the channel-day. |
| params | json | yes |  |  | Rule parameters. |

Unique: (rule_set_id, rule_code)

Seed rows: 11.

### mdm.vee_exception

Work item raised by a VEE or processing rule. Blocking exceptions hold the measurement day as PENDING.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| exception_no | text(20) | no |  |  |  |
| rule_code | text(10) | no |  |  |  |
| severity | code(8) | no |  |  | Values: ERROR, WARNING. |
| status | code(12) | no | OPEN |  | Values: OPEN, ASSIGNED, IN_PROGRESS, RESOLVED, WAIVED, CLOSED. |
| is_blocking | bool | no | false |  |  |
| device_id | bigint | yes |  | FK mdm.device |  |
| meter_no | text(32) | no |  |  |  |
| mc_id | bigint | yes |  | ref mdm.measuring_component |  |
| service_point_id | bigint | yes |  | FK mdm.service_point |  |
| read_date | date | no |  |  |  |
| imd_id | bigint | yes |  | ref mdm.imd |  |
| measurement_day_id | bigint | yes |  | ref mdm.measurement_day |  |
| message | text(500) | no |  |  |  |
| detail | text(1000) | yes |  |  |  |
| assigned_to_user_id | bigint | yes |  | FK mdm.app_user |  |
| rule_set_version | int | yes |  |  |  |
| resolved_at_utc | timestamp UTC | yes |  |  |  |
| resolution_code | code(20) | yes |  |  | Values: ESTIMATED, EDITED, ACCEPTED, REPROCESSED, WAIVED, NO_ACTION, REJECTED, REJECTED_AT_SOURCE. |
| resolution_note | text(1000) | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  | When the row was created (UTC). |
| created_by | text(64) | yes |  |  | User name that created the row. |
| updated_at_utc | timestamp UTC | yes |  |  | When the row was last changed (UTC). |
| updated_by | text(64) | yes |  |  | User name that last changed the row. |
| row_version | int | no | 0 |  | Optimistic concurrency counter, incremented on every update. |

Unique: (exception_no)

### mdm.exception_history

Every action on an exception: create, assign, start, comment, resolve, waive, close. Append-only.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| exception_id | bigint | no |  | FK mdm.vee_exception |  |
| action | text(30) | no |  |  |  |
| from_status | text(12) | yes |  |  |  |
| to_status | text(12) | yes |  |  |  |
| note | text(1000) | yes |  |  |  |
| user_id | bigint | yes |  |  |  |
| username | text(64) | no |  |  |  |
| at_utc | timestamp UTC | no | now (UTC) |  |  |

## Device events and remote commands

### mdm.device_event

Meter events taken over from the head-end, for review and acknowledgement.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| device_id | bigint | yes |  | FK mdm.device |  |
| meter_no | text(32) | no |  |  |  |
| hes_event_id | bigint | no |  | ref hes.device_event |  |
| event_ref | text(64) | no |  |  |  |
| event_code | code(24) | no |  |  | Values: POWER_OUT, POWER_RESTORE, TAMPER, COVER_OPEN, LOW_BATTERY, REVERSE_FLOW, LEAK, MAGNETIC, CLOCK_SYNC, RELAY_CHANGE. |
| severity | code(8) | no |  |  | Values: INFO, WARNING, CRITICAL. |
| occurred_at_utc | timestamp UTC | no |  |  |  |
| received_at_utc | timestamp UTC | no | now (UTC) |  |  |
| details | text(1000) | yes |  |  |  |
| status | code(12) | no | NEW |  | Values: NEW, ACKNOWLEDGED, CLOSED. |
| acknowledged_by | text(64) | yes |  |  |  |
| acknowledged_at_utc | timestamp UTC | yes |  |  |  |
| ack_note | text(500) | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |
| row_version | int | no | 0 |  |  |

Unique: (event_ref)

### mdm.remote_command

Simulated remote command requested in MDMS. Disconnect and reconnect need a second person to approve (four-eyes rule enforced by CHECK).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| command_no | text(40) | no |  |  |  |
| device_id | bigint | no |  | FK mdm.device |  |
| meter_no | text(32) | no |  |  |  |
| command_type | code(20) | no |  |  | Values: ON_DEMAND_READ, DISCONNECT, RECONNECT, TIME_SYNC. |
| reason | text(500) | no |  |  |  |
| status | code(16) | no | PENDING_APPROVAL |  | Values: PENDING_APPROVAL, APPROVED, REJECTED, DISPATCHED, EXECUTED, FAILED, EXPIRED, CANCELLED. |
| requires_approval | bool | no | true |  |  |
| requested_by_user_id | bigint | no |  | FK mdm.app_user |  |
| requested_by | text(64) | no |  |  |  |
| requested_at_utc | timestamp UTC | no | now (UTC) |  |  |
| approved_by_user_id | bigint | yes |  | FK mdm.app_user |  |
| approved_by | text(64) | yes |  |  |  |
| approved_at_utc | timestamp UTC | yes |  |  |  |
| rejected_reason | text(500) | yes |  |  |  |
| dispatched_at_utc | timestamp UTC | yes |  |  |  |
| completed_at_utc | timestamp UTC | yes |  |  |  |
| result_code | text(20) | yes |  |  |  |
| result_text | text(1000) | yes |  |  |  |
| expires_at_utc | timestamp UTC | no |  |  |  |
| corr_id | text(40) | yes |  |  |  |
| row_version | int | no | 0 |  |  |

Unique: (command_no)

Rule `ck_remote_command_four_eyes`: `approved_by_user_id IS NULL OR approved_by_user_id <> requested_by_user_id`

## Usage and billing

### mdm.usage_request

Usage calculation requested through the API and executed by the worker (usage never runs inside the API).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| request_no | text(20) | no |  |  |  |
| service_point_id | bigint | yes |  |  | One service point, or null for every active service point of the service type. |
| service_type | code(1) | yes |  |  | Values: E, W. |
| period_start | date | no |  |  |  |
| period_end | date | no |  |  |  |
| auto_queue | bool | no | true |  | Queue CALCULATED results to the billing outbox automatically. |
| status | code(10) | no | NEW |  | Values: NEW, PICKED, DONE, FAILED. |
| attempt_count | smallint | no | 0 |  |  |
| picked_by | text(64) | yes |  |  |  |
| picked_at_utc | timestamp UTC | yes |  |  |  |
| requested_by | text(64) | no |  |  |  |
| requested_at_utc | timestamp UTC | no | now (UTC) |  |  |
| finished_at_utc | timestamp UTC | yes |  |  |  |
| txn_count | int | no | 0 |  |  |
| held_count | int | no | 0 |  |  |
| error_text | text(1000) | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |

Unique: (request_no)

Rule `ck_usage_request_period`: `period_end >= period_start`

### mdm.usage_txn

Usage calculation for one service point and period. A recalculation creates a new version and supersedes the previous one.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| txn_no | text(20) | no |  |  |  |
| service_point_id | bigint | no |  | FK mdm.service_point |  |
| account_id | bigint | yes |  | FK mdm.account |  |
| service_type | code(1) | no |  |  | Values: E, W. |
| period_start | date | no |  |  |  |
| period_end | date | no |  |  | Inclusive last local day. |
| status | code(16) | no | CALCULATED |  | HELD = not eligible for billing; reasons in usage_issue. BLOCKED = the same period was already delivered (billing.redeliver_corrections = false). Values: CALCULATED, HELD, QUEUED, DELIVERED, FAILED, SUPERSEDED, BLOCKED. |
| idempotency_key | text(120) | no |  |  | service point \| period start \| period end \| version; sent to billing. |
| version_no | smallint | no | 1 |  |  |
| tou_schedule_id | bigint | yes |  | FK mdm.tou_schedule |  |
| allow_estimated | bool | no | true |  |  |
| estimated_count | int | no | 0 |  |  |
| edited_count | int | no | 0 |  |  |
| missing_count | int | no | 0 |  |  |
| issue_count | int | no | 0 |  |  |
| calculated_at_utc | timestamp UTC | no | now (UTC) |  |  |
| calculated_by | text(64) | no |  |  |  |
| superseded_by_id | bigint | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |

Unique: (txn_no)

Unique: (idempotency_key)

Rule `ck_usage_txn_period`: `period_end >= period_start`

### mdm.usage_determinant

Calculated quantities of a usage transaction (total, per TOU period, max demand, reactive, power factor, volume).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| usage_txn_id | bigint | no |  | FK mdm.usage_txn |  |
| determinant_code | text(20) | no |  |  |  |
| uom_code | text(10) | yes |  |  |  |
| quantity | decimal(18,6) | yes |  |  |  |
| tou_period_code | text(20) | yes |  |  |  |
| sort_no | smallint | no | 0 |  |  |

### mdm.usage_issue

Reasons a usage transaction is held, one per day or condition.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| usage_txn_id | bigint | no |  | FK mdm.usage_txn |  |
| issue_date | date | yes |  |  |  |
| issue_code | code(20) | no |  |  | Values: MISSING, PENDING, ESTIMATED, NO_METER, NO_DATA, DELIVERED. |
| message | text(300) | no |  |  |  |

### mdm.usage_txn_device

Meters used in a usage period, including meters exchanged during it.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| usage_txn_id | bigint | no |  | FK mdm.usage_txn |  |
| device_id | bigint | no |  | FK mdm.device |  |
| from_date | date | no |  |  |  |
| to_date | date | no |  |  |  |

### mdm.billing_outbox

Determinants waiting for delivery to billing. The worker claims PENDING rows whose next attempt is due and posts them with the idempotency key.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| usage_txn_id | bigint | no |  | FK mdm.usage_txn |  |
| idempotency_key | text(120) | no |  |  |  |
| payload | json | no |  |  |  |
| status | code(10) | no | PENDING |  | Values: PENDING, SENDING, ACKED, FAILED, DEAD, CANCELLED. |
| attempt_count | smallint | no | 0 |  |  |
| next_attempt_utc | timestamp UTC | yes |  |  |  |
| picked_by | text(64) | yes |  |  |  |
| picked_at_utc | timestamp UTC | yes |  |  |  |
| last_error | text(1000) | yes |  |  |  |
| ack_ref | text(60) | yes |  |  | Receipt from billing. |
| corr_id | text(40) | yes |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  |  |
| sent_at_utc | timestamp UTC | yes |  |  |  |
| acked_at_utc | timestamp UTC | yes |  |  |  |

Unique: (idempotency_key)

## Interfaces and operations

### mdm.interface_message

Log of every interface message with correlation ID and outcome.

Partitioned by `created_at_utc`, one partition per month.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| interface_code | text(10) | no |  |  |  |
| message_ref | text(64) | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |
| direction | code(1) | no |  |  | I inbound, O outbound. Values: I, O. |
| outcome | code(12) | no |  |  | Values: ACCEPTED, HELD, REJECTED, DUPLICATE, SENT, DELIVERED, FAILED, DEAD, INFO. |
| entity_type | text(30) | yes |  |  |  |
| entity_ref | text(64) | yes |  |  |  |
| error_text | text(1000) | yes |  |  |  |
| actor | text(64) | yes |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) | PK |  |

### mdm.import_job

Master-data import from CSV or XLSX.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| job_no | text(20) | no |  |  |  |
| import_type | code(16) | no |  |  | Values: ACCOUNT, SERVICE_POINT, DEVICE, INSTALL. |
| file_format | code(4) | no |  |  | Values: CSV, XLSX. |
| file_name | text(260) | no |  |  |  |
| status | code(10) | no | QUEUED |  | Values: QUEUED, RUNNING, DONE, PARTIAL, FAILED. |
| total_rows | int | no | 0 |  |  |
| ok_rows | int | no | 0 |  |  |
| created_rows | int | no | 0 |  |  |
| updated_rows | int | no | 0 |  |  |
| unchanged_rows | int | no | 0 |  |  |
| failed_rows | int | no | 0 |  |  |
| created_by | text(64) | no |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  |  |
| finished_at_utc | timestamp UTC | yes |  |  |  |
| corr_id | text(40) | yes |  |  |  |

Unique: (job_no)

### mdm.import_error

Row-level errors of an import job.

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| import_job_id | bigint | no |  | FK mdm.import_job |  |
| row_no | int | no |  |  |  |
| field_name | text(60) | yes |  |  |  |
| message | text(500) | no |  |  |  |

### mdm.migration_batch

Historical data loads from a legacy system, with reconciliation results (SRS OD-11, scope Q-12).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| batch_no | text(20) | no |  |  |  |
| source_name | text(100) | no |  |  |  |
| period_from | date | no |  |  |  |
| period_to | date | no |  |  |  |
| status | code(10) | no | QUEUED |  | Values: QUEUED, RUNNING, DONE, FAILED. |
| rows_loaded | bigint | no | 0 |  |  |
| rows_rejected | bigint | no | 0 |  |  |
| recon_status | code(12) | no | PENDING |  | Values: PENDING, MATCHED, MISMATCH. |
| recon_note | text(2000) | yes |  |  |  |
| created_by | text(64) | no |  |  |  |
| created_at_utc | timestamp UTC | no | now (UTC) |  |  |
| finished_at_utc | timestamp UTC | yes |  |  |  |

Unique: (batch_no)

### mdm.job_run

Runs of background jobs (ingestion loops, partition maintenance, archive, billing delivery).

Reporting access: Full.

| Column | Type | Null | Default | Keys | Description |
|---|---|---|---|---|---|
| id | id | no |  | PK | Surrogate key. |
| job_name | text(60) | no |  |  |  |
| worker_id | text(64) | yes |  |  |  |
| started_at_utc | timestamp UTC | no | now (UTC) |  |  |
| finished_at_utc | timestamp UTC | yes |  |  |  |
| status | code(10) | no | RUNNING |  | Values: RUNNING, OK, FAILED. |
| items_processed | bigint | no | 0 |  |  |
| error_text | text(2000) | yes |  |  |  |
