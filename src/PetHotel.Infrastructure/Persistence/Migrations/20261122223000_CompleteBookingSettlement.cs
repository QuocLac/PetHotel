using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PetHotel.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261122223000_CompleteBookingSettlement")]
public sealed class CompleteBookingSettlement : Migration
{
    private const string TimingConstraint = "CK_BookingChangeRequest_TimingSettlement";
    private const string QuantityConstraint = "CK_BookingAddonItem_FulfilledQuantity";

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("TimingSettlementSnapshot", "BookingChangeRequest", "nvarchar(max)", schema: "dbo", nullable: true);
        migrationBuilder.AddCheckConstraint(TimingConstraint, "BookingChangeRequest",
            "[TimingSettlementSnapshot] IS NULL OR ([RequestType] = N'TIME_CHANGE' AND [RequestStatus] = N'APPROVED' AND ISJSON([TimingSettlementSnapshot]) = 1)",
            schema: "dbo");
        migrationBuilder.AddColumn<int>("FulfilledQuantity", "BookingAddonItem", "int", schema: "dbo", nullable: true);
        migrationBuilder.AddCheckConstraint(QuantityConstraint, "BookingAddonItem",
            "[FulfilledQuantity] IS NULL OR ([FulfillmentStatus] = N'COMPLETED' AND [FulfilledQuantity] BETWEEN 1 AND [Quantity]) OR ([FulfillmentStatus] = N'CANCELLED' AND [FulfilledQuantity] = 0)",
            schema: "dbo");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM dbo.BookingChangeRequest WHERE TimingSettlementSnapshot IS NOT NULL)
                OR EXISTS (SELECT 1 FROM dbo.BookingAddonItem WHERE FulfilledQuantity IS NOT NULL)
                THROW 51000, 'Recorded booking settlement requires the current schema.', 1;
            """);
        migrationBuilder.DropCheckConstraint(QuantityConstraint, "BookingAddonItem", schema: "dbo");
        migrationBuilder.DropColumn("FulfilledQuantity", "BookingAddonItem", schema: "dbo");
        migrationBuilder.DropCheckConstraint(TimingConstraint, "BookingChangeRequest", schema: "dbo");
        migrationBuilder.DropColumn("TimingSettlementSnapshot", "BookingChangeRequest", schema: "dbo");
    }
}
