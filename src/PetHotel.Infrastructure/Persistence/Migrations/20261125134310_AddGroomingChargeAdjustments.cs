using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGroomingChargeAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GroomingChargeAdjustment",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reduction = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    EvidenceReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingChargeAdjustment", x => x.Id);
                    table.CheckConstraint("CK_GroomingChargeAdjustment_Positive", "[Reduction] > 0");
                    table.ForeignKey(
                        name: "FK_GroomingChargeAdjustment_AspNetUsers_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingChargeAdjustment_GroomingAppointment_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingChargeAdjustment_AppointmentId_RequestKey",
                schema: "dbo",
                table: "GroomingChargeAdjustment",
                columns: new[] { "AppointmentId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroomingChargeAdjustment_RecordedByUserId",
                schema: "dbo",
                table: "GroomingChargeAdjustment",
                column: "RecordedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GroomingChargeAdjustment",
                schema: "dbo");
        }
    }
}
