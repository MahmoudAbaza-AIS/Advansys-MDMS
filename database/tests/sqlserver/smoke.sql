-- SQL Server smoke checks for the generated scripts (run after 01..05 on an empty database).
-- Mirrors the PostgreSQL verifier and integration tests. Prints one PASS/FAIL line per check and
-- raises an error at the end if any check failed. Usage: database/tests/sqlserver/run-smoke.sh
SET NOCOUNT ON;
SET XACT_ABORT OFF;
IF OBJECT_ID('tempdb..#r') IS NOT NULL DROP TABLE #r;
CREATE TABLE #r (id int IDENTITY, name nvarchar(200), ok bit, detail nvarchar(400));
GO

-- Structure
INSERT #r SELECT N'hes tables = 8', CASE WHEN COUNT(*) = 8 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'')
  FROM sys.tables t WHERE SCHEMA_NAME(t.schema_id) = N'hes';
INSERT #r SELECT N'mdm tables = 47', CASE WHEN COUNT(*) = 47 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'')
  FROM sys.tables t WHERE SCHEMA_NAME(t.schema_id) = N'mdm';
INSERT #r SELECT N'partitioned tables = 10', CASE WHEN COUNT(DISTINCT i.object_id) = 10 THEN 1 ELSE 0 END, CONCAT(COUNT(DISTINCT i.object_id), N'')
  FROM sys.indexes i JOIN sys.partition_schemes ps ON ps.data_space_id = i.data_space_id WHERE i.index_id IN (0, 1);
INSERT #r SELECT N'masked views = 4', CASE WHEN COUNT(*) = 4 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'')
  FROM sys.views v WHERE SCHEMA_NAME(v.schema_id) = N'mdm';
GO

