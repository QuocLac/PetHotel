using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemIntegrations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_EmailDispatchLog_DeliveryStatus",
                schema: "dbo",
                table: "EmailDispatchLog");

            migrationBuilder.AddColumn<string>(
                name: "EnvironmentMode",
                schema: "dbo",
                table: "EmailDispatchLog",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProtectedToken",
                schema: "dbo",
                table: "EmailDispatchLog",
                type: "nvarchar(max)",
                maxLength: 4600,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VnPaySandboxPayment",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroomingAppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Purpose = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ProviderTransactionId = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastQueryAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VnPaySandboxPayment", x => x.Id);
                    table.CheckConstraint("CK_VnPaySandboxPayment_Amount", "[Amount] >= 5000");
                    table.CheckConstraint("CK_VnPaySandboxPayment_Service", "([BookingId] IS NOT NULL AND [GroomingAppointmentId] IS NULL AND [Purpose] IN ('DEPOSIT','BALANCE')) OR ([BookingId] IS NULL AND [GroomingAppointmentId] IS NOT NULL AND [Purpose] = 'GROOMING')");
                    table.CheckConstraint("CK_VnPaySandboxPayment_Status", "[Status] IN ('PENDING_PROVIDER','SUCCEEDED','FAILED','CANCELLED','EXPIRED','DISCREPANCY')");
                    table.ForeignKey(
                        name: "FK_VnPaySandboxPayment_AspNetUsers_CustomerUserId",
                        column: x => x.CustomerUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VnPaySandboxPayment_Booking_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VnPaySandboxPayment_GroomingAppointment_GroomingAppointmentId",
                        column: x => x.GroomingAppointmentId,
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VnPaySandboxRefund",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ProviderRefundId = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastQueryAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VnPaySandboxRefund", x => x.Id);
                    table.CheckConstraint("CK_VnPaySandboxRefund_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_VnPaySandboxRefund_Status", "[Status] IN ('PROCESSING','SUCCEEDED','REJECTED','NEEDS_REVIEW')");
                    table.ForeignKey(
                        name: "FK_VnPaySandboxRefund_AspNetUsers_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VnPaySandboxRefund_VnPaySandboxPayment_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "dbo",
                        principalTable: "VnPaySandboxPayment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmailDispatchLog_ProviderName_DeliveryStatus_NextRetryAtUtc",
                schema: "dbo",
                table: "EmailDispatchLog",
                columns: new[] { "ProviderName", "DeliveryStatus", "NextRetryAtUtc" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_EmailDispatchLog_DeliveryStatus",
                schema: "dbo",
                table: "EmailDispatchLog",
                sql: "[DeliveryStatus] IN (N'QUEUED', N'SENT_TO_PROVIDER', N'SENDING', N'FAILED_RETRYABLE', N'FAILED_PERMANENT', N'FALLBACK_IN_APP_ONLY', N'FALLBACK_LOG_ONLY')");

            migrationBuilder.CreateIndex(
                name: "IX_VnPaySandboxPayment_BookingId_CreatedAtUtc",
                schema: "dbo",
                table: "VnPaySandboxPayment",
                columns: new[] { "BookingId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_VnPaySandboxPayment_CustomerUserId_CreatedAtUtc",
                schema: "dbo",
                table: "VnPaySandboxPayment",
                columns: new[] { "CustomerUserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_VnPaySandboxPayment_GroomingAppointmentId_CreatedAtUtc",
                schema: "dbo",
                table: "VnPaySandboxPayment",
                columns: new[] { "GroomingAppointmentId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_VnPaySandboxPayment_ProviderTransactionId",
                schema: "dbo",
                table: "VnPaySandboxPayment",
                column: "ProviderTransactionId",
                unique: true,
                filter: "[ProviderTransactionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VnPaySandboxRefund_PaymentId",
                schema: "dbo",
                table: "VnPaySandboxRefund",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_VnPaySandboxRefund_ProviderRefundId",
                schema: "dbo",
                table: "VnPaySandboxRefund",
                column: "ProviderRefundId",
                unique: true,
                filter: "[ProviderRefundId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VnPaySandboxRefund_RequestedByUserId",
                schema: "dbo",
                table: "VnPaySandboxRefund",
                column: "RequestedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VnPaySandboxRefund",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "VnPaySandboxPayment",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_EmailDispatchLog_ProviderName_DeliveryStatus_NextRetryAtUtc",
                schema: "dbo",
                table: "EmailDispatchLog");

            migrationBuilder.DropCheckConstraint(
                name: "CK_EmailDispatchLog_DeliveryStatus",
                schema: "dbo",
                table: "EmailDispatchLog");

            migrationBuilder.DropColumn(
                name: "EnvironmentMode",
                schema: "dbo",
                table: "EmailDispatchLog");

            migrationBuilder.DropColumn(
                name: "ProtectedToken",
                schema: "dbo",
                table: "EmailDispatchLog");

            migrationBuilder.AddCheckConstraint(
                name: "CK_EmailDispatchLog_DeliveryStatus",
                schema: "dbo",
                table: "EmailDispatchLog",
                sql: "[DeliveryStatus] IN (N'QUEUED', N'SENT_TO_PROVIDER', N'FAILED_RETRYABLE', N'FAILED_PERMANENT', N'FALLBACK_IN_APP_ONLY', N'FALLBACK_LOG_ONLY')");
        }
    }
}
