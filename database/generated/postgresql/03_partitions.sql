-- Advansys MDMS - 03_partitions.sql (PostgreSQL)
-- Partition maintenance.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

-- Creates missing partitions of the hes tables for every day/month touching [p_from, p_to].
-- Partitions are named <table>_pYYYYMMDD (daily) or <table>_pYYYYMM (monthly). Timestamp
-- partitions use UTC day boundaries; date partitions use the local business date.
-- SECURITY DEFINER so writers can create partitions for back-dated data without owner rights;
-- an advisory lock serialises concurrent callers. Returns the number of partitions created.
CREATE FUNCTION hes.ensure_partitions(p_from date, p_to date)
RETURNS integer
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = pg_catalog, pg_temp
AS $fn$
DECLARE
    r record;
    d date;
    d_end date;
    pname text;
    created integer := 0;
BEGIN
    IF p_from IS NULL OR p_to IS NULL OR p_to < p_from THEN
        RAISE EXCEPTION 'ensure_partitions: invalid range % to %', p_from, p_to;
    END IF;
    IF p_to - p_from > 1100 THEN
        RAISE EXCEPTION 'ensure_partitions: range longer than 1100 days';
    END IF;
    PERFORM pg_advisory_xact_lock(hashtext('advansys_mdms_partitions'));
    FOR r IN SELECT * FROM (VALUES ('read_batch', 'MONTH', false),
                   ('interval_read', 'DAY', false),
                   ('register_read', 'MONTH', false)) AS t(tbl, grain, is_ts) LOOP
        d := CASE WHEN r.grain = 'MONTH' THEN date_trunc('month', p_from)::date ELSE p_from END;
        WHILE d <= p_to LOOP
            d_end := CASE WHEN r.grain = 'MONTH' THEN (d + interval '1 month')::date ELSE d + 1 END;
            pname := r.tbl || '_p' || CASE WHEN r.grain = 'MONTH' THEN to_char(d, 'YYYYMM') ELSE to_char(d, 'YYYYMMDD') END;
            IF NOT EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                            WHERE n.nspname = 'hes' AND c.relname = pname) THEN
                IF r.is_ts THEN
                    EXECUTE format('CREATE TABLE hes.%I PARTITION OF hes.%I FOR VALUES FROM (%L) TO (%L)',
                                   pname, r.tbl, to_char(d, 'YYYY-MM-DD') || ' 00:00:00+00', to_char(d_end, 'YYYY-MM-DD') || ' 00:00:00+00');
                ELSE
                    EXECUTE format('CREATE TABLE hes.%I PARTITION OF hes.%I FOR VALUES FROM (%L) TO (%L)',
                                   pname, r.tbl, d, d_end);
                END IF;
                created := created + 1;
            END IF;
            d := d_end;
        END LOOP;
    END LOOP;
    RETURN created;
END
$fn$;
-- @@batch

REVOKE ALL ON FUNCTION hes.ensure_partitions(date, date) FROM PUBLIC;
-- @@batch

-- Creates missing partitions of the mdm tables for every day/month touching [p_from, p_to].
-- Partitions are named <table>_pYYYYMMDD (daily) or <table>_pYYYYMM (monthly). Timestamp
-- partitions use UTC day boundaries; date partitions use the local business date.
-- SECURITY DEFINER so writers can create partitions for back-dated data without owner rights;
-- an advisory lock serialises concurrent callers. Returns the number of partitions created.
CREATE FUNCTION mdm.ensure_partitions(p_from date, p_to date)
RETURNS integer
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = pg_catalog, pg_temp
AS $fn$
DECLARE
    r record;
    d date;
    d_end date;
    pname text;
    created integer := 0;
