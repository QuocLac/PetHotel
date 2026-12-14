/* ============================================================================
 * PetHotel — Runtime Least-Privilege SQL Server ACL Baseline (DBA-001 v1.1)
 * Target Database : PetHotel_Staging (SQL Server 2022)
 * Runtime User    : [pethotel_staging_app] (provisioned externally; NO secrets/passwords)
 * Partition       : G1 (6) + G2 (16) + G3a (54) + G3b (1) + G4 (11) = 88 dbo tables
 *                   + dbo.__EFMigrationsHistory (SELECT-only)
 * Convergence     : Strips ALL database role memberships (fixed & custom/nested)
 *                   of [pethotel_staging_app], revokes ALL prior direct grants/denies
 *                   (including column-level & security/metadata grants) on
 *                   [pethotel_staging_app], fails closed without mutating foreign
 *                   principals ([public], [guest], custom roles, or ownership),
 *                   rejects grant-option/outgoing permission chains before any
 *                   ACL mutation, applies canonical table/column ACLs, and executes an
 *                   in-transaction post-apply catalog + effective permission
 *                   audit before COMMIT.
 * ============================================================================ */

SET NOCOUNT ON;
IF DB_NAME() <> N'PetHotel_Staging'
    THROW 51000, 'Refusing to change permissions outside PetHotel_Staging.', 1;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

DECLARE @AppPrincipalId int = DATABASE_PRINCIPAL_ID(N'pethotel_staging_app');
IF @AppPrincipalId IS NULL
BEGIN
    THROW 51001, 'Runtime database user [pethotel_staging_app] does not exist in the current database. Provision login/user externally before running GrantMyPetStagingRuntime.sql.', 1;
END;

-- Validate [pethotel_staging_app] is an ordinary user principal (not dbo/guest/sys/role)
IF NOT EXISTS (
    SELECT 1
    FROM sys.database_principals AS dp
    WHERE dp.principal_id = @AppPrincipalId
      AND dp.principal_id > 4
      AND dp.type IN ('S', 'U', 'E')
)
BEGIN
    THROW 51002, 'Security violation: [pethotel_staging_app] must be a dedicated standard user principal (not dbo, guest, system principal, or database role).', 1;
END;

-- Fail closed if [pethotel_staging_app] maps to sa, any server role member (including sysadmin),
-- or a login holding server-level permissions beyond CONNECT SQL (when visible to executor)
IF EXISTS (
    SELECT 1
    FROM sys.database_principals AS dp
    INNER JOIN sys.server_principals AS sp ON dp.sid = sp.sid
    WHERE dp.principal_id = @AppPrincipalId
      AND (
          sp.principal_id = 1
          OR IS_SRVROLEMEMBER('sysadmin', sp.name) = 1
          OR IS_SRVROLEMEMBER('securityadmin', sp.name) = 1
          OR IS_SRVROLEMEMBER('serveradmin', sp.name) = 1
          OR IS_SRVROLEMEMBER('setupadmin', sp.name) = 1
          OR IS_SRVROLEMEMBER('processadmin', sp.name) = 1
          OR IS_SRVROLEMEMBER('diskadmin', sp.name) = 1
          OR IS_SRVROLEMEMBER('dbcreator', sp.name) = 1
          OR IS_SRVROLEMEMBER('bulkadmin', sp.name) = 1
          OR EXISTS (
              SELECT 1
              FROM sys.server_role_members AS srm
              WHERE srm.member_principal_id = sp.principal_id
          )
          OR EXISTS (
              SELECT 1
              FROM sys.server_permissions AS spm
              WHERE spm.grantee_principal_id = sp.principal_id
                  AND spm.state IN ('G', 'W')
                  AND spm.permission_name <> N'CONNECT SQL'
          )
      )
)
BEGIN
    THROW 51002, 'Security violation: [pethotel_staging_app] mapped server login holds server role membership or excess server-level permissions.', 1;
END;