-- Seed data (counts from the model's seed rows)
INSERT #r SELECT N'seed mdm.uom = 6', CASE WHEN COUNT(*) = 6 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.uom;
INSERT #r SELECT N'seed mdm.device_config = 3', CASE WHEN COUNT(*) = 3 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.device_config;
INSERT #r SELECT N'seed mdm.config_channel = 8', CASE WHEN COUNT(*) = 8 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.config_channel;
INSERT #r SELECT N'seed mdm.app_setting = 8', CASE WHEN COUNT(*) = 8 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.app_setting;
INSERT #r SELECT N'seed mdm.retention_policy = 10', CASE WHEN COUNT(*) = 10 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.retention_policy;
INSERT #r SELECT N'seed mdm.app_role = 6', CASE WHEN COUNT(*) = 6 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.app_role;
INSERT #r SELECT N'seed mdm.app_permission = 28', CASE WHEN COUNT(*) = 28 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.app_permission;
INSERT #r SELECT N'seed mdm.role_permission = 74', CASE WHEN COUNT(*) = 74 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'') FROM mdm.role_permission;
INSERT #r SELECT N'seed mdm.vee_rule = 11 (1 ACTIVE set)', IIF(COUNT(*) = 11 AND MIN(s.status) = N'ACTIVE', 1, 0), CONCAT(COUNT(*), N'') FROM mdm.vee_rule r JOIN mdm.vee_rule_set s ON s.id = r.rule_set_id;
INSERT #r SELECT N'seed mdm.interface_def = 5', IIF(COUNT(*) = 5, 1, 0), CONCAT(COUNT(*), N'') FROM mdm.interface_def;
INSERT #r SELECT N'seed mdm.tou_period = 3', IIF(COUNT(*) = 3, 1, 0), CONCAT(COUNT(*), N'') FROM mdm.tou_period;
INSERT #r SELECT N'retention disabled', CASE WHEN SUM(CASE WHEN is_enabled = 1 THEN 1 ELSE 0 END) = 0 THEN 1 ELSE 0 END, N'' FROM mdm.retention_policy;
INSERT #r SELECT N'role grants all PROPOSED', CASE WHEN SUM(CASE WHEN origin <> N'PROPOSED' THEN 1 ELSE 0 END) = 0 THEN 1 ELSE 0 END, N'' FROM mdm.role_permission;
INSERT #r SELECT N'time zone setting = Africa/Cairo', CASE WHEN MAX(setting_value) = N'Africa/Cairo' THEN 1 ELSE 0 END, MAX(setting_value)
  FROM mdm.app_setting WHERE setting_key = N'display.time_zone';
GO

-- Partitions: install range, idempotent re-run
EXEC mdm.usp_ensure_partitions '2026-11-25', '2026-12-15';
INSERT #r SELECT N'day boundaries (date) = 21', CASE WHEN COUNT(*) = 21 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'')
  FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id WHERE f.name = N'pf_mdms_day_date';
INSERT #r SELECT N'month boundaries (date) = 2', CASE WHEN COUNT(*) = 2 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'')
  FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id WHERE f.name = N'pf_mdms_month_date';
EXEC mdm.usp_ensure_partitions '2026-11-25', '2026-12-15';
INSERT #r SELECT N'ensure_partitions idempotent', CASE WHEN COUNT(*) = 21 THEN 1 ELSE 0 END, CONCAT(COUNT(*), N'')
  FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id WHERE f.name = N'pf_mdms_day_date';
BEGIN TRY EXEC mdm.usp_ensure_partitions '2026-12-15', '2026-11-25'; INSERT #r VALUES (N'invalid range rejected', 0, N'no error'); END TRY
BEGIN CATCH INSERT #r VALUES (N'invalid range rejected', CASE WHEN ERROR_NUMBER() = 50001 THEN 1 ELSE 0 END, ERROR_MESSAGE()); END CATCH;
GO

-- Least-privilege identities (users without login, one per role)
CREATE USER smoke_app WITHOUT LOGIN;   ALTER ROLE mdm_app ADD MEMBER smoke_app;
CREATE USER smoke_hes WITHOUT LOGIN;   ALTER ROLE hes_writer ADD MEMBER smoke_hes;
CREATE USER smoke_rep WITHOUT LOGIN;   ALTER ROLE mdm_reader ADD MEMBER smoke_rep;
GO

CREATE TABLE #p (usr sysname, obj sysname, perm sysname, expected bit);
INSERT #p VALUES
 (N'smoke_hes', N'hes.read_batch', N'INSERT', 1), (N'smoke_hes', N'hes.interval_read', N'INSERT', 1),
 (N'smoke_hes', N'hes.read_batch', N'DELETE', 0), (N'smoke_hes', N'mdm.device', N'SELECT', 0),
 (N'smoke_hes', N'mdm.interval_value', N'INSERT', 0),
 (N'smoke_app', N'hes.read_batch', N'UPDATE', 1), (N'smoke_app', N'hes.read_batch', N'DELETE', 0),
 (N'smoke_app', N'mdm.interval_value', N'INSERT', 1), (N'smoke_app', N'mdm.interval_value', N'DELETE', 0),
 (N'smoke_app', N'mdm.device', N'UPDATE', 1), (N'smoke_app', N'mdm.schema_version', N'SELECT', 1),
 (N'smoke_app', N'mdm.schema_version', N'INSERT', 0),
 (N'smoke_rep', N'mdm.account', N'SELECT', 0), (N'smoke_rep', N'mdm.v_account', N'SELECT', 1),
 (N'smoke_rep', N'mdm.app_user', N'SELECT', 0), (N'smoke_rep', N'mdm.v_app_user', N'SELECT', 1),
 (N'smoke_rep', N'mdm.measurement_day', N'SELECT', 1);
DECLARE @u sysname, @o sysname, @pm sysname, @e bit, @has int;
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT usr, obj, perm, expected FROM #p;
OPEN c; FETCH c INTO @u, @o, @pm, @e;
WHILE @@FETCH_STATUS = 0
BEGIN
    EXECUTE AS USER = @u;
    SET @has = HAS_PERMS_BY_NAME(@o, N'OBJECT', @pm);
    REVERT;
    INSERT #r VALUES (CONCAT(N'priv ', @u, N' ', @pm, N' ', @o, N' = ', IIF(@e = 1, N'yes', N'no')), IIF(@has = @e, 1, 0), CONCAT(N'has=', @has));
    FETCH c INTO @u, @o, @pm, @e;
END;
CLOSE c;
GO

-- Behaviour: HES writer lands a batch into a partition; back-dated partition via EXECUTE AS OWNER
EXECUTE AS USER = N'smoke_hes';
BEGIN TRY
    INSERT hes.read_batch (batch_ref, meter_no, read_date, corr_id) VALUES (N'SMOKE-1', N'M-0001', '2026-12-01', N'smoke-corr-1');
    DECLARE @bid bigint = SCOPE_IDENTITY();
    INSERT hes.interval_read (batch_id, read_date, channel_code, uom_code, seq_no, interval_start_utc, interval_minutes, value)
    VALUES (@bid, '2026-12-01', N'E_AI', N'kWh', 1, '2026-11-30T22:00:00', 15, 0.25);
    INSERT #r VALUES (N'hes_writer inserts batch + interval', 1, N'');
END TRY BEGIN CATCH INSERT #r VALUES (N'hes_writer inserts batch + interval', 0, ERROR_MESSAGE()); END CATCH;
BEGIN TRY DELETE hes.read_batch; INSERT #r VALUES (N'hes_writer DELETE denied', 0, N'no error'); END TRY
BEGIN CATCH INSERT #r VALUES (N'hes_writer DELETE denied', IIF(ERROR_NUMBER() = 229, 1, 0), ERROR_MESSAGE()); END CATCH;
BEGIN TRY DECLARE @n int = (SELECT COUNT(*) FROM mdm.device); INSERT #r VALUES (N'hes_writer cannot read mdm', 0, N'no error'); END TRY
BEGIN CATCH INSERT #r VALUES (N'hes_writer cannot read mdm', IIF(ERROR_NUMBER() = 229, 1, 0), ERROR_MESSAGE()); END CATCH;
REVERT;
GO
INSERT #r SELECT N'row landed in partition of 2026-12-01', IIF(COUNT(*) = 1 AND MIN($PARTITION.pf_mdms_day_date(read_date)) > 1, 1, 0),
       CONCAT(N'partition ', MIN($PARTITION.pf_mdms_day_date(read_date))) FROM hes.interval_read;
GO
EXECUTE AS USER = N'smoke_app';
BEGIN TRY EXEC mdm.usp_ensure_partitions '2026-10-01', '2026-10-01'; INSERT #r VALUES (N'mdm_app back-dates partitions (EXECUTE AS OWNER)', 1, N''); END TRY
BEGIN CATCH INSERT #r VALUES (N'mdm_app back-dates partitions (EXECUTE AS OWNER)', 0, ERROR_MESSAGE()); END CATCH;
BEGIN TRY DELETE mdm.interval_value; INSERT #r VALUES (N'mdm_app DELETE measurements denied', 0, N'no error'); END TRY
BEGIN CATCH INSERT #r VALUES (N'mdm_app DELETE measurements denied', IIF(ERROR_NUMBER() = 229, 1, 0), ERROR_MESSAGE()); END CATCH;
BEGIN TRY UPDATE mdm.retention_policy SET is_enabled = 1 WHERE keep_days IS NULL; INSERT #r VALUES (N'CHECK blocks retention without period', IIF(@@ROWCOUNT = 0, 1, 0), N'no error'); END TRY
BEGIN CATCH INSERT #r VALUES (N'CHECK blocks retention without period', IIF(ERROR_NUMBER() = 547, 1, 0), ERROR_MESSAGE()); END CATCH;
INSERT mdm.account (account_no, customer_name, phone, created_by) VALUES (N'A-SMOKE', N'Secret Name', N'0100', N'smoke');
REVERT;
GO
EXECUTE AS USER = N'smoke_rep';
INSERT #r SELECT N'reporter sees account with PII masked', IIF(COUNT(*) = 1 AND MAX(customer_name) IS NULL AND MAX(phone) IS NULL, 1, 0), CONCAT(COUNT(*), N' rows') FROM mdm.v_account;
REVERT;
GO
INSERT #r SELECT N'back-dated day boundary 2026-10-01 exists', IIF(COUNT(*) = 1, 1, 0), N''
  FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id
 WHERE f.name = N'pf_mdms_day_date' AND CAST(v.value AS date) = '2026-10-01';
GO

-- M1b guarantees: four-eyes rule and append-only audit
EXECUTE AS USER = N'smoke_app';
BEGIN TRY
    INSERT mdm.app_user (username, display_name) VALUES (N'smoke-4eyes', N'S');
    DECLARE @u bigint = SCOPE_IDENTITY();
    INSERT mdm.device (meter_no, service_type, device_config_id, manufacturer, model, serial_no) SELECT N'EM-SMOKE', N'E', id, N'm', N'm', N'S-SMOKE' FROM mdm.device_config WHERE code = N'ELEC-1P';
    DECLARE @dv bigint = SCOPE_IDENTITY();
    BEGIN TRY
        INSERT mdm.remote_command (command_no, device_id, meter_no, command_type, reason, requested_by_user_id, requested_by, approved_by_user_id, expires_at_utc)
        VALUES (N'CMD-SMOKE', @dv, N'EM-SMOKE', N'DISCONNECT', N's', @u, N's', @u, SYSUTCDATETIME());
        INSERT #r VALUES (N'four-eyes CHECK rejects self-approval', 0, N'no error');
    END TRY BEGIN CATCH INSERT #r VALUES (N'four-eyes CHECK rejects self-approval', IIF(ERROR_NUMBER() = 547, 1, 0), ERROR_MESSAGE()); END CATCH;
END TRY BEGIN CATCH INSERT #r VALUES (N'four-eyes setup', 0, ERROR_MESSAGE()); END CATCH;
BEGIN TRY
    INSERT mdm.audit_log (username, action, entity_type, chain_id, chain_seq, row_hash) VALUES (N's', N'TEST', N't', N'smoke', 1, N'x');
    INSERT #r VALUES (N'app inserts audit row', 1, N'');
END TRY BEGIN CATCH INSERT #r VALUES (N'app inserts audit row', 0, ERROR_MESSAGE()); END CATCH;
BEGIN TRY UPDATE mdm.audit_log SET note = N'tamper'; INSERT #r VALUES (N'audit UPDATE denied', 0, N'no error'); END TRY
BEGIN CATCH INSERT #r VALUES (N'audit UPDATE denied', IIF(ERROR_NUMBER() = 229, 1, 0), ERROR_MESSAGE()); END CATCH;
BEGIN TRY DELETE mdm.audit_log; INSERT #r VALUES (N'audit DELETE denied', 0, N'no error'); END TRY
BEGIN CATCH INSERT #r VALUES (N'audit DELETE denied', IIF(ERROR_NUMBER() = 229, 1, 0), ERROR_MESSAGE()); END CATCH;
REVERT;
GO

SELECT CONCAT(IIF(ok = 1, N'PASS  ', N'FAIL  '), name, IIF(ok = 1, N'', N'  -- ' + detail)) FROM #r ORDER BY id;
DECLARE @f int = (SELECT COUNT(*) FROM #r WHERE ok = 0), @t int = (SELECT COUNT(*) FROM #r);
PRINT CONCAT(@t - @f, N'/', @t, N' checks passed');
IF @f > 0 RAISERROR (N'%d smoke check(s) failed', 16, 1, @f);
