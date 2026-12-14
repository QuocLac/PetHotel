using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Configurations;

namespace PetHotel.Tests.Integration.Persistence;

[Collection("IsolatedSqlServer")]
public sealed class SqlPermissionTests(SqlFixture fixture)
{
    private static readonly string[] G1Tables =
    [
        "BootstrapState",
        "AspNetRoles",
        "AspNetRoleClaims",
        "HotelProfileSetting",
        "PolicyFaqEntry"
    ];

    private static readonly string[] G2Tables =
    [
        "UserConsentRecord",
        "AuditLog",
        "BookingStatusHistory",
        "HealthIncidentActionLog"
    ];

    private static readonly string[] G3aTables =
    [
        "AspNetUsers",
        "CustomerProfile",
        "StaffProfile",
        "EmergencyContact",
        "Pet",
        "PetHealthProfile",
        "PetMedicationInstruction",
        "PetVaccination",
        "RoomType",
        "Amenity",
        "RoomTypeMedia",
        "Room",
        "RoomMaintenanceBlock",
        "RoomPricingTier",
        "AddonService",
        "SurchargeRule",
        "Booking",
        "BookingPetItem",
        "BookingAddonItem",
        "BookingChargeLine",
        "RoomAllocation",
        "BookingChangeRequest",
        "StayRecord",
        "StayBelongingItem",
        "CareLog",
        "HealthIncident",
        "StayMediaAttachment",
        "PromotionCode",
        "PromotionRedemption",
        "PaymentTransaction",
        "RefundTransaction",
        "ReconciliationRecord",
        "ReconciliationItem",
        "MediaAsset",
        "InAppNotification",
        "EmailDispatchLog",
        "SupportRequest",
        "StayReview"
    ];

    private static async Task AssertPermissionDeniedAsync(SqlConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var ex = await Assert.ThrowsAsync<SqlException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Equal(229, ex.Number); // SQL Server 229 = The %ls permission was denied on the object ...
    }