-- Fail closed (without altering ownership) if [pethotel_staging_app] owns database, schemas, roles, objects, types, keys, or certificates
IF EXISTS (
    SELECT 1
    FROM sys.databases AS d
    INNER JOIN sys.database_principals AS dp ON d.owner_sid = dp.sid
    WHERE d.database_id = DB_ID()
      AND dp.principal_id = @AppPrincipalId
)
OR EXISTS (SELECT 1 FROM sys.schemas WHERE principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.database_principals WHERE owning_principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.objects WHERE principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.types WHERE principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.xml_schema_collections WHERE principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.assemblies WHERE principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.symmetric_keys WHERE principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.asymmetric_keys WHERE principal_id = @AppPrincipalId)
OR EXISTS (SELECT 1 FROM sys.certificates WHERE principal_id = @AppPrincipalId)
BEGIN
    THROW 51005, 'Security violation: [pethotel_staging_app] owns one or more database securables, schemas, or roles. Reassign ownership externally before applying runtime ACLs.', 1;
END;

-- Fail closed (WITHOUT modifying [public] or [guest]) if [public] or [guest] holds excess grants
-- that [pethotel_staging_app] would implicitly inherit on database, schema, user objects, or columns
IF EXISTS (
    SELECT 1
    FROM sys.database_permissions AS p
    INNER JOIN sys.database_principals AS dp ON p.grantee_principal_id = dp.principal_id
    WHERE dp.name IN (N'public', N'guest')
      AND p.state IN ('G', 'W')
      AND NOT (
          dp.name = N'public'
          AND p.state = 'G'
          AND (
              (p.class = 1 AND OBJECTPROPERTY(p.major_id, 'IsMSShipped') = 1)
              OR (
                  p.class = 0
                  AND p.permission_name IN (
                      N'VIEW ANY COLUMN MASTER KEY DEFINITION',
                      N'VIEW ANY COLUMN ENCRYPTION KEY DEFINITION'
                  )
              )
          )
      )
)
BEGIN
    THROW 51006, 'Security violation: [public] or [guest] holds excess database/schema/object/column grants. Remediate foreign principal grants externally; GrantMyPetStagingRuntime.sql will not mutate [public] or [guest].', 1;
END;

DECLARE @ExpectedPermissions TABLE (
    TableName sysname NOT NULL PRIMARY KEY,
    AclGroup  varchar(8) NOT NULL
);

