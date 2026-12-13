-- Advansys MDMS - 01_schemas_and_roles.sql (SQL Server)
-- Schemas and database roles.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

IF SCHEMA_ID(N'hes') IS NULL EXEC (N'CREATE SCHEMA hes');
GO

IF SCHEMA_ID(N'mdm') IS NULL EXEC (N'CREATE SCHEMA mdm');
GO

IF DATABASE_PRINCIPAL_ID(N'mdm_app') IS NULL CREATE ROLE mdm_app;
GO

IF DATABASE_PRINCIPAL_ID(N'hes_writer') IS NULL CREATE ROLE hes_writer;
GO

IF DATABASE_PRINCIPAL_ID(N'mdm_reader') IS NULL CREATE ROLE mdm_reader;
GO

CREATE PARTITION FUNCTION pf_mdms_day_date (date) AS RANGE RIGHT FOR VALUES ();
GO

CREATE PARTITION SCHEME ps_mdms_day_date AS PARTITION pf_mdms_day_date ALL TO ([PRIMARY]);
GO

CREATE PARTITION FUNCTION pf_mdms_day_ts (datetime2(3)) AS RANGE RIGHT FOR VALUES ();
GO

CREATE PARTITION SCHEME ps_mdms_day_ts AS PARTITION pf_mdms_day_ts ALL TO ([PRIMARY]);
GO

CREATE PARTITION FUNCTION pf_mdms_month_date (date) AS RANGE RIGHT FOR VALUES ();
GO

CREATE PARTITION SCHEME ps_mdms_month_date AS PARTITION pf_mdms_month_date ALL TO ([PRIMARY]);
GO

CREATE PARTITION FUNCTION pf_mdms_month_ts (datetime2(3)) AS RANGE RIGHT FOR VALUES ();
GO

CREATE PARTITION SCHEME ps_mdms_month_ts AS PARTITION pf_mdms_month_ts ALL TO ([PRIMARY]);
GO