    private static async Task AssertColumnPermissionDeniedAsync(SqlConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var ex = await Assert.ThrowsAsync<SqlException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Equal(230, ex.Number); // SQL Server 230 = The %ls permission was denied on the column ...
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac009_Runtime_Principal_Has_No_Broad_Roles_Selects_G1_And_Denies_All_Dml_On_G1_And_MigrationsHistory()
    {
        await using var conn = await fixture.OpenAppConnectionAsync();

        // Verify current principal is pethotel_app without sysadmin/db_owner/db_ddladmin/db_datawriter
        await using (var whoCmd = conn.CreateCommand())
        {
            whoCmd.CommandText = """
                SELECT
                    USER_NAME(),
                    ISNULL(IS_SRVROLEMEMBER('sysadmin'), 0),
                    IS_ROLEMEMBER('db_owner'),
                    IS_ROLEMEMBER('db_ddladmin'),
                    IS_ROLEMEMBER('db_securityadmin'),
                    IS_ROLEMEMBER('db_datawriter'),
                    IS_ROLEMEMBER('db_datareader'),
                    ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'VIEW DEFINITION'), 1);
                """;
            await using var reader = await whoCmd.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("pethotel_app", reader.GetString(0));
            Assert.Equal(0, reader.GetInt32(1));
            Assert.Equal(0, reader.GetInt32(2));
            Assert.Equal(0, reader.GetInt32(3));
            Assert.Equal(0, reader.GetInt32(4));
            Assert.Equal(0, reader.GetInt32(5));
            Assert.Equal(0, reader.GetInt32(6));
            Assert.Equal(0, reader.GetInt32(7));
        }

        // Verify via catalog connection that pethotel_app holds 0 memberships across ALL fixed and custom DB roles
        await using (var catalogConn = await fixture.OpenCatalogConnectionAsync())
        await using (var roleAuditCmd = catalogConn.CreateCommand())
        {
            roleAuditCmd.CommandText = """
                SELECT COUNT(*)
                FROM sys.database_role_members
                WHERE member_principal_id = DATABASE_PRINCIPAL_ID(N'pethotel_app');
                """;
            Assert.Equal(0, Convert.ToInt32(await roleAuditCmd.ExecuteScalarAsync()));
        }

        // DDL CREATE TABLE must fail with permission denied (262)
        await using (var ddlCmd = conn.CreateCommand())
        {
            ddlCmd.CommandText = "CREATE TABLE dbo.__UnauthorizedProbe (Id int NOT NULL PRIMARY KEY);";
            var ddlEx = await Assert.ThrowsAsync<SqlException>(() => ddlCmd.ExecuteNonQueryAsync());
            Assert.Equal(262, ddlEx.Number);
        }

        // SELECT succeeds on all 5 G1 tables + __EFMigrationsHistory
        foreach (var table in G1Tables.Append("__EFMigrationsHistory"))
        {
            await using var selectCmd = conn.CreateCommand();
            selectCmd.CommandText = $"SELECT COUNT(*) FROM dbo.[{table}];";
            var count = Convert.ToInt32(await selectCmd.ExecuteScalarAsync());
            Assert.True(count >= 0);
        }

        // INSERT, UPDATE, and DELETE on all 5 G1 tables fail with SQL 229 PERMISSION DENIED
        await AssertPermissionDeniedAsync(conn, "INSERT INTO dbo.BootstrapState (Id, Version) VALUES (2, N'X');");
        await AssertPermissionDeniedAsync(conn, "UPDATE dbo.BootstrapState SET Version = N'X' WHERE Id = 1;");
        await AssertPermissionDeniedAsync(conn, "DELETE FROM dbo.BootstrapState WHERE Id = 999;");

        await AssertPermissionDeniedAsync(
            conn,
            "INSERT INTO dbo.AspNetRoles (Id, Name, NormalizedName, IsSystemRole) VALUES (NEWID(), N'CUSTOMER', N'CUSTOMER', 1);");
        await AssertPermissionDeniedAsync(
            conn,
            "UPDATE dbo.AspNetRoles SET Description = N'Tampered' WHERE NormalizedName = N'CUSTOMER';");
        await AssertPermissionDeniedAsync(
            conn,
            "DELETE FROM dbo.AspNetRoles WHERE NormalizedName = N'NON_EXISTENT';");

        await AssertPermissionDeniedAsync(
            conn,
            $"INSERT INTO dbo.AspNetRoleClaims (RoleId, ClaimType, ClaimValue) VALUES ('{ApplicationRoleConfiguration.CustomerRoleId}', N'perm', N'val');");
        await AssertPermissionDeniedAsync(conn, "UPDATE dbo.AspNetRoleClaims SET ClaimValue = N'x' WHERE Id = -1;");
        await AssertPermissionDeniedAsync(conn, "DELETE FROM dbo.AspNetRoleClaims WHERE Id = -1;");

        await AssertPermissionDeniedAsync(
            conn,
            "INSERT INTO dbo.HotelProfileSetting (Id, HotelName, AddressText, OpeningHoursText, StandardCheckInTime, StandardCheckOutTime, HotlinePhone, SupportEmail, UpdatedAtUtc) VALUES (1, N'A', N'B', N'C', '14:00:00', '12:00:00', N'028000', N'a@pethotel.example.com', SYSUTCDATETIME());");
        await AssertPermissionDeniedAsync(
            conn,
            "UPDATE dbo.HotelProfileSetting SET HotlinePhone = N'0289999999' WHERE Id = 1;");
        await AssertPermissionDeniedAsync(conn, "DELETE FROM dbo.HotelProfileSetting WHERE Id = 999;");

        await AssertPermissionDeniedAsync(
            conn,
            "INSERT INTO dbo.PolicyFaqEntry (Id, EntryCode, ContentType, Category, TitleOrQuestion, ApprovedBodyOrAnswer, VersionTag, SortOrder, IsPublished, IsCurrentVersion, UpdatedAtUtc) VALUES (NEWID(), N'X', N'FAQ_ITEM', N'GENERAL', N'Q', N'A', N'v1.0', 1, 1, 1, SYSUTCDATETIME());");
        await AssertPermissionDeniedAsync(
            conn,
            "UPDATE dbo.PolicyFaqEntry SET TitleOrQuestion = N'Tampered' WHERE EntryCode = N'PRIVACY_POLICY';");
        await AssertPermissionDeniedAsync(conn, "DELETE FROM dbo.PolicyFaqEntry WHERE EntryCode = N'NONE';");

        await AssertPermissionDeniedAsync(
            conn,
            "DELETE FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'NONE';");
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac010_G2_AppendOnly_Tables_Allow_Transactional_Insert_Including_AuditLog_And_Deny_Update_And_Delete()
    {
        var graph = await fixture.SeedIsolatedGraphAsync();
        var now = new DateTime(2026, 10, 31, 5, 15, 0, DateTimeKind.Utc);
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        long auditLogId;
        Guid consentId;
        long historyId;
        Guid actionLogId;

        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            var booking = new Booking
            {
                BookingCode = $"BK-G2-{tag}",
                CustomerId = graph.CustomerA.Id,
                CheckInDate = new DateOnly(2026, 11, 20),
                CheckOutDate = new DateOnly(2026, 11, 22),
                BookingStatus = "CHECKED_IN",
                PaymentStatus = "PAID_IN_FULL",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 800_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 800_000m,
                RequiredDepositAmount = 300_000m,
                SubmittedAtUtc = now,
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();

            var item = new BookingPetItem
            {
                BookingId = booking.Id,
                CustomerId = graph.CustomerA.Id,
                PetId = graph.PetA1.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 8.50m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "CHECKED_IN"
            };
            db.BookingPetItems.Add(item);
            await db.SaveChangesAsync();

            var stay = new StayRecord
            {
                BookingPetItemId = item.Id,
                AssignedRoomId = graph.RoomR201.Id,
                StayStatus = "CHECKED_IN",
                CheckedInAtUtc = now,
                CheckedInByUserId = graph.StaffUser.Id,
                CheckInWeightKg = 8.50m,
                VaccineVerifiedAtCheckIn = true,
                VaccineVerificationSummarySnapshot = "Rabies & DHPPi valid",
                IntakeHealthConditionNote = "Healthy and alert",
                HandedOverByPersonName = "Chủ nuôi A"
            };
            db.StayRecords.Add(stay);
            await db.SaveChangesAsync();

            var incident = new HealthIncident
            {
                IncidentCode = $"INC-{tag}",
                StayRecordId = stay.Id,
                Severity = "LOW",
                IncidentStatus = "OPEN",
                DetectedAtUtc = now,
                ReportedByUserId = graph.StaffUser.Id,
                SymptomsAndDescription = "Mild sneezing observed",
                EmergencyContactAttempted = false,
                VetEscalationRequired = false,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            db.HealthIncidents.Add(incident);
            await db.SaveChangesAsync();

            // 1. Verify transactional rollback atomicity on AuditLog + related mutation (M6)
            await using (var txRollback = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted))
            {
                db.AuditLogs.Add(new AuditLog
                {
                    OccurredAtUtc = now,
                    ActorUserId = graph.StaffUser.Id,
                    ActorType = "USER",
                    ActorRoleSnapshot = "STAFF",
                    ActionCode = $"ROLLBACK_PROBE_{tag}",
                    EntityType = "Booking",
                    EntityId = booking.Id.ToString("D"),
                    Summary = "Transactional audit insert rolled back atomically"
                });
                await db.SaveChangesAsync();
                await txRollback.RollbackAsync();
            }

            Assert.False(await db.AuditLogs.AsNoTracking().AnyAsync(a => a.ActionCode == $"ROLLBACK_PROBE_{tag}"));

            // 2. Valid transactional INSERT into ALL 4 G2 tables as pethotel_app succeeds!
            await using (var txCommit = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted))
            {
                var audit = new AuditLog
                {
                    OccurredAtUtc = now,
                    ActorUserId = graph.StaffUser.Id,
                    ActorType = "USER",
                    ActorRoleSnapshot = "STAFF",
                    ActionCode = $"COMMIT_PROBE_{tag}",
                    EntityType = "Booking",
                    EntityId = booking.Id.ToString("D"),
                    Summary = "Committed transactional audit log entry",
                    IpAddressHash = new string('a', 64),
                    IpHashKeyVersion = "v1"
                };

                var consent = new UserConsentRecord
                {
                    UserId = graph.CustomerAUser.Id,
                    ConsentType = "PRIVACY_POLICY",
                    PolicyEntryCode = "PRIVACY_POLICY",
                    PolicyVersion = "v1.0",
                    IsGranted = true,
                    SourceChannel = "REGISTRATION_FORM",
                    IpAddressHash = new string('b', 64),
                    IpHashKeyVersion = "v1",
                    ActionAtUtc = now
                };

                var statusHistory = new BookingStatusHistory
                {
                    BookingId = booking.Id,
                    FromStatus = "PENDING",
                    ToStatus = "CONFIRMED",
                    ChangedByUserId = graph.StaffUser.Id,
                    ChangedAtUtc = now,
                    Note = "Approved room R201"
                };

                var actionLog = new HealthIncidentActionLog
                {
                    HealthIncidentId = incident.Id,
                    ActionType = "FIRST_AID",
                    ContactOutcome = "NOT_APPLICABLE",
                    ActionDetail = "Monitored temperature and provided warm blanket",
                    PerformedAtUtc = now,
                    PerformedByUserId = graph.StaffUser.Id
                };

                db.AuditLogs.Add(audit);
                db.UserConsentRecords.Add(consent);
                db.BookingStatusHistories.Add(statusHistory);
                db.HealthIncidentActionLogs.Add(actionLog);
                await db.SaveChangesAsync();
                await txCommit.CommitAsync();

                auditLogId = audit.Id;
                consentId = consent.Id;
                historyId = statusHistory.Id;
                actionLogId = actionLog.Id;
            }
        }

        // 3. UPDATE and DELETE on all 4 G2 tables fail with SQL 229 PERMISSION DENIED
        await using var conn = await fixture.OpenAppConnectionAsync();

        await AssertPermissionDeniedAsync(conn, $"UPDATE dbo.AuditLog SET Summary = N'Tampered' WHERE Id = {auditLogId};");
        await AssertPermissionDeniedAsync(conn, $"DELETE FROM dbo.AuditLog WHERE Id = {auditLogId};");

        await AssertPermissionDeniedAsync(conn, $"UPDATE dbo.UserConsentRecord SET IsGranted = 0 WHERE Id = '{consentId}';");
        await AssertPermissionDeniedAsync(conn, $"DELETE FROM dbo.UserConsentRecord WHERE Id = '{consentId}';");

        await AssertPermissionDeniedAsync(conn, $"UPDATE dbo.BookingStatusHistory SET Note = N'Tampered' WHERE Id = {historyId};");
        await AssertPermissionDeniedAsync(conn, $"DELETE FROM dbo.BookingStatusHistory WHERE Id = {historyId};");

        await AssertPermissionDeniedAsync(conn, $"UPDATE dbo.HealthIncidentActionLog SET ActionDetail = N'Tampered' WHERE Id = '{actionLogId}';");
        await AssertPermissionDeniedAsync(conn, $"DELETE FROM dbo.HealthIncidentActionLog WHERE Id = '{actionLogId}';");
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac011_G3a_G3b_Deny_Delete_WebhookInbox_Enforces_4Column_Update_Only_And_G4_Allows_Controlled_Delete()
    {
        var graph = await fixture.SeedIsolatedGraphAsync();
        var now = new DateTime(2026, 10, 31, 5, 30, 0, DateTimeKind.Utc);
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        await using var conn = await fixture.OpenAppConnectionAsync();

        // 1. DELETE on EVERY SINGLE ONE of the 38 G3a tables + #45 PaymentWebhookInbox fails with SQL 229 PERMISSION DENIED
        Assert.Equal(38, G3aTables.Length);
        foreach (var table in G3aTables.Append("PaymentWebhookInbox"))
        {
            await AssertPermissionDeniedAsync(conn, $"DELETE FROM dbo.[{table}] WHERE 1 = 0;");
        }

        // 2. #45 PaymentWebhookInbox (G3b): INSERT + 4-column UPDATE allowed; immutable payload column UPDATE denied (229)
        Guid inboxId;
        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            var inbox = new PaymentWebhookInbox
            {
                ProviderName = "PAYOS",
                ProviderEventId = $"evt-{tag}",
                EventType = "payment.succeeded",
                PaymentTransactionId = null,
                SignatureVerified = true,
                PayloadSha256 = new string('c', 64),
                SanitizedSummary = "{\"orderCode\":12345}",
                ProcessingStatus = "RECEIVED",
                ReceivedAtUtc = now
            };
            db.PaymentWebhookInboxes.Add(inbox);
            await db.SaveChangesAsync();
            inboxId = inbox.Id;
        }

        // Allowed 4-column UPDATE succeeds
        await using (var updateAllowed = conn.CreateCommand())
        {
            updateAllowed.CommandText = """
                UPDATE dbo.PaymentWebhookInbox
                SET ProcessingStatus = N'PROCESSED',
                    ProcessedAtUtc = @ProcessedAtUtc,
                    PaymentTransactionId = NULL,
                    ErrorMessage = N'Processed cleanly'
                WHERE Id = @Id;
                """;
            updateAllowed.Parameters.Add(new SqlParameter("@ProcessedAtUtc", SqlDbType.DateTime2) { Value = now.AddSeconds(5) });
            updateAllowed.Parameters.Add(new SqlParameter("@Id", SqlDbType.UniqueIdentifier) { Value = inboxId });
            var rows = await updateAllowed.ExecuteNonQueryAsync();
            Assert.Equal(1, rows);
        }

        // Unauthorized column UPDATEs on all 8 immutable evidence columns fail with SQL 230 COLUMN PERMISSION DENIED
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET Id = NEWID() WHERE Id = '{inboxId}';");
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET ProviderName = N'FORGED' WHERE Id = '{inboxId}';");
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET ProviderEventId = N'forged' WHERE Id = '{inboxId}';");
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET EventType = N'forged' WHERE Id = '{inboxId}';");
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET SignatureVerified = 0 WHERE Id = '{inboxId}';");
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET PayloadSha256 = '{new string('0', 64)}' WHERE Id = '{inboxId}';");
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET SanitizedSummary = N'forged' WHERE Id = '{inboxId}';");
        await AssertColumnPermissionDeniedAsync(conn, $"UPDATE dbo.PaymentWebhookInbox SET ReceivedAtUtc = SYSUTCDATETIME() WHERE Id = '{inboxId}';");

        // 3. G4 (#33 RoomAllocationNight & #56 RoomNightOwnership): child-first controlled DELETE succeeds as pethotel_app
        var stayDate = new DateOnly(2026, 12, 1);
        await using (var dbG4 = await fixture.CreateAppDbContextAsync())
        {
            var booking = new Booking
            {
                BookingCode = $"BK-G4-{tag}",
                CustomerId = graph.CustomerA.Id,
                CheckInDate = stayDate,
                CheckOutDate = stayDate.AddDays(1),
                BookingStatus = "CONFIRMED",
                PaymentStatus = "DEPOSIT_PAID",
                CurrencyCode = "VND",
                SubtotalRoomAmount = 400_000m,
                SubtotalAddonAmount = 0m,
                SubtotalSurchargeAmount = 0m,
                DiscountAmount = 0m,
                FinalTotalAmount = 400_000m,
                RequiredDepositAmount = 200_000m,
                SubmittedAtUtc = now,
                ReviewedByUserId = graph.StaffUser.Id,
                ReviewedAtUtc = now,
                UpdatedAtUtc = now
            };
            dbG4.Bookings.Add(booking);
            await dbG4.SaveChangesAsync();

            var item = new BookingPetItem
            {
                BookingId = booking.Id,
                CustomerId = graph.CustomerA.Id,
                PetId = graph.PetA1.Id,
                RequestedRoomTypeId = graph.RoomType.Id,
                PetSpeciesSnapshot = "DOG",
                PetWeightKgSnapshot = 8.50m,
                AppliedPricingTierId = graph.PricingTier.Id,
                QuotedBaseNightlyRate = 400_000m,
                QuotedSharedNightlyRate = 120_000m,
                StayItemStatus = "ALLOCATED"
            };
            dbG4.BookingPetItems.Add(item);
            await dbG4.SaveChangesAsync();

            var alloc = new RoomAllocation
            {
                BookingPetItemId = item.Id,
                PetId = graph.PetA1.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 1,
                AllocatedFromDate = stayDate,
                AllocatedToDate = stayDate.AddDays(1),
                EffectiveToDate = stayDate.AddDays(1),
                AllocationStatus = "ACTIVE",
                AllocatedByUserId = graph.StaffUser.Id,
                AllocatedAtUtc = now
            };
            dbG4.RoomAllocations.Add(alloc);

            var rno = new RoomNightOwnership
            {
                RoomId = graph.RoomR201.Id,
                StayDate = stayDate,
                CustomerId = graph.CustomerA.Id,
                ClaimedAtUtc = now
            };
            dbG4.RoomNightOwnerships.Add(rno);
            await dbG4.SaveChangesAsync();

            var night = new RoomAllocationNight
            {
                RoomAllocationId = alloc.Id,
                RoomId = graph.RoomR201.Id,
                SlotNumber = 1,
                PetId = graph.PetA1.Id,
                CustomerId = graph.CustomerA.Id,
                AllocatedFromDate = stayDate,
                AllocatedToDate = stayDate.AddDays(1),
                StayDate = stayDate
            };
            dbG4.RoomAllocationNights.Add(night);
            await dbG4.SaveChangesAsync();

            // Child-first hard delete on G4 tables (#33 then #56) + update #32 to RELEASED succeeds!
            dbG4.RoomAllocationNights.Remove(night);
            await dbG4.SaveChangesAsync();

            dbG4.RoomNightOwnerships.Remove(rno);
            alloc.AllocationStatus = "RELEASED";
            alloc.EffectiveToDate = stayDate;
            alloc.ReleasedAtUtc = now.AddMinutes(1);
            alloc.ReleaseReason = "BOOKING_CANCELLED_PRE_CHECKIN";
            await dbG4.SaveChangesAsync();
        }
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Sol002_Hostile_Custom_Nested_Roles_Column_Grants_And_Excess_Capabilities_Converge_Or_FailClosed_Without_Mutating_Foreign_Principals()
    {
        var permissionsSql = await File.ReadAllTextAsync(ResolvePermissionsScriptPath());
        var tag = Guid.NewGuid().ToString("N")[..8].ToLowerInvariant();
        var leafRole = $"sol002_leaf_{tag}";
        var nestedRole = $"sol002_nested_{tag}";
        var ownedSchema = $"sol002_owned_{tag}";

        await using var adminConn = await fixture.OpenCatalogConnectionAsync();
        await using (var checkAdmin = adminConn.CreateCommand())
        {
            checkAdmin.CommandText = "SELECT IS_SRVROLEMEMBER('sysadmin');";
            var isSysAdmin = Convert.ToInt32(await checkAdmin.ExecuteScalarAsync());
            Assert.Equal(1, isSysAdmin);
        }

        try
        {
            // 1. Simulate hostile pre-ACL database state: strip prior table DENYs on PolicyFaqEntry & AuditLog,
            //    attach nested custom role chain [leafRole] -> [nestedRole] -> [pethotel_app] with column UPDATE
            //    and REFERENCES/VIEW DEFINITION grants, plus direct column UPDATE on BootstrapState and DB VIEW DEFINITION
            await using (var setupCmd = adminConn.CreateCommand())
            {
                setupCmd.CommandText = $"""
                    REVOKE INSERT, UPDATE, DELETE, ALTER ON OBJECT::[dbo].[PolicyFaqEntry] TO [pethotel_app] CASCADE;
                    REVOKE UPDATE, DELETE, ALTER ON OBJECT::[dbo].[AuditLog] TO [pethotel_app] CASCADE;
                    CREATE ROLE [{leafRole}] AUTHORIZATION [dbo];
                    CREATE ROLE [{nestedRole}] AUTHORIZATION [dbo];
                    ALTER ROLE [{leafRole}] ADD MEMBER [{nestedRole}];
                    ALTER ROLE [{nestedRole}] ADD MEMBER [pethotel_app];
                    GRANT UPDATE ON OBJECT::[dbo].[PolicyFaqEntry] ([TitleOrQuestion]) TO [{leafRole}];
                    GRANT REFERENCES ON OBJECT::[dbo].[PolicyFaqEntry] TO [{leafRole}];
                    GRANT UPDATE ON OBJECT::[dbo].[AuditLog] ([Summary]) TO [{leafRole}];
                    GRANT UPDATE ON OBJECT::[dbo].[BootstrapState] ([Version]) TO [pethotel_app];
                    GRANT VIEW DEFINITION TO [pethotel_app];
                    """;
                await setupCmd.ExecuteNonQueryAsync();
            }

            // Confirm pre-remediation hostile state gives pethotel_app effective column UPDATE, REFERENCES, and VIEW DEFINITION!
            await using (var preVerifyCmd = adminConn.CreateCommand())
            {
                preVerifyCmd.CommandText = """
                    EXECUTE AS USER = N'pethotel_app';
                    SELECT
                        HAS_PERMS_BY_NAME(N'dbo.PolicyFaqEntry', N'OBJECT', N'UPDATE', N'TitleOrQuestion', N'COLUMN'),
                        HAS_PERMS_BY_NAME(N'dbo.PolicyFaqEntry', N'OBJECT', N'REFERENCES'),
                        HAS_PERMS_BY_NAME(N'dbo.AuditLog', N'OBJECT', N'UPDATE', N'Summary', N'COLUMN'),
                        HAS_PERMS_BY_NAME(N'dbo.BootstrapState', N'OBJECT', N'UPDATE', N'Version', N'COLUMN'),
                        HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'VIEW DEFINITION');
                    REVERT;
                    """;
                await using var r = await preVerifyCmd.ExecuteReaderAsync();
                Assert.True(await r.ReadAsync());
                Assert.Equal(1, r.GetInt32(0));
                Assert.Equal(1, r.GetInt32(1));
                Assert.Equal(1, r.GetInt32(2));
                Assert.Equal(1, r.GetInt32(3));
                Assert.Equal(1, r.GetInt32(4));
            }

            // 2. Apply pethotel_permissions.sql twice (proving deterministic idempotent convergence + internal effective audit)
            for (var pass = 0; pass < 2; pass++)
            {
                await using var applyCmd = adminConn.CreateCommand();
                applyCmd.CommandTimeout = 30;
                applyCmd.CommandText = permissionsSql;
                await applyCmd.ExecuteNonQueryAsync();
            }

            // 3. Verify [pethotel_app] converged to 0 role memberships & 0 excess effective permissions,
            //    while foreign roles [leafRole] and [nestedRole] were NOT dropped or stripped of their own relationships/grants!
            await using (var postVerifyCmd = adminConn.CreateCommand())
            {
                postVerifyCmd.CommandText = $"""
                    DECLARE @AppRoles int = (
                        SELECT COUNT(*)
                        FROM sys.database_role_members
                        WHERE member_principal_id = DATABASE_PRINCIPAL_ID(N'pethotel_app')
                    );
                    DECLARE @ForeignHierarchyIntact int = (
                        SELECT COUNT(*)
                        FROM sys.database_role_members
                        WHERE role_principal_id = DATABASE_PRINCIPAL_ID(N'{leafRole}')
                          AND member_principal_id = DATABASE_PRINCIPAL_ID(N'{nestedRole}')
                    );
                    DECLARE @ForeignRoleGrants int = (
                        SELECT COUNT(*)
                        FROM sys.database_permissions
                        WHERE grantee_principal_id = DATABASE_PRINCIPAL_ID(N'{leafRole}')
                          AND state = 'G'
                    );
                    DECLARE @EffFaq int, @EffRef int, @EffAudit int, @EffBoot int, @EffViewDef int;
                    EXECUTE AS USER = N'pethotel_app';
                    SELECT
                        @EffFaq = HAS_PERMS_BY_NAME(N'dbo.PolicyFaqEntry', N'OBJECT', N'UPDATE', N'TitleOrQuestion', N'COLUMN'),
                        @EffRef = HAS_PERMS_BY_NAME(N'dbo.PolicyFaqEntry', N'OBJECT', N'REFERENCES'),
                        @EffAudit = HAS_PERMS_BY_NAME(N'dbo.AuditLog', N'OBJECT', N'UPDATE', N'Summary', N'COLUMN'),
                        @EffBoot = HAS_PERMS_BY_NAME(N'dbo.BootstrapState', N'OBJECT', N'UPDATE', N'Version', N'COLUMN'),
                        @EffViewDef = HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'VIEW DEFINITION');
                    REVERT;
                    SELECT @AppRoles, @ForeignHierarchyIntact, @ForeignRoleGrants, @EffFaq, @EffRef, @EffAudit, @EffBoot, @EffViewDef;
                    """;
                await using var r = await postVerifyCmd.ExecuteReaderAsync();
                Assert.True(await r.ReadAsync());
                Assert.Equal(0, r.GetInt32(0));
                Assert.Equal(1, r.GetInt32(1));
                Assert.Equal(3, r.GetInt32(2));
                Assert.Equal(0, r.GetInt32(3));
                Assert.Equal(0, r.GetInt32(4));
                Assert.Equal(0, r.GetInt32(5));
                Assert.Equal(0, r.GetInt32(6));
                Assert.Equal(0, r.GetInt32(7));
            }

            // Live runtime session proof: column UPDATEs on G1 and G2 fail with SQL 229 PERMISSION DENIED
            await using (var appConn = await fixture.OpenAppConnectionAsync())
            {
                await AssertPermissionDeniedAsync(
                    appConn,
                    "UPDATE dbo.PolicyFaqEntry SET TitleOrQuestion = N'Blocked' WHERE EntryCode = N'PRIVACY_POLICY';");
                await AssertPermissionDeniedAsync(
                    appConn,
                    "UPDATE dbo.AuditLog SET Summary = N'Blocked' WHERE Id = -1;");
                await AssertPermissionDeniedAsync(
                    appConn,
                    "UPDATE dbo.BootstrapState SET Version = N'Blocked' WHERE Id = 1;");
            }

            // 4. Fail-closed 51005 when [pethotel_app] owns a securable (without mutating ownership)
            await using (var createSchemaCmd = adminConn.CreateCommand())
            {
                createSchemaCmd.CommandText = $"CREATE SCHEMA [{ownedSchema}] AUTHORIZATION [pethotel_app];";
                await createSchemaCmd.ExecuteNonQueryAsync();
            }

            await using (var failOwnCmd = adminConn.CreateCommand())
            {
                failOwnCmd.CommandText = permissionsSql;
                var ownEx = await Assert.ThrowsAsync<SqlException>(() => failOwnCmd.ExecuteNonQueryAsync());
                Assert.Equal(51005, ownEx.Number);
            }

            // Prove pethotel_permissions.sql failed closed WITHOUT reassigning or dropping the foreign-owned schema
            await using (var checkOwnStillIntact = adminConn.CreateCommand())
            {
                checkOwnStillIntact.CommandText = $"SELECT principal_id FROM sys.schemas WHERE name = N'{ownedSchema}';";
                var ownerId = Convert.ToInt32(await checkOwnStillIntact.ExecuteScalarAsync());
                await using var appIdCmd = adminConn.CreateCommand();
                appIdCmd.CommandText = "SELECT DATABASE_PRINCIPAL_ID(N'pethotel_app');";
                var appId = Convert.ToInt32(await appIdCmd.ExecuteScalarAsync());
                Assert.Equal(appId, ownerId);
            }

            await using (var dropOwnedSchemaCmd = adminConn.CreateCommand())
            {
                dropOwnedSchemaCmd.CommandText = $"DROP SCHEMA [{ownedSchema}];";
                await dropOwnedSchemaCmd.ExecuteNonQueryAsync();
            }

            // 5. Fail-closed 51006 when [public] holds an excess column grant (WITHOUT mutating [public]!)
            await using (var grantPublicCmd = adminConn.CreateCommand())
            {
                grantPublicCmd.CommandText = "GRANT UPDATE ON OBJECT::[dbo].[PolicyFaqEntry] ([TitleOrQuestion]) TO [public];";
                await grantPublicCmd.ExecuteNonQueryAsync();
            }

            await using (var failPublicCmd = adminConn.CreateCommand())
            {
                failPublicCmd.CommandText = permissionsSql;
                var pubEx = await Assert.ThrowsAsync<SqlException>(() => failPublicCmd.ExecuteNonQueryAsync());
                Assert.Equal(51006, pubEx.Number);
            }

            // Prove pethotel_permissions.sql failed closed WITHOUT mutating [public]
            await using (var checkPublicUntouchedCmd = adminConn.CreateCommand())
            {
                checkPublicUntouchedCmd.CommandText = """
                    SELECT COUNT(*)
                    FROM sys.database_permissions
                    WHERE grantee_principal_id = DATABASE_PRINCIPAL_ID(N'public')
                      AND major_id = OBJECT_ID(N'dbo.PolicyFaqEntry')
                      AND permission_name = N'UPDATE'
                      AND state = 'G';
                    """;
                Assert.Equal(1, Convert.ToInt32(await checkPublicUntouchedCmd.ExecuteScalarAsync()));
            }

            await using (var revokePublicProbeCmd = adminConn.CreateCommand())
            {
                revokePublicProbeCmd.CommandText = "REVOKE UPDATE ON OBJECT::[dbo].[PolicyFaqEntry] ([TitleOrQuestion]) TO [public] CASCADE;";
                await revokePublicProbeCmd.ExecuteNonQueryAsync();
            }
        }
        finally
        {
            await using (var cleanupCmd = adminConn.CreateCommand())
            {
                cleanupCmd.CommandText = $"""
                    IF EXISTS (
                        SELECT 1
                        FROM sys.database_permissions
                        WHERE grantee_principal_id = DATABASE_PRINCIPAL_ID(N'public')
                          AND major_id = OBJECT_ID(N'dbo.PolicyFaqEntry')
                          AND permission_name = N'UPDATE'
                    )
                        REVOKE UPDATE ON OBJECT::[dbo].[PolicyFaqEntry] ([TitleOrQuestion]) TO [public] CASCADE;

                    IF SCHEMA_ID(N'{ownedSchema}') IS NOT NULL
                        EXEC(N'DROP SCHEMA [{ownedSchema}];');

                    IF DATABASE_PRINCIPAL_ID(N'{nestedRole}') IS NOT NULL
                    BEGIN
                        IF IS_ROLEMEMBER(N'{leafRole}', N'{nestedRole}') = 1
                            ALTER ROLE [{leafRole}] DROP MEMBER [{nestedRole}];
                        IF EXISTS (
                            SELECT 1 FROM sys.database_role_members
                            WHERE role_principal_id = DATABASE_PRINCIPAL_ID(N'{nestedRole}')
                              AND member_principal_id = DATABASE_PRINCIPAL_ID(N'pethotel_app')
                        )
                            ALTER ROLE [{nestedRole}] DROP MEMBER [pethotel_app];
                        DROP ROLE [{nestedRole}];
                    END;

                    IF DATABASE_PRINCIPAL_ID(N'{leafRole}') IS NOT NULL
                        DROP ROLE [{leafRole}];
                    """;
                await cleanupCmd.ExecuteNonQueryAsync();
            }

            await using var restoreAclCmd = adminConn.CreateCommand();
            restoreAclCmd.CommandTimeout = 30;
            restoreAclCmd.CommandText = permissionsSql;
            await restoreAclCmd.ExecuteNonQueryAsync();
        }
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Sol002_GrantOption_And_OnwardGrants_Reject_Without_Changing_Foreign_Grants_Or_Denies()
    {
        var script = await File.ReadAllTextAsync(ResolvePermissionsScriptPath());
        await using var admin = await fixture.OpenCatalogConnectionAsync();

        foreach (var onward in new[] { "NONE", "GRANT", "FOREIGN_DENY" })
        {
            var suffix = Guid.NewGuid().ToString("N")[..12];
            var user = $"sol002_recipient_{suffix}";
            var role = $"sol002_membership_{suffix}";
            try
            {
                await using (var setup = admin.CreateCommand())
                {
                    setup.CommandText = $"""
                        CREATE USER [{user}] WITHOUT LOGIN;
                        CREATE ROLE [{role}] AUTHORIZATION [dbo];
                        ALTER ROLE [{role}] ADD MEMBER [pethotel_app];
                        GRANT SELECT ON OBJECT::[dbo].[AuditLog] TO [pethotel_app] WITH GRANT OPTION;
                        """;
                    await setup.ExecuteNonQueryAsync();
                }
                if (onward != "NONE")
                {
                    await using var delegatePermission = admin.CreateCommand();
                    // GRANT AS app records the outgoing chain. DENY AS requires object ownership;
                    // preserve a foreign dbo-issued DENY without adding a forbidden ownership state.
                    delegatePermission.CommandText = onward == "GRANT"
                        ? $"GRANT SELECT ON OBJECT::[dbo].[AuditLog] TO [{user}] AS [pethotel_app];"
                        : $"DENY SELECT ON OBJECT::[dbo].[AuditLog] TO [{user}];";
                    await delegatePermission.ExecuteNonQueryAsync();
                }
                // Assert the hostile input actually contains the grant chain being tested.
                await using (var input = admin.CreateCommand())
                {
                    input.CommandText = $"""
                        SELECT
                          (SELECT COUNT(*) FROM sys.database_permissions
                           WHERE grantee_principal_id = DATABASE_PRINCIPAL_ID(N'pethotel_app')
                             AND major_id = OBJECT_ID(N'dbo.AuditLog') AND permission_name = N'SELECT' AND state = 'W'),
                          (SELECT COUNT(*) FROM sys.database_permissions
                           WHERE grantor_principal_id = DATABASE_PRINCIPAL_ID(N'pethotel_app')
                             AND grantee_principal_id = DATABASE_PRINCIPAL_ID(N'{user}')
                             AND state = 'G'),
                          (SELECT COUNT(*) FROM sys.database_permissions
                           WHERE grantee_principal_id = DATABASE_PRINCIPAL_ID(N'{user}')
                             AND major_id = OBJECT_ID(N'dbo.AuditLog') AND permission_name = N'SELECT' AND state = 'D');
                        """;
                    await using var reader = await input.ExecuteReaderAsync();
                    Assert.True(await reader.ReadAsync());
                    Assert.Equal(1, reader.GetInt32(0));
                    Assert.Equal(onward == "GRANT" ? 1 : 0, reader.GetInt32(1));
                    Assert.Equal(onward == "FOREIGN_DENY" ? 1 : 0, reader.GetInt32(2));
                }

                var before = await ReadPermissionSnapshotAsync(admin);
                for (var attempt = 0; attempt < 2; attempt++)
                {
                    await using var apply = admin.CreateCommand();
                    apply.CommandText = script;
                    apply.CommandTimeout = 30;
                    var error = await Assert.ThrowsAsync<SqlException>(() => apply.ExecuteNonQueryAsync());
                    Assert.Equal(51011, error.Number);
                    Assert.Equal(before, await ReadPermissionSnapshotAsync(admin));
                }
            }
            finally
            {
                await using var cleanup = admin.CreateCommand();
                cleanup.CommandText = $"""
                    IF DATABASE_PRINCIPAL_ID(N'{user}') IS NOT NULL DROP USER [{user}];
                    IF DATABASE_PRINCIPAL_ID(N'{role}') IS NOT NULL
                    BEGIN
                        IF EXISTS (SELECT 1 FROM sys.database_role_members
                                   WHERE role_principal_id=DATABASE_PRINCIPAL_ID(N'{role}')
                                     AND member_principal_id=DATABASE_PRINCIPAL_ID(N'pethotel_app'))
                            ALTER ROLE [{role}] DROP MEMBER [pethotel_app];
                        DROP ROLE [{role}];
                    END;
                    -- Only the test-owned recipient was granted/denied onward. Refuse wider cleanup.
                    IF EXISTS (SELECT 1 FROM sys.database_permissions
                               WHERE grantor_principal_id = DATABASE_PRINCIPAL_ID(N'pethotel_app')
                                 AND grantee_principal_id <> DATABASE_PRINCIPAL_ID(N'pethotel_app'))
                        THROW 51012, 'Unexpected outgoing permission after test recipient cleanup.', 1;
                    REVOKE GRANT OPTION FOR SELECT ON OBJECT::[dbo].[AuditLog] TO [pethotel_app] CASCADE;
                    """;
                await cleanup.ExecuteNonQueryAsync();
                // Prove the accepted path is still idempotent after removing the unsupported input.
                for (var pass = 0; pass < 2; pass++)
                {
                    await using var restore = admin.CreateCommand();
                    restore.CommandText = script;
                    restore.CommandTimeout = 30;
                    await restore.ExecuteNonQueryAsync();
                }
            }
        }
    }

    private static async Task<string> ReadPermissionSnapshotAsync(SqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
              (SELECT class, major_id, minor_id, grantee_principal_id, grantor_principal_id, type, state
               FROM sys.database_permissions
               ORDER BY class, major_id, minor_id, grantee_principal_id, grantor_principal_id, type, state
               FOR JSON PATH, INCLUDE_NULL_VALUES),
              (SELECT role_principal_id, member_principal_id FROM sys.database_role_members
               ORDER BY role_principal_id, member_principal_id FOR JSON PATH),
              @@TRANCOUNT;
            """;
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(0, reader.GetInt32(2));
        return reader.GetString(0) + "\n" + reader.GetString(1);
    }

    private static string ResolvePermissionsScriptPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "database", "pethotel_permissions.sql");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Unable to locate database/pethotel_permissions.sql from test base directory.");
    }
}
