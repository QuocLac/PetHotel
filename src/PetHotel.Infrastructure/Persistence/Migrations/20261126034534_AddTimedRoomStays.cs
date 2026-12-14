using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTimedRoomStays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PricePerHourVnd",
                schema: "dbo",
                table: "RoomPricingTier",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TimedDepartureLocal",
                schema: "dbo",
                table: "Booking",
                type: "datetime2(0)",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_RoomPricingTier_HourlyRate",
                schema: "dbo",
                table: "RoomPricingTier",
                sql: "[PricePerHourVnd] IS NULL OR ([PricePerHourVnd] > 0 AND [PricePerHourVnd] <= [PricePerNightVnd] AND [PricePerHourVnd] * 24 >= [PricePerNightVnd])");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Booking_TimedStay",
                schema: "dbo",
                table: "Booking",
                sql: "[TimedDepartureLocal] IS NULL OR (\r\n    [PlannedDropOffTime] IS NOT NULL AND [PlannedPickUpTime] IS NOT NULL\r\n    AND CONVERT(time(0), [TimedDepartureLocal]) = [PlannedPickUpTime]\r\n    AND [TimedDepartureLocal] <= CONVERT(datetime2(0), [CheckOutDate])\r\n    AND [TimedDepartureLocal] > CONVERT(datetime2(0), DATEADD(day, -1, [CheckOutDate]))\r\n    AND [TimedDepartureLocal] > CONVERT(datetime2(0), DATEADD(second, DATEDIFF(second, CAST('00:00:00' AS time), [PlannedDropOffTime]), CONVERT(datetime2(0), [CheckInDate]))))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RoomPricingTier_HourlyRate",
                schema: "dbo",
                table: "RoomPricingTier");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Booking_TimedStay",
                schema: "dbo",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "PricePerHourVnd",
                schema: "dbo",
                table: "RoomPricingTier");

            migrationBuilder.DropColumn(
                name: "TimedDepartureLocal",
                schema: "dbo",
                table: "Booking");
        }
    }
}
