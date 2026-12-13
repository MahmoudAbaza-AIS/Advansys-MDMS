<!-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand. -->
# Entity-relationship diagrams

Model version `0.2.0-m1b` — **PARTIAL (M1 increment A)**. Solid lines: enforced foreign keys. Dotted lines: logical references.

## Operations

```mermaid
erDiagram
    mdm_schema_version {
        int version_no PK
        text model_version
        text provider
        text script_hash
        timestamputc applied_at_utc
        text applied_by
    }
```

## HES landing area

```mermaid
erDiagram
    hes_meter {
        id id PK
        text meter_no
        text serial_no
        code service_type
        text manufacturer
        text model
        text firmware
        text comm_address
        code comm_status
        code relay_state
        timestamputc last_contact_utc
        timestamputc created_at_utc
    }
    hes_read_batch {
        id id PK
        text batch_ref
        code source_system
        text meter_no
        date read_date PK
        timestamputc sent_at_utc
        timestamputc received_at_utc
        smallint channel_count
        text payload_hash
        bool is_late
        bool is_resend
        code status
        smallint attempt_count
        text picked_by
        timestamputc picked_at_utc
        timestamputc processed_at_utc
        text error_text
        text corr_id
    }
    hes_interval_read {
        bigint batch_id PK
        date read_date PK
        text channel_code PK
        text uom_code
        smallint seq_no PK
        timestamputc interval_start_utc
        smallint interval_minutes
        decimal value
        int status_flags
    }
    hes_register_read {
        bigint batch_id PK
        date read_date PK
        text channel_code PK
        text uom_code
        timestamputc read_at_utc
        decimal value
        int status_flags
    }
    hes_device_event {
        id id PK
        text event_ref
        text meter_no
        code event_code
        code severity
        timestamputc occurred_at_utc
        timestamputc received_at_utc
        text details
        code status
        smallint attempt_count
        text picked_by
        timestamputc picked_at_utc
        timestamputc processed_at_utc
        text error_text
        text corr_id
    }
    hes_commissioning {
        id id PK
        text meter_no
        text serial_no
        code service_type
        text device_config_code
        text manufacturer
        text model
        text firmware
        text comm_address
        timestamputc commissioned_at_utc
        timestamputc received_at_utc
        code status
        smallint attempt_count
        text picked_by
        timestamputc picked_at_utc
        timestamputc processed_at_utc
        text error_text
        text corr_id
    }
    hes_command_request {
        id id PK
        text command_ref
        bigint mdm_command_id
        text meter_no
        code command_type
        timestamputc requested_at_utc
        timestamputc expires_at_utc
        code status
        text picked_by
        timestamputc picked_at_utc
        timestamputc executed_at_utc
        text result_code
        text result_text
        text result_batch_ref
        bool result_taken
        text corr_id
    }
    hes_sim_run {
        id id PK
        code run_type
        text scenario
        timestamputc started_at_utc
        timestamputc stopped_at_utc
        int meter_count
        int seed
        decimal defect_pct
        text defect_types
        bigint messages_sent
        text started_by
    }
    hes_read_batch ||..o{ hes_interval_read : "batch_id"
    hes_read_batch ||..o{ hes_register_read : "batch_id"
    mdm_remote_command ||..o{ hes_command_request : "mdm_command_id"
```

## Reference and configuration

```mermaid
erDiagram
    mdm_uom {
        text code PK
        text name
        code dimension
        smallint decimals
    }
    mdm_district {
        id id PK
        text code
        text name
        text governorate
        bool is_active
    }
    mdm_tariff {
        text code PK
        text name
        code service_type
        bool is_active
    }
    mdm_device_config {
        id id PK
        text code
        text name
        code service_type
        bool is_active
        timestamputc created_at_utc
    }
    mdm_config_channel {
        id id PK
        bigint device_config_id FK
        text channel_code
        text measurement_type
        text uom_code FK
        code channel_kind
        smallint interval_minutes
        decimal dial_max
        smallint sort_no
    }
    mdm_tou_schedule {
        id id PK
        text code
        text name
        code service_type
        bool is_active
    }
    mdm_tou_period {
        id id PK
        bigint tou_schedule_id FK
        text period_code
        text name
        smallint start_minute
        smallint end_minute
        smallint day_mask
    }
    mdm_interface_def {
        text code PK
        text name
        code direction
        text source_name
        text target_name
        text protocol
        bool is_active
    }
    mdm_app_setting {
        text setting_key PK
        text setting_value
        code value_type
        text description
        text updated_by
        timestamputc updated_at_utc
    }
    mdm_retention_policy {
        text table_name PK
        int keep_days
        code partition_grain
        bool archive_before_drop
        bool is_enabled
        text updated_by
        timestamputc updated_at_utc
    }
    mdm_partition_archive {
        id id PK
        text table_name
        text partition_name
        date range_from
        date range_to
        code status
        text archive_uri
        bigint row_count
        text checksum_sha256
        text error_text
        timestamputc started_at_utc
        timestamputc finished_at_utc
        text started_by
    }
    mdm_device_config ||--o{ mdm_config_channel : "device_config_id"
    mdm_uom ||--o{ mdm_config_channel : "uom_code"
    mdm_tou_schedule ||--o{ mdm_tou_period : "tou_schedule_id"
```

