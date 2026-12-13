-- Advansys MDMS - 01_schemas_and_roles.sql (PostgreSQL)
-- Schemas and database roles.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

CREATE SCHEMA hes;
-- @@batch

CREATE SCHEMA mdm;
-- @@batch

-- Roles are cluster-wide in PostgreSQL; created only when missing.
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'mdm_app') THEN
        CREATE ROLE mdm_app NOLOGIN;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'hes_writer') THEN
        CREATE ROLE hes_writer NOLOGIN;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'mdm_reader') THEN
        CREATE ROLE mdm_reader NOLOGIN;
    END IF;
END
$$;
-- @@batch

COMMENT ON ROLE mdm_app IS 'MDMS API and worker: read/write mdm, read and status-update hes, insert hes uploads.';
-- @@batch

COMMENT ON ROLE hes_writer IS 'HES or simulator: write the hes landing schema only.';
-- @@batch

COMMENT ON ROLE mdm_reader IS 'Reporting: read mdm without personal data (masked views).';
-- @@batch
