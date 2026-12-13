-- Advansys MDMS - 03_partitions.sql (SQL Server)
-- Partition maintenance.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

-- Adds missing boundaries for every day/month touching [@from, @to] to each partition function.
-- EXECUTE AS OWNER so the application role can create partitions for back-dated data.
CREATE PROCEDURE mdm.usp_ensure_partitions @from date, @to date
WITH EXECUTE AS OWNER
AS
BEGIN
    SET NOCOUNT ON;
    IF @from IS NULL OR @to IS NULL OR @to < @from OR DATEDIFF(day, @from, @to) > 1100
        THROW 50001, N'usp_ensure_partitions: invalid range', 1;
    DECLARE @lock int;
    EXEC @lock = sp_getapplock @Resource = N'advansys_mdms_partitions', @LockMode = N'Exclusive', @LockOwner = N'Session', @LockTimeout = 60000;
    IF @lock < 0 THROW 50002, N'usp_ensure_partitions: lock not acquired', 1;
    BEGIN TRY
        DECLARE @d date, @sql nvarchar(max);
        SET @d = @from;
        WHILE @d <= @to
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id
                            WHERE f.name = N'pf_mdms_day_date' AND CAST(v.value AS date) = @d)
            BEGIN
                ALTER PARTITION SCHEME ps_mdms_day_date NEXT USED [PRIMARY];
                SET @sql = N'ALTER PARTITION FUNCTION pf_mdms_day_date() SPLIT RANGE (' + QUOTENAME(CONVERT(nvarchar(30), @d, 126), '''') + N')';
                EXEC (@sql);
            END;
            SET @d = DATEADD(day, 1, @d);
        END;
        SET @d = @from;
        WHILE @d <= @to
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id
                            WHERE f.name = N'pf_mdms_day_ts' AND CAST(v.value AS datetime2(3)) = CAST(@d AS datetime2(3)))
            BEGIN
                ALTER PARTITION SCHEME ps_mdms_day_ts NEXT USED [PRIMARY];
                SET @sql = N'ALTER PARTITION FUNCTION pf_mdms_day_ts() SPLIT RANGE (' + QUOTENAME(CONVERT(nvarchar(30), CAST(@d AS datetime2(3)), 126), '''') + N')';
                EXEC (@sql);
            END;
            SET @d = DATEADD(day, 1, @d);
        END;
        SET @d = DATEFROMPARTS(YEAR(@from), MONTH(@from), 1);
        WHILE @d <= @to
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id
                            WHERE f.name = N'pf_mdms_month_date' AND CAST(v.value AS date) = @d)
            BEGIN
                ALTER PARTITION SCHEME ps_mdms_month_date NEXT USED [PRIMARY];
                SET @sql = N'ALTER PARTITION FUNCTION pf_mdms_month_date() SPLIT RANGE (' + QUOTENAME(CONVERT(nvarchar(30), @d, 126), '''') + N')';
                EXEC (@sql);
            END;
            SET @d = DATEADD(month, 1, @d);
        END;
        SET @d = DATEFROMPARTS(YEAR(@from), MONTH(@from), 1);
        WHILE @d <= @to
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM sys.partition_range_values v JOIN sys.partition_functions f ON f.function_id = v.function_id
                            WHERE f.name = N'pf_mdms_month_ts' AND CAST(v.value AS datetime2(3)) = CAST(@d AS datetime2(3)))
            BEGIN
                ALTER PARTITION SCHEME ps_mdms_month_ts NEXT USED [PRIMARY];
                SET @sql = N'ALTER PARTITION FUNCTION pf_mdms_month_ts() SPLIT RANGE (' + QUOTENAME(CONVERT(nvarchar(30), CAST(@d AS datetime2(3)), 126), '''') + N')';
                EXEC (@sql);
            END;
            SET @d = DATEADD(month, 1, @d);
        END;
    END TRY
    BEGIN CATCH
        EXEC sp_releaseapplock @Resource = N'advansys_mdms_partitions', @LockOwner = N'Session';
        THROW;
    END CATCH;
    EXEC sp_releaseapplock @Resource = N'advansys_mdms_partitions', @LockOwner = N'Session';
END;
GO