## Master data

```mermaid
erDiagram
    mdm_account {
        id id PK
        text account_no
        text customer_name
        text phone
        text email
        code customer_class
        code status
        code source
        timestamputc created_at_utc
        text created_by
        timestamputc updated_at_utc
        text updated_by
        int row_version
    }
    mdm_service_point {
        id id PK
        text sp_no
        code service_type
        code premise_class
        bigint district_id FK
        text address_line
        decimal latitude
        decimal longitude
        text tariff_code FK
        bigint account_id FK
        code status
        code source
        timestamputc created_at_utc
        text created_by
        timestamputc updated_at_utc
        text updated_by
        int row_version
    }
    mdm_device {
        id id PK
        text meter_no
        code service_type
        bigint device_config_id FK
        text manufacturer
        text model
        text serial_no
        text firmware
        code status
        code source
        timestamputc commissioned_at_utc
        timestamputc created_at_utc
        text created_by
        timestamputc updated_at_utc
        text updated_by
        int row_version
    }
    mdm_measuring_component {
        id id PK
        bigint device_id FK
        bigint config_channel_id FK
        text mc_code
        text channel_code
        text uom_code FK
        code channel_kind
        smallint interval_minutes
        decimal dial_max
        bool is_active
    }
    mdm_install_event {
        id id PK
        bigint device_id FK
        bigint service_point_id FK
        code event_type
        timestamputc effective_from_utc
        timestamputc effective_to_utc
        text install_reason
        text removal_reason
        bigint replaced_device_id FK
        decimal start_read
        decimal end_read
        timestamputc created_at_utc
        text created_by
        timestamputc updated_at_utc
        text updated_by
        int row_version
    }
    mdm_district ||--o{ mdm_service_point : "district_id"
    mdm_tariff ||--o{ mdm_service_point : "tariff_code"
    mdm_account ||--o{ mdm_service_point : "account_id"
    mdm_device_config ||--o{ mdm_device : "device_config_id"
    mdm_device ||--o{ mdm_measuring_component : "device_id"
    mdm_config_channel ||--o{ mdm_measuring_component : "config_channel_id"
    mdm_uom ||--o{ mdm_measuring_component : "uom_code"
    mdm_device ||--o{ mdm_install_event : "device_id"
    mdm_service_point ||--o{ mdm_install_event : "service_point_id"
    mdm_device ||--o{ mdm_install_event : "replaced_device_id"
```

## Measurement data

```mermaid
erDiagram
    mdm_inbound_message {
        text batch_ref PK
        timestamputc first_seen_utc
        bigint hes_batch_id
        date read_date
        text payload_hash
        code outcome
    }
    mdm_imd {
        id id PK
        bigint hes_batch_id
        date read_date PK
        text batch_ref
        text corr_id
        text source_system
        text meter_no
        text channel_code
        bigint device_id
        bigint mc_id
        text uom_code
        code channel_kind
        code status
        text error_text
        text payload_hash
        timestamputc received_at_utc
        timestamputc processed_at_utc
        int rule_set_version
        smallint measurement_version
        smallint reprocess_count
    }
    mdm_measurement_day {
        id id PK
        bigint mc_id FK
        date read_date PK
        code channel_kind
        code status
        smallint version_no
        bigint imd_id
        decimal total_value
        smallint interval_count
        smallint missing_count
        smallint estimated_count
        smallint edited_count
        smallint rejected_count
        code est_method
        int rule_set_version
        bool is_rollover
        timestamputc finalized_at_utc
        timestamputc updated_at_utc
        text updated_by
    }
    mdm_interval_value {
        bigint mc_id PK
        timestamputc interval_start_utc PK
        decimal value
        code quality
    }
    mdm_interval_change {
        id id PK
        bigint mc_id
        timestamputc interval_start_utc PK
        date read_date
        smallint version_no
        code change_type
        decimal old_value
        decimal new_value
        code old_quality
        code new_quality
        code est_method
        text reason
        text changed_by
        timestamputc changed_at_utc
        text corr_id
    }
    mdm_register_value {
        bigint mc_id PK
        date read_date PK
        timestamputc read_at_utc
        decimal value
        code quality
        smallint version_no
        bigint imd_id
        bool is_rollover
        decimal original_value
    }
    hes_read_batch ||..o{ mdm_inbound_message : "hes_batch_id"
    hes_read_batch ||..o{ mdm_imd : "hes_batch_id"
    mdm_device ||..o{ mdm_imd : "device_id"
    mdm_measuring_component ||..o{ mdm_imd : "mc_id"
    mdm_measuring_component ||--o{ mdm_measurement_day : "mc_id"
    mdm_imd ||..o{ mdm_measurement_day : "imd_id"
    mdm_measuring_component ||..o{ mdm_interval_value : "mc_id"
    mdm_measuring_component ||..o{ mdm_interval_change : "mc_id"
    mdm_measuring_component ||..o{ mdm_register_value : "mc_id"
    mdm_imd ||..o{ mdm_register_value : "imd_id"
```

