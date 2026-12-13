-- Advansys MDMS - 03_partitions.sql (Oracle, without partitioning)
-- Partition maintenance.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

CREATE OR REPLACE PROCEDURE mdm.ensure_partitions(p_from IN DATE, p_to IN DATE) AUTHID DEFINER AS
BEGIN
    -- Non-partitioned variant: retention uses batched deletes (to be implemented with archiving).
    NULL;
END;
/