INSERT INTO @ExpectedPermissions (TableName, AclGroup)
VALUES
    -- G1 (6 tables): SELECT-only; DENY INSERT, UPDATE, DELETE
    (N'BootstrapState',            'G1'),
    (N'RoomCapacityEvent',         'G1'),
    (N'AspNetRoles',               'G1'),
    (N'AspNetRoleClaims',          'G1'),
    (N'HotelProfileSetting',       'G1'),
    (N'PolicyFaqEntry',            'G1'),

    -- G2 (16 tables): Append-only rows - GRANT SELECT, INSERT; DENY UPDATE, DELETE
    (N'UserConsentRecord',         'G2'),
    (N'AuditLog',                  'G2'),
    (N'BookingStatusHistory',      'G2'),
    (N'HealthIncidentActionLog',   'G2'),
    (N'GroomingEvent',              'G2'),
    (N'GroomingChargeAdjustment',   'G2'),
    (N'ReviewMedia',               'G2'),
    (N'ReviewRevisionMedia',       'G2'),
    (N'ReviewSupportLink',         'G2'),
    (N'SupportMessage',            'G2'),
    (N'BusinessPriceTarget',       'G2'),
    (N'CatalogRateRevision',       'G2'),
    (N'OperatingCost',             'G2'),
    (N'OperatingCostPayment',      'G2'),
    (N'RecurringCostPlan',         'G2'),
    (N'ClosedCostMonth',           'G2'),

    -- G3b (1 table): GRANT SELECT, INSERT + 4-column UPDATE only; DENY DELETE & immutable column UPDATE
    (N'PaymentWebhookInbox',       'G3b'),

    -- G4 (11 tables): Controlled hard-delete join / night-hold / room-night-ownership tables
    (N'AspNetUserRoles',           'G4'),
    (N'AspNetUserLogins',          'G4'),
    (N'AspNetUserTokens',          'G4'),
    (N'AspNetUserClaims',          'G4'),
    (N'RoomTypeAmenity',           'G4'),
    (N'RoomTypeAddon',             'G4'),
    (N'RoomAllocationNight',       'G4'),
    (N'RoomNightOwnership',        'G4'),
    (N'GroomingCapability',         'G4'),
    (N'GroomingPackageItem',        'G4'),
    (N'GroomingShift',              'G4'),

    -- G3a (54 tables): Standard state-machine business tables - GRANT SELECT, INSERT, UPDATE; DENY DELETE
    (N'AspNetUsers',               'G3a'),
    (N'CustomerProfile',           'G3a'),
    (N'StaffProfile',              'G3a'),
    (N'EmergencyContact',          'G3a'),
    (N'Pet',                       'G3a'),
    (N'PetHealthProfile',          'G3a'),
    (N'PetMedicationInstruction',  'G3a'),
    (N'PetVaccination',            'G3a'),
    (N'RoomType',                  'G3a'),
    (N'Amenity',                   'G3a'),
    (N'RoomTypeMedia',             'G3a'),
    (N'Room',                      'G3a'),
    (N'RoomMaintenanceBlock',      'G3a'),
    (N'RoomPricingTier',           'G3a'),
    (N'AddonService',              'G3a'),
    (N'SurchargeRule',             'G3a'),
    (N'Booking',                   'G3a'),
    (N'BookingPetItem',            'G3a'),
    (N'BookingAddonItem',          'G3a'),
    (N'BookingChargeLine',         'G3a'),
    (N'RoomAllocation',            'G3a'),
    (N'BookingChangeRequest',      'G3a'),
    (N'StayRecord',                'G3a'),
    (N'StayBelongingItem',         'G3a'),
    (N'CareLog',                   'G3a'),
    (N'HealthIncident',            'G3a'),
    (N'StayMediaAttachment',       'G3a'),
    (N'PromotionCode',             'G3a'),
    (N'PromotionRedemption',       'G3a'),
    (N'BusinessPriceProgram',      'G3a'),
    (N'PaymentTransaction',        'G3a'),
    (N'RefundTransaction',         'G3a'),
    (N'ReconciliationRecord',      'G3a'),
    (N'ReconciliationItem',        'G3a'),
    (N'MediaAsset',                'G3a'),
    (N'InAppNotification',         'G3a'),
    (N'EmailDispatchLog',          'G3a'),
    (N'SupportRequest',            'G3a'),
    (N'SupportConversationRead',   'G3a'),
    (N'StayReview',                'G3a'),
    (N'GroomingReview',            'G3a'),
    (N'ReviewRevision',            'G3a'),
    (N'ReviewInvitation',          'G3a'),
    (N'ReviewReport',              'G3a'),
    (N'PetPhoto',                  'G3a'),
    (N'GroomingAppointment',       'G3a'),
    (N'GroomingCategory',          'G3a'),
    (N'GroomingLine',              'G3a'),
    (N'GroomingPayment',           'G3a'),
    (N'GroomingPhoto',             'G3a'),
    (N'GroomingRate',              'G3a'),
    (N'GroomingService',           'G3a'),
    (N'VnPaySandboxPayment',       'G3a'),
    (N'VnPaySandboxRefund',        'G3a');

-- Verify all expected dbo tables exist
IF EXISTS (
    SELECT 1
    FROM @ExpectedPermissions AS ep
    LEFT JOIN sys.tables AS t
        ON t.name = ep.TableName
       AND t.schema_id = SCHEMA_ID(N'dbo')
       AND t.is_ms_shipped = 0
    WHERE t.object_id IS NULL
)
BEGIN
    DECLARE @MissingTables nvarchar(2000) = (
        SELECT STRING_AGG(ep.TableName, N', ')
        FROM @ExpectedPermissions AS ep
        LEFT JOIN sys.tables AS t
            ON t.name = ep.TableName
           AND t.schema_id = SCHEMA_ID(N'dbo')
           AND t.is_ms_shipped = 0
        WHERE t.object_id IS NULL
    );
    DECLARE @MissingMsg nvarchar(2048) = CONCAT(N'Cannot apply GrantMyPetStagingRuntime.sql — missing dbo tables: ', @MissingTables);
    THROW 51003, @MissingMsg, 1;
END;