## Security

```mermaid
erDiagram
    mdm_app_user {
        id id PK
        text username
        text display_name
        text email
        code auth_source
        text external_subject
        text password_hash
        bool is_active
        text locale
        smallint failed_login_count
        timestamputc locked_until_utc
        timestamputc last_login_utc
        timestamputc created_at_utc
        text created_by
        timestamputc updated_at_utc
        text updated_by
        int row_version
    }
    mdm_app_role {
        id id PK
        text code
        text name
        text description
        bool is_system
    }
    mdm_app_permission {
        text code PK
        text description
        text category
    }
    mdm_role_permission {
        bigint role_id PK
        text permission_code PK
        code origin
    }
    mdm_user_role {
        bigint user_id PK
        bigint role_id PK
    }
    mdm_refresh_token {
        id id PK
        bigint user_id FK
        text token_hash
        text family_id
        timestamputc issued_at_utc
        timestamputc expires_at_utc
        timestamputc revoked_at_utc
        text replaced_by_hash
        text created_ip
    }
    mdm_audit_log {
        id id PK
        timestamputc occurred_at_utc PK
        bigint user_id
        text username
        text role_codes
        text action
        text entity_type
        text entity_id
        json before_data
        json after_data
        text note
        text client_ip
        text corr_id
        text chain_id
        bigint chain_seq
        text prev_hash
        text row_hash
    }
    mdm_app_role ||--o{ mdm_role_permission : "role_id"
    mdm_app_permission ||--o{ mdm_role_permission : "permission_code"
    mdm_app_user ||--o{ mdm_user_role : "user_id"
    mdm_app_role ||--o{ mdm_user_role : "role_id"
    mdm_app_user ||--o{ mdm_refresh_token : "user_id"
```

## VEE and exceptions

```mermaid
erDiagram
    mdm_vee_rule_set {
        id id PK
        int version_no
        code status
        text change_reason
        text created_by
        timestamputc created_at_utc
        timestamputc activated_at_utc
        text activated_by
        int row_version
    }
    mdm_vee_rule {
        id id PK
        bigint rule_set_id FK
        text rule_code
        text name
        text description
        smallint sequence_no
        code service_type
        code channel_kind
        code severity
        bool is_enabled
        bool is_locked
        bool stops_chain
        json params
    }
    mdm_vee_exception {
        id id PK
        text exception_no
        text rule_code
        code severity
        code status
        bool is_blocking
        bigint device_id FK
        text meter_no
        bigint mc_id
        bigint service_point_id FK
        date read_date
        bigint imd_id
        bigint measurement_day_id
        text message
        text detail
        bigint assigned_to_user_id FK
        int rule_set_version
        timestamputc resolved_at_utc
        code resolution_code
        text resolution_note
        text corr_id
        timestamputc created_at_utc
        text created_by
        timestamputc updated_at_utc
        text updated_by
        int row_version
    }
    mdm_exception_history {
        id id PK
        bigint exception_id FK
        text action
        text from_status
        text to_status
        text note
        bigint user_id
        text username
        timestamputc at_utc
    }
    mdm_vee_rule_set ||--o{ mdm_vee_rule : "rule_set_id"
    mdm_device ||--o{ mdm_vee_exception : "device_id"
    mdm_service_point ||--o{ mdm_vee_exception : "service_point_id"
    mdm_app_user ||--o{ mdm_vee_exception : "assigned_to_user_id"
    mdm_measuring_component ||..o{ mdm_vee_exception : "mc_id"
    mdm_imd ||..o{ mdm_vee_exception : "imd_id"
    mdm_measurement_day ||..o{ mdm_vee_exception : "measurement_day_id"
    mdm_vee_exception ||--o{ mdm_exception_history : "exception_id"
```

## Device events and remote commands

