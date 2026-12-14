using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PetHotel.Infrastructure.Persistence;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261120143100_AddBookingResponsibleStaff")]
public partial class AddBookingResponsibleStaff : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(name: "ResponsibleStaffUserId", schema: "dbo",
            table: "Booking", type: "uniqueidentifier", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_Booking_ResponsibleStaff_Status_Date",
            schema: "dbo", table: "Booking",
            columns: new[] { "ResponsibleStaffUserId", "BookingStatus", "CheckInDate" });
        migrationBuilder.AddForeignKey(name: "FK_Booking_ResponsibleStaffUser",
            schema: "dbo", table: "Booking", column: "ResponsibleStaffUserId",
            principalTable: "AspNetUsers", principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_Booking_ResponsibleStaffUser", schema: "dbo", table: "Booking");
        migrationBuilder.DropIndex(name: "IX_Booking_ResponsibleStaff_Status_Date", schema: "dbo", table: "Booking");
        migrationBuilder.DropColumn(name: "ResponsibleStaffUserId", schema: "dbo", table: "Booking");
    }
}