-- Fail closed if dbo contains tables outside the expected set and __EFMigrationsHistory
IF EXISTS (
    SELECT 1
    FROM sys.tables AS t
    LEFT JOIN @ExpectedPermissions AS ep ON ep.TableName = t.name
    WHERE t.schema_id = SCHEMA_ID(N'dbo')
      AND t.is_ms_shipped = 0
      AND t.name <> N'__EFMigrationsHistory'
      AND ep.TableName IS NULL
)
BEGIN
    DECLARE @UnexpectedTables nvarchar(2000) = (
        SELECT STRING_AGG(t.name, N', ')
        FROM sys.tables AS t
        LEFT JOIN @ExpectedPermissions AS ep ON ep.TableName = t.name
        WHERE t.schema_id = SCHEMA_ID(N'dbo')
          AND t.is_ms_shipped = 0
          AND t.name <> N'__EFMigrationsHistory'
          AND ep.TableName IS NULL
    );
    DECLARE @UnexpectedMsg nvarchar(2048) = CONCAT(N'Cannot apply GrantMyPetStagingRuntime.sql — unclassified dbo tables detected: ', @UnexpectedTables);
    THROW 51004, @UnexpectedMsg, 1;
END;

-- Fail closed if [pethotel_staging_app] holds an unsupported exotic securable-class permission
IF EXISTS (
    SELECT 1
    FROM sys.database_permissions AS p
    WHERE p.grantee_principal_id = @AppPrincipalId
      AND p.class NOT IN (0, 1, 3, 4, 6, 24, 25, 26)
)
BEGIN
    THROW 51007, 'Security violation: [pethotel_staging_app] holds unsupported securable-class permissions in sys.database_permissions.', 1;
END;

-- Never cascade a reset into another principal's grants or denies. Unsupported
-- grant-option/delegation states require a DBA decision before changing any ACL.
IF EXISTS (
    SELECT 1
    FROM sys.database_permissions
    WHERE (grantee_principal_id = @AppPrincipalId AND state = 'W')
       OR (grantor_principal_id = @AppPrincipalId AND grantee_principal_id <> @AppPrincipalId)
)
BEGIN
    THROW 51011, 'Security violation: [pethotel_staging_app] holds WITH GRANT OPTION or has issued permissions to another principal. Resolve delegation externally; no ACLs were changed.', 1;
END;

BEGIN TRANSACTION;

-- 1. Strip [pethotel_staging_app] from ALL database roles (fixed db_* AND custom roles, severing any nested role chains
--    without modifying custom roles or any other principal)
DECLARE @MemberRole sysname;
DECLARE RoleCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT r.name
    FROM sys.database_role_members AS drm
    INNER JOIN sys.database_principals AS r ON drm.role_principal_id = r.principal_id
    WHERE drm.member_principal_id = @AppPrincipalId
    ORDER BY r.name;

OPEN RoleCursor;
FETCH NEXT FROM RoleCursor INTO @MemberRole;
WHILE @@FETCH_STATUS = 0
BEGIN
    DECLARE @DropRoleSql nvarchar(400) = N'ALTER ROLE ' + QUOTENAME(@MemberRole) + N' DROP MEMBER [pethotel_staging_app];';
    EXEC sys.sp_executesql @DropRoleSql;
    FETCH NEXT FROM RoleCursor INTO @MemberRole;
END;
CLOSE RoleCursor;
DEALLOCATE RoleCursor;

