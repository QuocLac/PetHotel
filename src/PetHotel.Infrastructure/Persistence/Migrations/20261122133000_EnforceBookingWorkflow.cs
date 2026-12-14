using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PetHotel.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261122133000_EnforceBookingWorkflow")]
public sealed class EnforceBookingWorkflow : Migration
{
    private static readonly (string Table, string Column, string Prefix, string Timestamp, int DateWidth, int Digits)[] CodeRules =
    [
        ("StaffProfile", "StaffCode", "STF", "CreatedAtUtc", 0, 3),
        ("Booking", "BookingCode", "BK", "SubmittedAtUtc", 8, 4),
        ("Pet", "PetCode", "PET", "CreatedAtUtc", 4, 4),
        ("PaymentTransaction", "PaymentCode", "PAY", "CreatedAtUtc", 8, 4),
        ("RefundTransaction", "RefundCode", "REF", "CreatedAtUtc", 8, 4),
        ("HealthIncident", "IncidentCode", "INC", "DetectedAtUtc", 8, 4)
    ];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("SubmissionKey", "Booking", "nvarchar(24)",
            maxLength: 24, schema: "dbo", nullable: true);
        migrationBuilder.CreateIndex("UX_Booking_Customer_SubmissionKey", "Booking",
            new[] { "CustomerId", "SubmissionKey" }, schema: "dbo", unique: true,
            filter: "[SubmissionKey] IS NOT NULL");
        migrationBuilder.Sql("CREATE SEQUENCE dbo.BusinessReferenceSequence AS bigint START WITH 100000 INCREMENT BY 1 NO CYCLE;");

        foreach (var (table, column, prefix, timestamp, dateWidth, digits) in CodeRules)
        {
            migrationBuilder.Sql($"ALTER TABLE dbo.[{table}] ADD CONSTRAINT [DF_{table}_{column}_Auto] DEFAULT (N'~' + LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 31)) FOR [{column}];");
            var date = dateWidth == 0 ? "" :
                $"LEFT(CONVERT(char(8), DATEADD(hour, 7, source.[{timestamp}]), 112), {dateWidth}), N'-', ";
            var trigger = $$"""
                CREATE TRIGGER dbo.[TR_{{table}}_BusinessCode] ON dbo.[{{table}}] AFTER INSERT AS
                BEGIN
                    SET NOCOUNT ON;
                    DECLARE @codes TABLE (Id uniqueidentifier NOT NULL PRIMARY KEY, Number bigint NOT NULL);
                    INSERT @codes (Id, Number)
                        SELECT Id, NEXT VALUE FOR dbo.BusinessReferenceSequence
                        FROM inserted WHERE LEFT([{{column}}], 1) = N'~';

                    UPDATE target
                    SET [{{column}}] = CONCAT(N'{{prefix}}-', {{date}}
                        REPLICATE(N'0', CASE WHEN LEN(digits.Value) < {{digits}} THEN {{digits}} - LEN(digits.Value) ELSE 0 END),
                        digits.Value)
                    FROM dbo.[{{table}}] AS target
                    JOIN @codes AS codes ON codes.Id = target.Id
                    JOIN inserted AS source ON source.Id = target.Id
                    CROSS APPLY (SELECT CONVERT(varchar(20), codes.Number) AS Value) AS digits;
                END
                """;
            migrationBuilder.Sql("EXEC(N'" + trigger.Replace("'", "''", StringComparison.Ordinal) + "');");
        }

