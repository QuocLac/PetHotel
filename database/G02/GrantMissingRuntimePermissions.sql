-- GO-G02-ONEPASS-01: execute as the authorized setup identity only.
-- Four missing object permissions; preserves every existing permission.
SET NOCOUNT ON;
IF DB_NAME() <> N'PetHotel' OR NOT EXISTS
 (SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid='53a98005-ef14-4f87-b41d-4aab688ae9d7')
 THROW 51000, 'Wrong Development database.', 1;
IF DATABASE_PRINCIPAL_ID(N'pethotel_app') IS NULL OR ORIGINAL_LOGIN()=N'pethotel_app'
 THROW 51000, 'Existing runtime and authorized setup identity required.', 1;
DECLARE @insertSupport int, @updateSupport int, @selectNotification int, @insertNotification int;
EXECUTE AS USER=N'pethotel_app';
SELECT @insertSupport=HAS_PERMS_BY_NAME(N'dbo.SupportRequest',N'OBJECT',N'INSERT'),
 @updateSupport=HAS_PERMS_BY_NAME(N'dbo.SupportRequest',N'OBJECT',N'UPDATE'),
 @selectNotification=HAS_PERMS_BY_NAME(N'dbo.InAppNotification',N'OBJECT',N'SELECT'),
 @insertNotification=HAS_PERMS_BY_NAME(N'dbo.InAppNotification',N'OBJECT',N'INSERT');
REVERT;
IF @insertSupport IS NULL OR @updateSupport IS NULL OR @selectNotification IS NULL OR @insertNotification IS NULL
 THROW 51000, 'Required objects missing.', 1;
IF @insertSupport=0 GRANT INSERT ON OBJECT::dbo.SupportRequest TO pethotel_app;
IF @updateSupport=0 GRANT UPDATE ON OBJECT::dbo.SupportRequest TO pethotel_app;
IF @selectNotification=0 GRANT SELECT ON OBJECT::dbo.InAppNotification TO pethotel_app;
IF @insertNotification=0 GRANT INSERT ON OBJECT::dbo.InAppNotification TO pethotel_app;
SELECT N'dbo.SupportRequest INSERT' AS Permission, @insertSupport AS WasPresent UNION ALL
 SELECT N'dbo.SupportRequest UPDATE', @updateSupport UNION ALL
 SELECT N'dbo.InAppNotification SELECT', @selectNotification UNION ALL
 SELECT N'dbo.InAppNotification INSERT', @insertNotification;