-- 2. Dynamically REVOKE ALL existing direct permissions (GRANT, GRANT_WITH_GRANT_OPTION, DENY) on [pethotel_staging_app]
--    across database, schema, object, column (minor_id > 0), principal, type, key, and certificate scopes
DECLARE @RevokeStmt nvarchar(max);
DECLARE RevokeCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT
        CASE p.class
            WHEN 0 THEN
                CONCAT(N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' TO [pethotel_staging_app];')
            WHEN 1 THEN
                CASE
                    WHEN p.minor_id > 0 THEN
                        CONCAT(
                            N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON OBJECT::',
                            QUOTENAME(OBJECT_SCHEMA_NAME(p.major_id)), N'.', QUOTENAME(OBJECT_NAME(p.major_id)),
                            N' (', QUOTENAME(COL_NAME(p.major_id, p.minor_id)), N') TO [pethotel_staging_app];'
                        )
                    ELSE
                        CONCAT(
                            N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON OBJECT::',
                            QUOTENAME(OBJECT_SCHEMA_NAME(p.major_id)), N'.', QUOTENAME(OBJECT_NAME(p.major_id)),
                            N' TO [pethotel_staging_app];'
                        )
                END
            WHEN 3 THEN
                CONCAT(
                    N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON SCHEMA::',
                    QUOTENAME(SCHEMA_NAME(p.major_id)), N' TO [pethotel_staging_app];'
                )
            WHEN 4 THEN
                CONCAT(
                    N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON ',
                    CASE dp_target.type
                        WHEN 'R' THEN N'ROLE::'
                        WHEN 'A' THEN N'APPLICATION ROLE::'
                        ELSE N'USER::'
                    END,
                    QUOTENAME(dp_target.name), N' TO [pethotel_staging_app];'
                )
            WHEN 6 THEN
                CONCAT(
                    N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON TYPE::',
                    QUOTENAME(SCHEMA_NAME(ut.schema_id)), N'.', QUOTENAME(ut.name), N' TO [pethotel_staging_app];'
                )
            WHEN 24 THEN
                CONCAT(
                    N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON SYMMETRIC KEY::',
                    QUOTENAME(sk.name), N' TO [pethotel_staging_app];'
                )
            WHEN 25 THEN
                CONCAT(
                    N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON CERTIFICATE::',
                    QUOTENAME(cert.name), N' TO [pethotel_staging_app];'
                )
            WHEN 26 THEN
                CONCAT(
                    N'REVOKE ', p.permission_name COLLATE DATABASE_DEFAULT, N' ON ASYMMETRIC KEY::',
                    QUOTENAME(ak.name), N' TO [pethotel_staging_app];'
                )
        END AS RevokeStatement
    FROM sys.database_permissions AS p
    LEFT JOIN sys.database_principals AS dp_target ON p.class = 4 AND dp_target.principal_id = p.major_id
    LEFT JOIN sys.types AS ut ON p.class = 6 AND ut.user_type_id = p.major_id
    LEFT JOIN sys.symmetric_keys AS sk ON p.class = 24 AND sk.symmetric_key_id = p.major_id
    LEFT JOIN sys.certificates AS cert ON p.class = 25 AND cert.certificate_id = p.major_id
    LEFT JOIN sys.asymmetric_keys AS ak ON p.class = 26 AND ak.asymmetric_key_id = p.major_id
    WHERE p.grantee_principal_id = @AppPrincipalId
      AND p.state IN ('G', 'W', 'D');

OPEN RevokeCursor;
FETCH NEXT FROM RevokeCursor INTO @RevokeStmt;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF @RevokeStmt IS NOT NULL
    BEGIN
        EXEC sys.sp_executesql @RevokeStmt;
    END;
    FETCH NEXT FROM RevokeCursor INTO @RevokeStmt;
END;
CLOSE RevokeCursor;
DEALLOCATE RevokeCursor;

-- 3. Apply canonical database-scope permissions for [pethotel_staging_app]
GRANT CONNECT TO [pethotel_staging_app];
DENY CREATE TABLE, CREATE VIEW, CREATE PROCEDURE, CREATE FUNCTION, CREATE SCHEMA, BACKUP DATABASE, BACKUP LOG TO [pethotel_staging_app];

-- 4. Lock down dbo.__EFMigrationsHistory to SELECT-only
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
BEGIN
    GRANT SELECT ON OBJECT::[dbo].[__EFMigrationsHistory] TO [pethotel_staging_app];
    DENY INSERT, UPDATE, DELETE, ALTER ON OBJECT::[dbo].[__EFMigrationsHistory] TO [pethotel_staging_app];
END;

-- 5. Apply explicit per-table / per-column ACLs across the expected dbo tables
DECLARE @Tbl sysname;
DECLARE @Grp varchar(8);
DECLARE @AclSql nvarchar(max);

DECLARE TableCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT TableName, AclGroup
    FROM @ExpectedPermissions
    ORDER BY TableName;

