using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PetHotel.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261122210000_AddConsumerBookingTerms")]
public sealed class AddConsumerBookingTerms : Migration
{
    private const string DateRequirement =
        "([RequestType] = N'DATE_CHANGE' AND [ProposedCheckInDate] IS NOT NULL AND [ProposedCheckOutDate] IS NOT NULL AND [ProposedCheckOutDate] > [ProposedCheckInDate])";
    private const string NoDates = "[ProposedCheckInDate] IS NULL AND [ProposedCheckOutDate] IS NULL";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("AcceptedTermsSnapshot", "Booking", "nvarchar(max)", schema: "dbo", nullable: true);
        migrationBuilder.AddColumn<string>("ProposalSnapshot", "BookingChangeRequest", "nvarchar(max)", schema: "dbo", nullable: true);
        SetTypes(migrationBuilder, "N'DATE_CHANGE', N'CANCELLATION', N'TIME_CHANGE', N'ADDON'",
            "N'CANCELLATION', N'TIME_CHANGE', N'ADDON'");
        SetFulfillment(migrationBuilder, "N'SCHEDULED', N'IN_PROGRESS', N'COMPLETED', N'CANCELLED'");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM dbo.BookingChangeRequest WHERE ProposalSnapshot IS NOT NULL OR RequestType IN (N'TIME_CHANGE', N'ADDON'))
                OR EXISTS (SELECT 1 FROM dbo.Booking WHERE AcceptedTermsSnapshot IS NOT NULL)
                OR EXISTS (SELECT 1 FROM dbo.BookingAddonItem WHERE FulfillmentStatus = N'IN_PROGRESS')
                THROW 51000, 'M4 booking-change history requires the M4 schema.', 1;
            """);
        SetFulfillment(migrationBuilder, "N'SCHEDULED', N'COMPLETED', N'CANCELLED'");
        SetTypes(migrationBuilder, "N'DATE_CHANGE', N'CANCELLATION'", "N'CANCELLATION'");
        migrationBuilder.DropColumn("ProposalSnapshot", "BookingChangeRequest", schema: "dbo");
        migrationBuilder.DropColumn("AcceptedTermsSnapshot", "Booking", schema: "dbo");
    }

    private static void SetTypes(MigrationBuilder migrationBuilder, string allTypes, string typesWithoutDates)
    {
        const string table = "BookingChangeRequest";
        const string type = "CK_BookingChangeRequest_RequestType";
        const string dates = "CK_ChangeRequest_Dates";
        migrationBuilder.DropCheckConstraint(dates, table, schema: "dbo");
        migrationBuilder.DropCheckConstraint(type, table, schema: "dbo");
        migrationBuilder.AddCheckConstraint(type, table, $"[RequestType] IN ({allTypes})", schema: "dbo");
        migrationBuilder.AddCheckConstraint(dates, table,
            $"{DateRequirement} OR ([RequestType] IN ({typesWithoutDates}) AND {NoDates})", schema: "dbo");
    }

    private static void SetFulfillment(MigrationBuilder migrationBuilder, string states)
    {
        const string constraint = "CK_BookingAddonItem_FulfillmentStatus";
        migrationBuilder.DropCheckConstraint(constraint, "BookingAddonItem", schema: "dbo");
        migrationBuilder.AddCheckConstraint(constraint, "BookingAddonItem", $"[FulfillmentStatus] IN ({states})", schema: "dbo");
    }
}