BEGIN
    IF p_from IS NULL OR p_to IS NULL OR p_to < p_from THEN
        RAISE EXCEPTION 'ensure_partitions: invalid range % to %', p_from, p_to;
    END IF;
    IF p_to - p_from > 1100 THEN
        RAISE EXCEPTION 'ensure_partitions: range longer than 1100 days';
    END IF;
    PERFORM pg_advisory_xact_lock(hashtext('advansys_mdms_partitions'));
    FOR r IN SELECT * FROM (VALUES ('imd', 'MONTH', false),
                   ('measurement_day', 'MONTH', false),
                   ('interval_value', 'DAY', true),
                   ('interval_change', 'MONTH', true),
                   ('register_value', 'MONTH', false),
                   ('interface_message', 'MONTH', true),
                   ('audit_log', 'MONTH', true)) AS t(tbl, grain, is_ts) LOOP
        d := CASE WHEN r.grain = 'MONTH' THEN date_trunc('month', p_from)::date ELSE p_from END;
        WHILE d <= p_to LOOP
            d_end := CASE WHEN r.grain = 'MONTH' THEN (d + interval '1 month')::date ELSE d + 1 END;
            pname := r.tbl || '_p' || CASE WHEN r.grain = 'MONTH' THEN to_char(d, 'YYYYMM') ELSE to_char(d, 'YYYYMMDD') END;
            IF NOT EXISTS (SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                            WHERE n.nspname = 'mdm' AND c.relname = pname) THEN
                IF r.is_ts THEN
                    EXECUTE format('CREATE TABLE mdm.%I PARTITION OF mdm.%I FOR VALUES FROM (%L) TO (%L)',
                                   pname, r.tbl, to_char(d, 'YYYY-MM-DD') || ' 00:00:00+00', to_char(d_end, 'YYYY-MM-DD') || ' 00:00:00+00');
                ELSE
                    EXECUTE format('CREATE TABLE mdm.%I PARTITION OF mdm.%I FOR VALUES FROM (%L) TO (%L)',
                                   pname, r.tbl, d, d_end);
                END IF;
                created := created + 1;
            END IF;
            d := d_end;
        END LOOP;
    END LOOP;
    RETURN created;
END
$fn$;
-- @@batch

REVOKE ALL ON FUNCTION mdm.ensure_partitions(date, date) FROM PUBLIC;
-- @@batch

-- Lists existing partitions with their bounds; used by maintenance and verification.
CREATE VIEW mdm.v_partition AS
SELECT pn.nspname AS schema_name,
       pc.relname AS table_name,
       c.relname AS partition_name,
       pg_get_expr(c.relpartbound, c.oid) AS bounds
  FROM pg_inherits i
  JOIN pg_class c ON c.oid = i.inhrelid
  JOIN pg_class pc ON pc.oid = i.inhparent
  JOIN pg_namespace pn ON pn.oid = pc.relnamespace
 WHERE pn.nspname IN ('hes', 'mdm')
   AND c.relkind IN ('r', 'p');  -- table partitions only; pg_inherits also links index partitions
-- @@batch

-- Drops ONE partition, and only when mdm.partition_archive holds a VERIFIED archive of exactly that
-- partition. A failed or missing archive can never lead to deletion. SECURITY DEFINER so the application
-- role can run retention without owning the tables; it cannot drop anything else.
CREATE FUNCTION mdm.drop_archived_partition(p_table text, p_partition text)
RETURNS void
LANGUAGE plpgsql
SECURITY DEFINER
SET search_path = pg_catalog, pg_temp
AS $fn$
DECLARE
    v_schema text := split_part(p_table, '.', 1);
    v_parent text := split_part(p_table, '.', 2);
    v_archive bigint;
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_inherits i
          JOIN pg_class c ON c.oid = i.inhrelid
          JOIN pg_class pc ON pc.oid = i.inhparent
          JOIN pg_namespace pn ON pn.oid = pc.relnamespace
         WHERE pn.nspname = v_schema AND pc.relname = v_parent AND c.relname = p_partition AND c.relkind = 'r') THEN
        RAISE EXCEPTION 'drop_archived_partition: % is not a partition of %', p_partition, p_table;
    END IF;
    SELECT id INTO v_archive FROM mdm.partition_archive
     WHERE table_name = p_table AND partition_name = p_partition AND status = 'VERIFIED'
     ORDER BY finished_at_utc DESC LIMIT 1;
    IF v_archive IS NULL THEN
        RAISE EXCEPTION 'drop_archived_partition: no VERIFIED archive for %.% - refusing to drop', p_table, p_partition;
    END IF;
    EXECUTE format('DROP TABLE %I.%I', v_schema, p_partition);
    UPDATE mdm.partition_archive SET status = 'DROPPED' WHERE id = v_archive;
END
$fn$;
-- @@batch

REVOKE ALL ON FUNCTION mdm.drop_archived_partition(text, text) FROM PUBLIC;
-- @@batch