OPEN TableCursor;
FETCH NEXT FROM TableCursor INTO @Tbl, @Grp;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF @Grp = 'G1'
    BEGIN
        SET @AclSql =
            N'GRANT SELECT ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];' +
            N'DENY INSERT, UPDATE, DELETE, ALTER ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];';
        EXEC sys.sp_executesql @AclSql;
    END
    ELSE IF @Grp = 'G2'
    BEGIN
        SET @AclSql =
            N'GRANT SELECT, INSERT ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];' +
            N'DENY UPDATE, DELETE, ALTER ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];';
        EXEC sys.sp_executesql @AclSql;
    END
    ELSE IF @Grp = 'G3a'
    BEGIN
        SET @AclSql =
            N'GRANT SELECT, INSERT, UPDATE ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];' +
            N'DENY DELETE, ALTER ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];';
        EXEC sys.sp_executesql @AclSql;
    END
    ELSE IF @Grp = 'G3b'
    BEGIN
        -- #45 dbo.PaymentWebhookInbox: SELECT, INSERT + 4-column UPDATE only; DENY DELETE & immutable column UPDATE
        SET @AclSql =
            N'GRANT SELECT, INSERT ON OBJECT::[dbo].[PaymentWebhookInbox] TO [pethotel_staging_app];' +
            N'GRANT UPDATE ON OBJECT::[dbo].[PaymentWebhookInbox] ([ProcessingStatus], [ProcessedAtUtc], [PaymentTransactionId], [ErrorMessage]) TO [pethotel_staging_app];' +
            N'DENY UPDATE ON OBJECT::[dbo].[PaymentWebhookInbox] ([Id], [ProviderName], [ProviderEventId], [EventType], [SignatureVerified], [PayloadSha256], [SanitizedSummary], [ReceivedAtUtc]) TO [pethotel_staging_app];' +
            N'DENY DELETE, ALTER ON OBJECT::[dbo].[PaymentWebhookInbox] TO [pethotel_staging_app];';
        EXEC sys.sp_executesql @AclSql;
    END
    ELSE IF @Grp = 'G4'
    BEGIN
        SET @AclSql =
            N'GRANT SELECT, INSERT, UPDATE, DELETE ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];' +
            N'DENY ALTER ON OBJECT::[dbo].' + QUOTENAME(@Tbl) + N' TO [pethotel_staging_app];';
        EXEC sys.sp_executesql @AclSql;
    END;

    FETCH NEXT FROM TableCursor INTO @Tbl, @Grp;
END;
CLOSE TableCursor;
DEALLOCATE TableCursor;

-- 6. In-Transaction Post-Apply Catalog & Effective Permission Convergence Audit
-- 6a. Zero database role memberships may remain on [pethotel_staging_app]
IF EXISTS (
    SELECT 1
    FROM sys.database_role_members
    WHERE member_principal_id = @AppPrincipalId
)
BEGIN
    THROW 51008, 'Post-apply ACL audit failed: [pethotel_staging_app] retains one or more database role memberships.', 1;
END;

