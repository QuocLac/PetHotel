using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddM61ReviewsAndSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReplyRevisionNumber",
                schema: "dbo",
                table: "StayReview",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReplyRevisionNumber",
                schema: "dbo",
                table: "GroomingReview",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ReviewInvitation",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EligibleAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DeadlineUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ServiceSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    OptedOutAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    StoppedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewInvitation", x => x.Id);
                    table.CheckConstraint("CK_ReviewInvitation_Source", "([BookingId] IS NOT NULL AND [AppointmentId] IS NULL) OR ([BookingId] IS NULL AND [AppointmentId] IS NOT NULL AND [RoomTypeId] IS NULL)");
                    table.CheckConstraint("CK_ReviewInvitation_Window", "[DeadlineUtc] = DATEADD(day, 14, [EligibleAtUtc]) AND [Stage] BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_ReviewInvitation_Booking_BookingId_CustomerId",
                        columns: x => new { x.BookingId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "Booking",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewInvitation_GroomingAppointment_AppointmentId_CustomerId",
                        columns: x => new { x.AppointmentId, x.CustomerId },
                        principalSchema: "dbo",
                        principalTable: "GroomingAppointment",
                        principalColumns: new[] { "Id", "CustomerId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewInvitation_RoomType_RoomTypeId",
                        column: x => x.RoomTypeId,
                        principalSchema: "dbo",
                        principalTable: "RoomType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewMedia",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalRevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Image = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Thumbnail = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewMedia", x => x.Id);
                    table.CheckConstraint("CK_ReviewMedia_Bytes", "DATALENGTH([Image]) BETWEEN 1 AND 2097152 AND DATALENGTH([Thumbnail]) BETWEEN 1 AND 2097152");
                    table.ForeignKey(
                        name: "FK_ReviewMedia_ReviewRevision_OriginalRevisionId",
                        column: x => x.OriginalRevisionId,
                        principalSchema: "dbo",
                        principalTable: "ReviewRevision",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewReport",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewRevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReporterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ResolvedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewReport", x => x.Id);
                    table.CheckConstraint("CK_ReviewReport_Category", "[Category] IN (N'Privacy',N'HarassmentOrAbuse',N'SpamOrFraud',N'IllegalOrUnsafeContent',N'UnrelatedContent')");
                    table.CheckConstraint("CK_ReviewReport_Reason", "LEN(LTRIM(RTRIM([Reason]))) > 0");
                    table.CheckConstraint("CK_ReviewReport_Resolution", "([Status]=N'OPEN' AND [ResolvedByUserId] IS NULL AND [ResolvedAtUtc] IS NULL AND [Resolution] IS NULL) OR ([Status] IN (N'DISMISSED',N'REVIEWED') AND [ResolvedByUserId] IS NOT NULL AND [ResolvedAtUtc] IS NOT NULL AND [Resolution] IS NOT NULL AND LEN(LTRIM(RTRIM([Resolution]))) > 0)");
                    table.ForeignKey(
                        name: "FK_ReviewReport_AspNetUsers_ReporterUserId",
                        column: x => x.ReporterUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewReport_AspNetUsers_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewReport_ReviewRevision_ReviewRevisionId",
                        column: x => x.ReviewRevisionId,
                        principalSchema: "dbo",
                        principalTable: "ReviewRevision",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewSupportLink",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupportRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StayReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroomingReviewId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewSupportLink", x => x.Id);
                    table.CheckConstraint("CK_ReviewSupportLink_Root", "([StayReviewId] IS NOT NULL AND [GroomingReviewId] IS NULL) OR ([StayReviewId] IS NULL AND [GroomingReviewId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ReviewSupportLink_GroomingReview_GroomingReviewId",
                        column: x => x.GroomingReviewId,
                        principalSchema: "dbo",
                        principalTable: "GroomingReview",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewSupportLink_StayReview_StayReviewId",
                        column: x => x.StayReviewId,
                        principalSchema: "dbo",
                        principalTable: "StayReview",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewSupportLink_SupportRequest_SupportRequestId",
                        column: x => x.SupportRequestId,
                        principalSchema: "dbo",
                        principalTable: "SupportRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupportConversationRead",
                schema: "dbo",
                columns: table => new
                {
                    SupportRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastReadMessageId = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportConversationRead", x => new { x.SupportRequestId, x.UserId });
                    table.CheckConstraint("CK_SupportConversationRead_Cursor", "[LastReadMessageId] >= 0");
                    table.ForeignKey(
                        name: "FK_SupportConversationRead_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupportConversationRead_SupportRequest_SupportRequestId",
                        column: x => x.SupportRequestId,
                        principalSchema: "dbo",
                        principalTable: "SupportRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupportMessage",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupportRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Image = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    Thumbnail = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportMessage", x => x.Id);
                    table.CheckConstraint("CK_SupportMessage_Body", "LEN(LTRIM(RTRIM([Body]))) BETWEEN 1 AND 2000");
                    table.CheckConstraint("CK_SupportMessage_Photo", "([Image] IS NULL AND [Thumbnail] IS NULL) OR ([Image] IS NOT NULL AND [Thumbnail] IS NOT NULL AND DATALENGTH([Image]) BETWEEN 1 AND 2097152 AND DATALENGTH([Thumbnail]) BETWEEN 1 AND 2097152 AND [SenderRole] <> N'AI_CONTEXT')");
                    table.CheckConstraint("CK_SupportMessage_Role", "[SenderRole] IN (N'CUSTOMER',N'STAFF',N'AI_CONTEXT')");
                    table.ForeignKey(
                        name: "FK_SupportMessage_AspNetUsers_SenderUserId",
                        column: x => x.SenderUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupportMessage_SupportRequest_SupportRequestId",
                        column: x => x.SupportRequestId,
                        principalSchema: "dbo",
                        principalTable: "SupportRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewRevisionMedia",
                schema: "dbo",
                columns: table => new
                {
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewRevisionMedia", x => new { x.RevisionId, x.MediaId });
                    table.CheckConstraint("CK_ReviewRevisionMedia_Position", "[Position] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_ReviewRevisionMedia_ReviewMedia_MediaId",
                        column: x => x.MediaId,
                        principalSchema: "dbo",
                        principalTable: "ReviewMedia",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewRevisionMedia_ReviewRevision_RevisionId",
                        column: x => x.RevisionId,
                        principalSchema: "dbo",
                        principalTable: "ReviewRevision",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInvitation_AppointmentId",
                schema: "dbo",
                table: "ReviewInvitation",
                column: "AppointmentId",
                unique: true,
                filter: "[AppointmentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInvitation_AppointmentId_CustomerId",
                schema: "dbo",
                table: "ReviewInvitation",
                columns: new[] { "AppointmentId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInvitation_BookingId",
                schema: "dbo",
                table: "ReviewInvitation",
                column: "BookingId",
                unique: true,
                filter: "[BookingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInvitation_BookingId_CustomerId",
                schema: "dbo",
                table: "ReviewInvitation",
                columns: new[] { "BookingId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInvitation_RoomTypeId",
                schema: "dbo",
                table: "ReviewInvitation",
                column: "RoomTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInvitation_StoppedAtUtc_DeadlineUtc",
                schema: "dbo",
                table: "ReviewInvitation",
                columns: new[] { "StoppedAtUtc", "DeadlineUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewMedia_OriginalRevisionId",
                schema: "dbo",
                table: "ReviewMedia",
                column: "OriginalRevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReport_ReporterUserId",
                schema: "dbo",
                table: "ReviewReport",
                column: "ReporterUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReport_ResolvedByUserId",
                schema: "dbo",
                table: "ReviewReport",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReport_ReviewRevisionId_ReporterUserId",
                schema: "dbo",
                table: "ReviewReport",
                columns: new[] { "ReviewRevisionId", "ReporterUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewReport_Status_CreatedAtUtc",
                schema: "dbo",
                table: "ReviewReport",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewRevisionMedia_MediaId",
                schema: "dbo",
                table: "ReviewRevisionMedia",
                column: "MediaId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewRevisionMedia_RevisionId_Position",
                schema: "dbo",
                table: "ReviewRevisionMedia",
                columns: new[] { "RevisionId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewSupportLink_GroomingReviewId",
                schema: "dbo",
                table: "ReviewSupportLink",
                column: "GroomingReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewSupportLink_StayReviewId",
                schema: "dbo",
                table: "ReviewSupportLink",
                column: "StayReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewSupportLink_SupportRequestId_GroomingReviewId",
                schema: "dbo",
                table: "ReviewSupportLink",
                columns: new[] { "SupportRequestId", "GroomingReviewId" },
                unique: true,
                filter: "[GroomingReviewId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewSupportLink_SupportRequestId_StayReviewId",
                schema: "dbo",
                table: "ReviewSupportLink",
                columns: new[] { "SupportRequestId", "StayReviewId" },
                unique: true,
                filter: "[StayReviewId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SupportConversationRead_UserId",
                schema: "dbo",
                table: "SupportConversationRead",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportMessage_SenderUserId",
                schema: "dbo",
                table: "SupportMessage",
                column: "SenderUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportMessage_SupportRequestId_Id",
                schema: "dbo",
                table: "SupportMessage",
                columns: new[] { "SupportRequestId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportMessage_SupportRequestId_SenderUserId_ClientMessageId",
                schema: "dbo",
                table: "SupportMessage",
                columns: new[] { "SupportRequestId", "SenderUserId", "ClientMessageId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReviewInvitation",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReviewReport",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReviewRevisionMedia",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReviewSupportLink",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SupportConversationRead",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SupportMessage",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ReviewMedia",
                schema: "dbo");

            migrationBuilder.DropColumn(
                name: "ReplyRevisionNumber",
                schema: "dbo",
                table: "StayReview");

            migrationBuilder.DropColumn(
                name: "ReplyRevisionNumber",
                schema: "dbo",
                table: "GroomingReview");
        }
    }
}
