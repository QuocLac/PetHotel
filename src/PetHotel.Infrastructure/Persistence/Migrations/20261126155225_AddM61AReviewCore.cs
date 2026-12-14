using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddM61AReviewCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StayReview_Comment",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.AddColumn<int>(
                name: "LatestRevisionNumber",
                schema: "dbo",
                table: "StayReview",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PublishedAtUtc",
                schema: "dbo",
                table: "StayReview",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PublishedRevisionNumber",
                schema: "dbo",
                table: "StayReview",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "dbo",
                table: "StayReview",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<string>(
                name: "ServiceSnapshotJson",
                schema: "dbo",
                table: "StayReview",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WithdrawnAtUtc",
                schema: "dbo",
                table: "StayReview",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_GroomingAppointment_Id_CustomerId",
                schema: "dbo",
                table: "GroomingAppointment",
                columns: new[] { "Id", "CustomerId" });

            migrationBuilder.CreateTable(
                name: "GroomingReview",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Rating = table.Column<byte>(type: "tinyint", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    ModerationStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    ModeratedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModeratedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ModerationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    StaffPublicReply = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RepliedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    LatestRevisionNumber = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    PublishedRevisionNumber = table.Column<int>(type: "int", nullable: true),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    WithdrawnAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ServiceSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroomingReview", x => x.Id);
                    table.CheckConstraint("CK_GroomingReview_ModerationReason", "[ModerationStatus] <> N'REJECTED_HIDDEN' OR ([ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ModerationReason]))) > 0)");
                    table.CheckConstraint("CK_GroomingReview_ModerationStatus", "[ModerationStatus] IN (N'PENDING', N'APPROVED_PUBLIC', N'REJECTED_HIDDEN')");
                    table.CheckConstraint("CK_GroomingReview_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_GroomingReview_RevisionNumbers", "[LatestRevisionNumber] >= 1 AND ([PublishedRevisionNumber] IS NULL OR ([PublishedRevisionNumber] >= 1 AND [PublishedRevisionNumber] <= [LatestRevisionNumber]))");
                    table.ForeignKey(
                        name: "FK_GroomingReview_Appointment_Customer",
                        columns: x => new { x.AppointmentId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GroomingReview_ModeratedByUser",
                        column: x => x.ModeratedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewRevision",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroomingReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    Rating = table.Column<byte>(type: "tinyint", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                    ModerationStatus = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ModeratedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModeratedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ModerationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewRevision", x => x.Id);
                    table.CheckConstraint("CK_ReviewRevision_ExactlyOneRoot", "([StayReviewId] IS NOT NULL AND [GroomingReviewId] IS NULL) OR ([StayReviewId] IS NULL AND [GroomingReviewId] IS NOT NULL)");
                    table.CheckConstraint("CK_ReviewRevision_RejectionReason", "[ModerationStatus] <> N'REJECTED_HIDDEN' OR ([ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ModerationReason]))) > 0)");
                    table.CheckConstraint("CK_ReviewRevision_Status", "[ModerationStatus] IN (N'PENDING', N'APPROVED_PUBLIC', N'REJECTED_HIDDEN')");
                    table.CheckConstraint("CK_ReviewRevision_Values", "[RevisionNumber] >= 1 AND [Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_ReviewRevision_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewRevision_AspNetUsers_ModeratedByUserId",
                        column: x => x.ModeratedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewRevision_GroomingReview_GroomingReviewId",
                        column: x => x.GroomingReviewId,
                        principalSchema: "dbo",
                        principalTable: "GroomingReview",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewRevision_StayReview_StayReviewId",
                        column: x => x.StayReviewId,
                        principalSchema: "dbo",
                        principalTable: "StayReview",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_StayReview_RevisionNumbers",
                schema: "dbo",
                table: "StayReview",
                sql: "[LatestRevisionNumber] >= 0 AND ([PublishedRevisionNumber] IS NULL OR ([PublishedRevisionNumber] >= 1 AND [PublishedRevisionNumber] <= [LatestRevisionNumber]))");

            migrationBuilder.CreateIndex(
                name: "IX_GroomingReview_AppointmentId_CustomerId",
                schema: "dbo",
                table: "GroomingReview",
                columns: new[] { "AppointmentId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_GroomingReview_ModeratedByUserId",
                schema: "dbo",
                table: "GroomingReview",
                column: "ModeratedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_GroomingReview_AppointmentId",
                schema: "dbo",
                table: "GroomingReview",
                column: "AppointmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewRevision_CreatedByUserId",
                schema: "dbo",
                table: "ReviewRevision",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewRevision_ModeratedByUserId",
                schema: "dbo",
                table: "ReviewRevision",
                column: "ModeratedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ReviewRevision_Grooming_Version",
                schema: "dbo",
                table: "ReviewRevision",
                columns: new[] { "GroomingReviewId", "RevisionNumber" },
                unique: true,
                filter: "[GroomingReviewId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_ReviewRevision_Stay_Version",
                schema: "dbo",
                table: "ReviewRevision",
                columns: new[] { "StayReviewId", "RevisionNumber" },
                unique: true,
                filter: "[StayReviewId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReviewRevision",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GroomingReview",
                schema: "dbo");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StayReview_RevisionNumbers",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_GroomingAppointment_Id_CustomerId",
                schema: "dbo",
                table: "GroomingAppointment");

            migrationBuilder.DropColumn(
                name: "LatestRevisionNumber",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.DropColumn(
                name: "PublishedAtUtc",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.DropColumn(
                name: "PublishedRevisionNumber",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.DropColumn(
                name: "ServiceSnapshotJson",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.DropColumn(
                name: "WithdrawnAtUtc",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StayReview_Comment",
                schema: "dbo",
                table: "StayReview",
                sql: "LEN(LTRIM(RTRIM([Comment]))) > 0");
        }
    }
}