```mermaid
erDiagram
    mdm_device_event {
        id id PK
        bigint device_id FK
        text meter_no
        bigint hes_event_id
        text event_ref
        code event_code
        code severity
        timestamputc occurred_at_utc
        timestamputc received_at_utc
        text details
        code status
        text acknowledged_by
        timestamputc acknowledged_at_utc
        text ack_note
        text corr_id
        int row_version
    }
    mdm_remote_command {
        id id PK
        text command_no
        bigint device_id FK
        text meter_no
        code command_type
        text reason
        code status
        bool requires_approval
        bigint requested_by_user_id FK
        text requested_by
        timestamputc requested_at_utc
        bigint approved_by_user_id FK
        text approved_by
        timestamputc approved_at_utc
        text rejected_reason
        timestamputc dispatched_at_utc
        timestamputc completed_at_utc
        text result_code
        text result_text
        timestamputc expires_at_utc
        text corr_id
        int row_version
    }
    mdm_device ||--o{ mdm_device_event : "device_id"
    hes_device_event ||..o{ mdm_device_event : "hes_event_id"
    mdm_device ||--o{ mdm_remote_command : "device_id"
    mdm_app_user ||--o{ mdm_remote_command : "requested_by_user_id"
    mdm_app_user ||--o{ mdm_remote_command : "approved_by_user_id"
```

## Usage and billing

```mermaid
erDiagram
    mdm_usage_request {
        id id PK
        text request_no
        bigint service_point_id
        code service_type
        date period_start
        date period_end
        bool auto_queue
        code status
        smallint attempt_count
        text picked_by
        timestamputc picked_at_utc
        text requested_by
        timestamputc requested_at_utc
        timestamputc finished_at_utc
        int txn_count
        int held_count
        text error_text
        text corr_id
    }
    mdm_usage_txn {
        id id PK
        text txn_no
        bigint service_point_id FK
        bigint account_id FK
        code service_type
        date period_start
        date period_end
        code status
        text idempotency_key
        smallint version_no
        bigint tou_schedule_id FK
        bool allow_estimated
        int estimated_count
        int edited_count
        int missing_count
        int issue_count
        timestamputc calculated_at_utc
        text calculated_by
        bigint superseded_by_id
        text corr_id
    }
    mdm_usage_determinant {
        id id PK
        bigint usage_txn_id FK
        text determinant_code
        text uom_code
        decimal quantity
        text tou_period_code
        smallint sort_no
    }
    mdm_usage_issue {
        id id PK
        bigint usage_txn_id FK
        date issue_date
        code issue_code
        text message
    }
    mdm_usage_txn_device {
        id id PK
        bigint usage_txn_id FK
        bigint device_id FK
        date from_date
        date to_date
    }
    mdm_billing_outbox {
        id id PK
        bigint usage_txn_id FK
        text idempotency_key
        json payload
        code status
        smallint attempt_count
        timestamputc next_attempt_utc
        text picked_by
        timestamputc picked_at_utc
        text last_error
        text ack_ref
        text corr_id
        timestamputc created_at_utc
        timestamputc sent_at_utc
        timestamputc acked_at_utc
    }
    mdm_service_point ||--o{ mdm_usage_txn : "service_point_id"
    mdm_account ||--o{ mdm_usage_txn : "account_id"
    mdm_tou_schedule ||--o{ mdm_usage_txn : "tou_schedule_id"
    mdm_usage_txn ||--o{ mdm_usage_determinant : "usage_txn_id"
    mdm_usage_txn ||--o{ mdm_usage_issue : "usage_txn_id"
    mdm_usage_txn ||--o{ mdm_usage_txn_device : "usage_txn_id"
    mdm_device ||--o{ mdm_usage_txn_device : "device_id"
    mdm_usage_txn ||--o{ mdm_billing_outbox : "usage_txn_id"
```

## Interfaces and operations

```mermaid
erDiagram
    mdm_interface_message {
        id id PK
        text interface_code
        text message_ref
        text corr_id
        code direction
        code outcome
        text entity_type
        text entity_ref
        text error_text
        text actor
        timestamputc created_at_utc PK
    }
    mdm_import_job {
        id id PK
        text job_no
        code import_type
        code file_format
        text file_name
        code status
        int total_rows
        int ok_rows
        int created_rows
        int updated_rows
        int unchanged_rows
        int failed_rows
        text created_by
        timestamputc created_at_utc
        timestamputc finished_at_utc
        text corr_id
    }
    mdm_import_error {
        id id PK
        bigint import_job_id FK
        int row_no
        text field_name
        text message
    }
    mdm_migration_batch {
        id id PK
        text batch_no
        text source_name
        date period_from
        date period_to
        code status
        bigint rows_loaded
        bigint rows_rejected
        code recon_status
        text recon_note
        text created_by
        timestamputc created_at_utc
        timestamputc finished_at_utc
    }
    mdm_job_run {
        id id PK
        text job_name
        text worker_id
        timestamputc started_at_utc
        timestamputc finished_at_utc
        code status
        bigint items_processed
        text error_text
    }
    mdm_import_job ||--o{ mdm_import_error : "import_job_id"
```