-- 6b. Zero WITH GRANT OPTION ('W') or non-canonical GRANT ('G') rows may remain in sys.database_permissions
IF EXISTS (
    SELECT 1
    FROM sys.database_permissions AS p
    LEFT JOIN sys.tables AS t
        ON p.class = 1
       AND t.object_id = p.major_id
       AND t.schema_id = SCHEMA_ID(N'dbo')
       AND t.is_ms_shipped = 0
    LEFT JOIN @ExpectedPermissions AS ep
        ON ep.TableName = t.name
    WHERE p.grantee_principal_id = @AppPrincipalId
      AND (
          p.state = 'W'
          OR (
              p.state = 'G'
              AND NOT (
                  (p.class = 0 AND p.minor_id = 0 AND p.permission_name = N'CONNECT')
                  OR (p.class = 1 AND p.minor_id = 0 AND t.name = N'__EFMigrationsHistory' AND p.permission_name = N'SELECT')
                  OR (p.class = 1 AND p.minor_id = 0 AND ep.AclGroup = 'G1' AND p.permission_name = N'SELECT')
                  OR (p.class = 1 AND p.minor_id = 0 AND ep.AclGroup = 'G2' AND p.permission_name IN (N'SELECT', N'INSERT'))
                  OR (p.class = 1 AND p.minor_id = 0 AND ep.AclGroup = 'G3a' AND p.permission_name IN (N'SELECT', N'INSERT', N'UPDATE'))
                  OR (p.class = 1 AND p.minor_id = 0 AND ep.AclGroup = 'G3b' AND p.permission_name IN (N'SELECT', N'INSERT'))
                  OR (p.class = 1 AND p.minor_id = 0 AND ep.AclGroup = 'G4' AND p.permission_name IN (N'SELECT', N'INSERT', N'UPDATE', N'DELETE'))
                  OR (
                      p.class = 1
                      AND p.minor_id > 0
                      AND ep.AclGroup = 'G3b'
                      AND t.name = N'PaymentWebhookInbox'
                      AND p.permission_name = N'UPDATE'
                      AND COL_NAME(p.major_id, p.minor_id) IN (
                          N'ProcessingStatus',
                          N'ProcessedAtUtc',
                          N'PaymentTransactionId',
                          N'ErrorMessage'
                      )
                  )
              )
          )
      )
)
BEGIN
    THROW 51009, 'Post-apply ACL audit failed: unexpected GRANT or WITH GRANT OPTION detected in sys.database_permissions for [pethotel_staging_app].', 1;
END;

-- 6c. Live Effective Permission Audit via EXECUTE AS USER = N'pethotel_staging_app' + HAS_PERMS_BY_NAME across
--     DATABASE, dbo.__EFMigrationsHistory, all expected tables (G1/G2/G3a/G3b/G4), and every column of G1/G2/G3b
IF HAS_PERMS_BY_NAME(N'pethotel_staging_app', N'USER', N'IMPERSONATE') <> 1
BEGIN
    THROW 51010, 'Post-apply ACL audit failed: caller lacks IMPERSONATE on [pethotel_staging_app] required to verify effective permissions.', 1;
END;

DECLARE @TableAuditTargets TABLE (
    FullObjectName nvarchar(300) NOT NULL PRIMARY KEY,
    AclGroup       varchar(8)    NOT NULL,
    ExpectSelect   int           NOT NULL,
    ExpectInsert   int           NOT NULL,
    ExpectUpdate   int           NOT NULL,
    ExpectDelete   int           NOT NULL
);

INSERT INTO @TableAuditTargets (FullObjectName, AclGroup, ExpectSelect, ExpectInsert, ExpectUpdate, ExpectDelete)
SELECT
    N'dbo.' + QUOTENAME(ep.TableName),
    ep.AclGroup,
    1 AS ExpectSelect,
    CASE WHEN ep.AclGroup = 'G1' THEN 0 ELSE 1 END AS ExpectInsert,
    CASE WHEN ep.AclGroup IN ('G3a', 'G4') THEN 1 ELSE 0 END AS ExpectUpdate,
    CASE WHEN ep.AclGroup = 'G4' THEN 1 ELSE 0 END AS ExpectDelete
FROM @ExpectedPermissions AS ep;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
BEGIN
    INSERT INTO @TableAuditTargets (FullObjectName, AclGroup, ExpectSelect, ExpectInsert, ExpectUpdate, ExpectDelete)
    VALUES (N'dbo.[__EFMigrationsHistory]', 'HIST', 1, 0, 0, 0);
END;

DECLARE @ColumnUpdateAuditTargets TABLE (
    FullObjectName nvarchar(300) NOT NULL,
    ColumnName     sysname       NOT NULL,
    ExpectUpdate   int           NOT NULL,
    PRIMARY KEY (FullObjectName, ColumnName)
);

-- Every column of G1, G2, G3b (PaymentWebhookInbox), and __EFMigrationsHistory must match exact column-level UPDATE expectation
INSERT INTO @ColumnUpdateAuditTargets (FullObjectName, ColumnName, ExpectUpdate)
SELECT
    N'dbo.' + QUOTENAME(t.name),
    c.name,
    CASE
        WHEN ep.AclGroup = 'G3b'
             AND t.name = N'PaymentWebhookInbox'
             AND c.name IN (N'ProcessingStatus', N'ProcessedAtUtc', N'PaymentTransactionId', N'ErrorMessage')
            THEN 1
        ELSE 0
    END
