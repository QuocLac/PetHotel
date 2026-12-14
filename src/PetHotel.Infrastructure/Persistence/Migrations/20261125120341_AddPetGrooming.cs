using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPetGrooming : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_BookingAddonItem_Id_BookingPetItemId",
                schema: "dbo",
                table: "BookingAddonItem",
                columns: new[] { "Id", "BookingPetItemId" });

            migrationBuilder.CreateTable(
                name: "GroomingAppointment",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BookingPetItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BookingAddonItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PetName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Species = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Coat = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    QuotedWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    IntakeWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    CustomerNote = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    IntakeNote = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    StopReason = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReservedUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestedStartUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CheckedInAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WorkEndedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HandedOverAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PerformedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OriginalQuote = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    FinalAmount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingAppointment", x => x.Id);
                    table.CheckConstraint("CK_GroomingAppointment_Amounts", "[OriginalQuote] >= 0 AND ([FinalAmount] IS NULL OR [FinalAmount] >= 0) AND [QuotedWeightKg] > 0 AND ([IntakeWeightKg] IS NULL OR [IntakeWeightKg] > 0)");
                    table.CheckConstraint("CK_GroomingAppointment_Hotel", "([BookingAddonItemId] IS NULL AND [BookingPetItemId] IS NULL) OR ([BookingAddonItemId] IS NOT NULL AND [BookingPetItemId] IS NOT NULL)");
                    table.CheckConstraint("CK_GroomingAppointment_Range", "[StartsAtUtc] < [ReservedUntilUtc]");
                    table.ForeignKey(
                        name: "FK_GroomingAppointment_AspNetUsers_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingAppointment_AspNetUsers_StaffUserId",
                        column: x => x.StaffUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingAppointment_BookingAddonItem_BookingAddonItemId_BookingPetItemId",
                        columns: x => new { x.BookingAddonItemId, x.BookingPetItemId },
                        principalSchema: "dbo",
                        principalTable: "BookingAddonItem",
                        principalColumns: new[] { "Id", "BookingPetItemId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingAppointment_BookingPetItem_BookingPetItemId_PetId",
                        columns: x => new { x.BookingPetItemId, x.PetId },
                        principalSchema: "dbo",
                        principalTable: "BookingPetItem",
                        principalColumns: new[] { "Id", "PetId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingAppointment_Pet_PetId_CustomerId",
                        columns: x => new { x.PetId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "Pet",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingCategory",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingCategory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GroomingShift",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsUnavailable = table.Column<bool>(type: "bit", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingShift", x => x.Id);
                    table.CheckConstraint("CK_GroomingShift_Range", "[StartsAtUtc] < [EndsAtUtc]");
                    table.ForeignKey(
                        name: "FK_GroomingShift_AspNetUsers_StaffUserId",
                        column: x => x.StaffUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingEvent",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(700)", maxLength: 700, nullable: true),
                    VisibleToCustomer = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingEvent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroomingEvent_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingEvent_GroomingAppointment_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingPayment",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RefundedPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConfirmedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingPayment", x => x.Id);
                    table.UniqueConstraint("AK_GroomingPayment_Id_AppointmentId", x => new { x.Id, x.AppointmentId });
                    table.CheckConstraint("CK_GroomingPayment_Values", "[Amount] > 0 AND (([Kind] = 'Refund' AND [RefundedPaymentId] IS NOT NULL) OR ([Kind] <> 'Refund' AND [RefundedPaymentId] IS NULL))");
                    table.ForeignKey(
                        name: "FK_GroomingPayment_AspNetUsers_ConfirmedByUserId",
                        column: x => x.ConfirmedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingPayment_AspNetUsers_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingPayment_GroomingAppointment_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingPayment_GroomingPayment_RefundedPaymentId_AppointmentId",
                        columns: x => new { x.RefundedPaymentId, x.AppointmentId },
                        principalSchema: "dbo",
                        principalTable: "GroomingPayment",
                        principalColumns: new[] { "Id", "AppointmentId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingPhoto",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingPhoto", x => x.Id);
                    table.CheckConstraint("CK_GroomingPhoto_Stage", "[Stage] IN ('BEFORE','AFTER')");
                    table.ForeignKey(
                        name: "FK_GroomingPhoto_AspNetUsers_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingPhoto_GroomingAppointment_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingService",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(650)", maxLength: 650, nullable: true),
                    CoverPath = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsPackage = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    HotelAddonServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingService", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroomingService_AddonService_HotelAddonServiceId",
                        column: x => x.HotelAddonServiceId,
                        principalSchema: "dbo",
                        principalTable: "AddonService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingService_GroomingCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "dbo",
                        principalTable: "GroomingCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingCapability",
                schema: "dbo",
                columns: table => new
                {
                    StaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingCapability", x => new { x.StaffUserId, x.ServiceId });
                    table.ForeignKey(
                        name: "FK_GroomingCapability_AspNetUsers_StaffUserId",
                        column: x => x.StaffUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingCapability_GroomingService_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "dbo",
                        principalTable: "GroomingService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingPackageItem",
                schema: "dbo",
                columns: table => new
                {
                    PackageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingPackageItem", x => new { x.PackageId, x.ServiceId });
                    table.CheckConstraint("CK_GroomingPackageItem_Distinct", "[PackageId] <> [ServiceId]");
                    table.ForeignKey(
                        name: "FK_GroomingPackageItem_GroomingService_PackageId",
                        column: x => x.PackageId,
                        principalSchema: "dbo",
                        principalTable: "GroomingService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingPackageItem_GroomingService_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "dbo",
                        principalTable: "GroomingService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingRate",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Species = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Coat = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    FromKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    UnderKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false),
                    BufferMinutes = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingRate", x => x.Id);
                    table.UniqueConstraint("AK_GroomingRate_Id_ServiceId", x => new { x.Id, x.ServiceId });
                    table.CheckConstraint("CK_GroomingRate_Values", "[Species] IN ('DOG','CAT') AND [Coat] IN ('SHORT','LONG') AND [FromKg] >= 0 AND ([UnderKg] IS NULL OR [UnderKg] > [FromKg]) AND [Price] >= 0 AND [Minutes] BETWEEN 5 AND 360 AND [BufferMinutes] BETWEEN 0 AND 120");
                    table.ForeignKey(
                        name: "FK_GroomingRate_GroomingService_ServiceId",
                        column: x => x.ServiceId,
                        principalSchema: "dbo",
                        principalTable: "GroomingService",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GroomingLine",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReplacesLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Components = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsPackage = table.Column<bool>(type: "bit", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Minutes = table.Column<int>(type: "int", nullable: false),
                    BufferMinutes = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    AcceptedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingLine", x => x.Id);
                    table.UniqueConstraint("AK_GroomingLine_Id_AppointmentId", x => new { x.Id, x.AppointmentId });
                    table.CheckConstraint("CK_GroomingLine_Values", "[Price] >= 0 AND [Minutes] BETWEEN 5 AND 360 AND [BufferMinutes] BETWEEN 0 AND 120");
                    table.ForeignKey(
                        name: "FK_GroomingLine_AspNetUsers_AcceptedByUserId",
                        column: x => x.AcceptedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingLine_GroomingAppointment_AppointmentId",
                        column: x => x.AppointmentId,
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingLine_GroomingLine_ReplacesLineId_AppointmentId",
                        columns: x => new { x.ReplacesLineId, x.AppointmentId },
                        principalSchema: "dbo",
                        principalTable: "GroomingLine",
                        principalColumns: new[] { "Id", "AppointmentId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingLine_GroomingRate_RateId_ServiceId",
                        columns: x => new { x.RateId, x.ServiceId },
                        principalSchema: "dbo",
                        principalTable: "GroomingRate",
                        principalColumns: new[] { "Id", "ServiceId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_BookingAddonItemId",
                schema: "dbo",
                table: "GroomingAppointment",
                column: "BookingAddonItemId",
                unique: true,
                filter: "[BookingAddonItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_BookingAddonItemId_BookingPetItemId",
                schema: "dbo",
                table: "GroomingAppointment",
                columns: new[] { "BookingAddonItemId", "BookingPetItemId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_BookingPetItemId_PetId",
                schema: "dbo",
                table: "GroomingAppointment",
                columns: new[] { "BookingPetItemId", "PetId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_CustomerId_RequestKey",
                schema: "dbo",
                table: "GroomingAppointment",
                columns: new[] { "CustomerId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_PerformedByUserId",
                schema: "dbo",
                table: "GroomingAppointment",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_PetId_CustomerId",
                schema: "dbo",
                table: "GroomingAppointment",
                columns: new[] { "PetId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_PetId_StartsAtUtc_ReservedUntilUtc",
                schema: "dbo",
                table: "GroomingAppointment",
                columns: new[] { "PetId", "StartsAtUtc", "ReservedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingAppointment_StaffUserId_StartsAtUtc_ReservedUntilUtc",
                schema: "dbo",
                table: "GroomingAppointment",
                columns: new[] { "StaffUserId", "StartsAtUtc", "ReservedUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingCapability_ServiceId",
                schema: "dbo",
                table: "GroomingCapability",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingCategory_Name",
                schema: "dbo",
                table: "GroomingCategory",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroomingEvent_ActorUserId",
                schema: "dbo",
                table: "GroomingEvent",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingEvent_AppointmentId_OccurredAtUtc",
                schema: "dbo",
                table: "GroomingEvent",
                columns: new[] { "AppointmentId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingLine_AcceptedByUserId",
                schema: "dbo",
                table: "GroomingLine",
                column: "AcceptedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingLine_AppointmentId",
                schema: "dbo",
                table: "GroomingLine",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingLine_RateId_ServiceId",
                schema: "dbo",
                table: "GroomingLine",
                columns: new[] { "RateId", "ServiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingLine_ReplacesLineId_AppointmentId",
                schema: "dbo",
                table: "GroomingLine",
                columns: new[] { "ReplacesLineId", "AppointmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPackageItem_ServiceId",
                schema: "dbo",
                table: "GroomingPackageItem",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPayment_AppointmentId_RequestKey",
                schema: "dbo",
                table: "GroomingPayment",
                columns: new[] { "AppointmentId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPayment_ConfirmedByUserId",
                schema: "dbo",
                table: "GroomingPayment",
                column: "ConfirmedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPayment_RecordedByUserId",
                schema: "dbo",
                table: "GroomingPayment",
                column: "RecordedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPayment_Reference",
                schema: "dbo",
                table: "GroomingPayment",
                column: "Reference",
                unique: true,
                filter: "[Reference] IS NOT NULL AND [Status] = 'Confirmed'");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPayment_RefundedPaymentId_AppointmentId",
                schema: "dbo",
                table: "GroomingPayment",
                columns: new[] { "RefundedPaymentId", "AppointmentId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPhoto_AppointmentId",
                schema: "dbo",
                table: "GroomingPhoto",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPhoto_StorageKey",
                schema: "dbo",
                table: "GroomingPhoto",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroomingPhoto_UploadedByUserId",
                schema: "dbo",
                table: "GroomingPhoto",
                column: "UploadedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingRate_ServiceId_Species_Coat_IsActive_FromKg",
                schema: "dbo",
                table: "GroomingRate",
                columns: new[] { "ServiceId", "Species", "Coat", "IsActive", "FromKg" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingService_CategoryId_Name",
                schema: "dbo",
                table: "GroomingService",
                columns: new[] { "CategoryId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroomingService_HotelAddonServiceId",
                schema: "dbo",
                table: "GroomingService",
                column: "HotelAddonServiceId",
                unique: true,
                filter: "[HotelAddonServiceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingShift_StaffUserId_StartsAtUtc_EndsAtUtc",
                schema: "dbo",
                table: "GroomingShift",
                columns: new[] { "StaffUserId", "StartsAtUtc", "EndsAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GroomingCapability",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingEvent",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingLine",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingPackageItem",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingPayment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingPhoto",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingShift",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingRate",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingAppointment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingService",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingCategory",
                schema: "dbo");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_BookingAddonItem_Id_BookingPetItemId",
                schema: "dbo",
                table: "BookingAddonItem");
        }
    }
}