        migrationBuilder.Sql("ALTER TABLE dbo.SupportRequest ADD CONSTRAINT DF_SupportRequest_TicketCode_Auto DEFAULT (N'~' + LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 31)) FOR TicketCode;");
        migrationBuilder.Sql("""
            EXEC(N'CREATE TRIGGER dbo.TR_SupportRequest_BusinessCode ON dbo.SupportRequest AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                DECLARE @codes TABLE (Id uniqueidentifier NOT NULL PRIMARY KEY, Bits bigint NOT NULL, Suffix varchar(12) NOT NULL);
                INSERT @codes (Id, Bits, Suffix)
                    SELECT Id, CONVERT(bigint, CRYPT_GEN_RANDOM(8)) & CONVERT(bigint, 1152921504606846975), ''''
                    FROM inserted WHERE LEFT(TicketCode, 1) = N''~'';
                DECLARE @index int = 0;
                WHILE @index < 12
                BEGIN
                    UPDATE @codes SET Suffix = SUBSTRING(''0123456789ABCDEFGHJKMNPQRSTVWXYZ'', CONVERT(int, Bits % 32) + 1, 1) + Suffix,
                        Bits = Bits / 32;
                    SET @index += 1;
                END
                UPDATE ticket SET TicketCode = CONCAT(N''HLP-'', code.Suffix)
                FROM dbo.SupportRequest AS ticket JOIN @codes AS code ON code.Id = ticket.Id;
            END');
            """);

        // Close legacy pending requests already made impossible by a confirmed overlapping booking.
        // Leave previously paid/refunded records for supervised reconciliation.
        migrationBuilder.Sql("""
            DECLARE @closed TABLE (Id uniqueidentifier NOT NULL PRIMARY KEY, Reason nvarchar(500) NOT NULL);
            DECLARE @now datetime2(3) = SYSUTCDATETIME();

            UPDATE pending
            SET BookingStatus = N'REJECTED',
                RejectionReason = CONCAT(N'Có bé trùng lịch với đơn ', winner.BookingCode, N' đã được xác nhận.'),
                ReviewedByUserId = winner.ReviewedByUserId, ReviewedAtUtc = @now, UpdatedAtUtc = @now
            OUTPUT inserted.Id, inserted.RejectionReason INTO @closed (Id, Reason)
            FROM dbo.Booking AS pending
            CROSS APPLY (
                SELECT TOP (1) active.BookingCode, active.ReviewedByUserId
                FROM dbo.BookingPetItem AS waitingItem
                JOIN dbo.BookingPetItem AS activeItem ON activeItem.PetId = waitingItem.PetId
                JOIN dbo.Booking AS active ON active.Id = activeItem.BookingId
                WHERE waitingItem.BookingId = pending.Id AND waitingItem.StayItemStatus = N'PENDING'
                  AND activeItem.StayItemStatus <> N'CANCELLED'
                  AND active.BookingStatus IN (N'CONFIRMED', N'CHECKED_IN')
                  AND pending.CheckInDate < active.CheckOutDate AND active.CheckInDate < pending.CheckOutDate
                ORDER BY active.ReviewedAtUtc, active.Id
            ) AS winner
            WHERE pending.BookingStatus = N'PENDING' AND pending.PaymentStatus = N'UNPAID'
              AND NOT EXISTS (SELECT 1 FROM dbo.PaymentTransaction AS p WHERE p.BookingId = pending.Id);

            UPDATE item SET StayItemStatus = N'CANCELLED'
            FROM dbo.BookingPetItem AS item JOIN @closed AS closed ON closed.Id = item.BookingId
            WHERE item.StayItemStatus = N'PENDING';

            INSERT dbo.BookingStatusHistory (BookingId, FromStatus, ToStatus, ChangedAtUtc, Note)
            SELECT Id, N'PENDING', N'REJECTED', @now, Reason FROM @closed;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column, _, _, _, _) in CodeRules)
        {
            migrationBuilder.Sql($"DROP TRIGGER dbo.[TR_{table}_BusinessCode];");
            migrationBuilder.Sql($"ALTER TABLE dbo.[{table}] DROP CONSTRAINT [DF_{table}_{column}_Auto];");
        }
        migrationBuilder.Sql("DROP TRIGGER dbo.TR_SupportRequest_BusinessCode;");
        migrationBuilder.Sql("ALTER TABLE dbo.SupportRequest DROP CONSTRAINT DF_SupportRequest_TicketCode_Auto;");
        migrationBuilder.Sql("DROP SEQUENCE dbo.BusinessReferenceSequence;");
        migrationBuilder.DropIndex("UX_Booking_Customer_SubmissionKey", "Booking", "dbo");
        migrationBuilder.DropColumn("SubmissionKey", "Booking", "dbo");
    }
}