FROM sys.tables AS t
INNER JOIN sys.columns AS c ON c.object_id = t.object_id
LEFT JOIN @ExpectedPermissions AS ep ON ep.TableName = t.name
WHERE t.schema_id = SCHEMA_ID(N'dbo')
  AND t.is_ms_shipped = 0
  AND (ep.AclGroup IN ('G1', 'G2', 'G3b') OR t.name = N'__EFMigrationsHistory');

DECLARE @AuditFailure nvarchar(2000) = NULL;

EXECUTE AS USER = N'pethotel_staging_app';
BEGIN TRY
    IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CONNECT'), 0) <> 1
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE TABLE'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE VIEW'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE PROCEDURE'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE FUNCTION'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE SCHEMA'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'BACKUP DATABASE'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'BACKUP LOG'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'ALTER'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CONTROL'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'VIEW DEFINITION'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(N'dbo', N'SCHEMA', N'ALTER'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(N'dbo', N'SCHEMA', N'CONTROL'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(N'dbo', N'SCHEMA', N'INSERT'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(N'dbo', N'SCHEMA', N'UPDATE'), 1) <> 0
       OR ISNULL(HAS_PERMS_BY_NAME(N'dbo', N'SCHEMA', N'DELETE'), 1) <> 0
    BEGIN
        SET @AuditFailure = N'Post-apply effective permission audit failed at DATABASE or SCHEMA::dbo scope for [pethotel_staging_app].';
    END;

    IF @AuditFailure IS NULL
    BEGIN
        SELECT TOP (1)
            @AuditFailure = CONCAT(
                N'Post-apply effective table permission mismatch on ',
                tat.FullObjectName,
                N' (group ',
                tat.AclGroup,
                N').')
        FROM @TableAuditTargets AS tat
        WHERE ISNULL(HAS_PERMS_BY_NAME(tat.FullObjectName, N'OBJECT', N'SELECT'), -1) <> tat.ExpectSelect
           OR ISNULL(HAS_PERMS_BY_NAME(tat.FullObjectName, N'OBJECT', N'INSERT'), -1) <> tat.ExpectInsert
           OR ISNULL(HAS_PERMS_BY_NAME(tat.FullObjectName, N'OBJECT', N'UPDATE'), -1) <> tat.ExpectUpdate
           OR ISNULL(HAS_PERMS_BY_NAME(tat.FullObjectName, N'OBJECT', N'DELETE'), -1) <> tat.ExpectDelete
           OR ISNULL(HAS_PERMS_BY_NAME(tat.FullObjectName, N'OBJECT', N'ALTER'), -1) <> 0
           OR ISNULL(HAS_PERMS_BY_NAME(tat.FullObjectName, N'OBJECT', N'CONTROL'), -1) <> 0;
    END;

    IF @AuditFailure IS NULL
    BEGIN
        SELECT TOP (1)
            @AuditFailure = CONCAT(
                N'Post-apply effective column UPDATE mismatch on ',
                cat.FullObjectName,
                N'.',
                QUOTENAME(cat.ColumnName),
                N' (expected ',
                cat.ExpectUpdate,
                N').')
        FROM @ColumnUpdateAuditTargets AS cat
        WHERE ISNULL(HAS_PERMS_BY_NAME(cat.FullObjectName, N'OBJECT', N'UPDATE', cat.ColumnName, N'COLUMN'), -1) <> cat.ExpectUpdate;
    END;
END TRY
BEGIN CATCH
    DECLARE @ExecAuditErr nvarchar(2000) = ERROR_MESSAGE();
    REVERT;
    DECLARE @WrappedAuditErr nvarchar(2048) = CONCAT(N'Post-apply effective permission audit threw error: ', @ExecAuditErr);
    THROW 51010, @WrappedAuditErr, 1;
END CATCH;
REVERT;

IF @AuditFailure IS NOT NULL
BEGIN
    THROW 51010, @AuditFailure, 1;
END;

COMMIT TRANSACTION;
