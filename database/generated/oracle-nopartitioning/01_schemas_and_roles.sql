-- Advansys MDMS - 01_schemas_and_roles.sql (Oracle, without partitioning)
-- Schemas and database roles.
-- GENERATED from database/model/MdmsModel.cs by Advansys.Mdms.DbTool. Do not edit by hand:
-- change the model and run `dotnet run --project database/tools/Advansys.Mdms.DbTool -- generate`.
-- Model version: 0.2.0-m1b

DECLARE n NUMBER;
BEGIN
    SELECT COUNT(*) INTO n FROM dba_users WHERE username = 'HES';
    IF n = 0 THEN
        EXECUTE IMMEDIATE 'CREATE USER hes NO AUTHENTICATION QUOTA UNLIMITED ON USERS';
    END IF;
END;
/

DECLARE n NUMBER;
BEGIN
    SELECT COUNT(*) INTO n FROM dba_users WHERE username = 'MDM';
    IF n = 0 THEN
        EXECUTE IMMEDIATE 'CREATE USER mdm NO AUTHENTICATION QUOTA UNLIMITED ON USERS';
    END IF;
END;
/

DECLARE n NUMBER;
BEGIN
    SELECT COUNT(*) INTO n FROM dba_roles WHERE role = 'MDM_APP';
    IF n = 0 THEN
        EXECUTE IMMEDIATE 'CREATE ROLE mdm_app';
    END IF;
END;
/

DECLARE n NUMBER;
BEGIN
    SELECT COUNT(*) INTO n FROM dba_roles WHERE role = 'HES_WRITER';
    IF n = 0 THEN
        EXECUTE IMMEDIATE 'CREATE ROLE hes_writer';
    END IF;
END;
/

DECLARE n NUMBER;
BEGIN
    SELECT COUNT(*) INTO n FROM dba_roles WHERE role = 'MDM_READER';
    IF n = 0 THEN
        EXECUTE IMMEDIATE 'CREATE ROLE mdm_reader';
    END IF;
END;
/
