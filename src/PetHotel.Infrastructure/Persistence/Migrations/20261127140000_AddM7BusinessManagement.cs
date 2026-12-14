using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddM7BusinessManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_BookingChargeLine_RoomNightContract",
                schema: "dbo",
                table: "BookingChargeLine");

            migrationBuilder.AddColumn<bool>(
                name: "AllowWithPricePrograms",
                schema: "dbo",
                table: "PromotionCode",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Audience",
                schema: "dbo",
                table: "PromotionCode",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "BudgetVnd",
                schema: "dbo",
                table: "PromotionCode",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RoomTypeId",
                schema: "dbo",
                table: "PromotionCode",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceSnapshot",
                schema: "dbo",
                table: "GroomingLine",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceSnapshot",
                schema: "dbo",
                table: "BookingChargeLine",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BusinessPriceProgram",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Service = table.Column<int>(type: "int", nullable: false),
                    Species = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    MinWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MaxWeightKg = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    MinMinutes = table.Column<int>(type: "int", nullable: true),
                    MaxMinutes = table.Column<int>(type: "int", nullable: true),
                    MinPets = table.Column<int>(type: "int", nullable: true),
                    MaxPets = table.Column<int>(type: "int", nullable: true),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    Weekdays = table.Column<int>(type: "int", nullable: false),
                    FromTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    ToTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    Adjustment = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Stackable = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StoppedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StopReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessPriceProgram", x => x.Id);
                    table.CheckConstraint("CK_BusinessPriceProgram_Amount", "([Adjustment] = 0 AND [Value] BETWEEN -100 AND 300 AND [Value] <> 0) OR ([Adjustment] = 1 AND [Value] <> 0 AND [Value] BETWEEN -1000000000 AND 1000000000 AND FLOOR([Value]) = [Value]) OR ([Adjustment] = 2 AND [Value] BETWEEN 0 AND 1000000000 AND FLOOR([Value]) = [Value] AND [Stackable] = 0)");
                    table.CheckConstraint("CK_BusinessPriceProgram_Dates", "[From] <= [To] AND ([StoppedAtUtc] IS NULL OR [StoppedAtUtc] >= [PublishedAtUtc] AND [PublishedAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_BusinessPriceProgram_Scope", "[Service] BETWEEN 0 AND 3 AND [Weekdays] BETWEEN 1 AND 127 AND [Priority] BETWEEN 0 AND 1000");
                    table.ForeignKey(
                        name: "FK_BusinessPriceProgram_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CatalogRateRevision",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Service = table.Column<int>(type: "int", nullable: false),
                    SourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogRateRevision", x => x.Id);
                    table.CheckConstraint("CK_CatalogRateRevision_Values", "[Service] IN (2,3) AND [From] <= [To] AND [Amount] >= 0");
                    table.ForeignKey(
                        name: "FK_CatalogRateRevision_AspNetUsers_PublishedBy",
                        column: x => x.PublishedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClosedCostMonth",
                schema: "dbo",
                columns: table => new
                {
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    ConfirmedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AllocationWeights = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosedCostMonth", x => x.Month);
                    table.CheckConstraint("CK_ClosedCostMonth_Values", "DAY([Month]) = 1 AND ISJSON([AllocationWeights]) = 1");
                    table.ForeignKey(
                        name: "FK_ClosedCostMonth_AspNetUsers_ConfirmedBy",
                        column: x => x.ConfirmedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecurringCostPlan",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    FirstMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    LastMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDay = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<int>(type: "int", nullable: false),
                    Behavior = table.Column<int>(type: "int", nullable: false),
                    Service = table.Column<int>(type: "int", nullable: false),
                    Driver = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurringCostPlan", x => x.Id);
                    table.CheckConstraint("CK_RecurringCostPlan_Amount", "[Amount] BETWEEN 1 AND 1000000000000");
                    table.CheckConstraint("CK_RecurringCostPlan_Classification", "[Category] BETWEEN 0 AND 8 AND [Behavior] IN (0,1) AND [Service] BETWEEN 0 AND 2 AND (([Service] = 0 AND [Driver] BETWEEN 1 AND 4) OR ([Service] IN (1,2) AND [Driver] = 0))");
                    table.CheckConstraint("CK_RecurringCostPlan_Dates", "DAY([FirstMonth]) = 1 AND DAY([LastMonth]) = 1 AND [FirstMonth] <= [LastMonth] AND [DueDay] BETWEEN 1 AND 31");
                    table.ForeignKey(
                        name: "FK_RecurringCostPlan_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BusinessPriceTarget",
                schema: "dbo",
                columns: table => new
                {
                    ProgramId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessPriceTarget", x => new { x.ProgramId, x.CatalogId });
                    table.ForeignKey(
                        name: "FK_BusinessPriceTarget_BusinessPriceProgram_ProgramId",
                        column: x => x.ProgramId,
                        principalSchema: "dbo",
                        principalTable: "BusinessPriceProgram",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OperatingCost",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AdjustsId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurrenceMonth = table.Column<DateOnly>(type: "date", nullable: true),
                    IncurredOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Category = table.Column<int>(type: "int", nullable: false),
                    Behavior = table.Column<int>(type: "int", nullable: false),
                    Service = table.Column<int>(type: "int", nullable: false),
                    Driver = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperatingCost", x => x.Id);
                    table.CheckConstraint("CK_OperatingCost_Amount", "ABS([Amount]) <= 1000000000000 AND (([AdjustsId] IS NULL AND [Amount] > 0) OR ([AdjustsId] <> [Id] AND [Amount] <> 0))");
                    table.CheckConstraint("CK_OperatingCost_Classification", "[Category] BETWEEN 0 AND 8 AND [Behavior] IN (0,1) AND [Service] BETWEEN 0 AND 2 AND (([Service] = 0 AND [Driver] BETWEEN 1 AND 4) OR ([Service] IN (1,2) AND [Driver] = 0))");
                    table.CheckConstraint("CK_OperatingCost_Plan", "([PlanId] IS NULL AND [OccurrenceMonth] IS NULL) OR ([PlanId] IS NOT NULL AND [AdjustsId] IS NULL AND [OccurrenceMonth] IS NOT NULL AND DAY([OccurrenceMonth]) = 1 AND YEAR([OccurrenceMonth]) = YEAR([IncurredOn]) AND MONTH([OccurrenceMonth]) = MONTH([IncurredOn]))");
                    table.ForeignKey(
                        name: "FK_OperatingCost_AspNetUsers_RecordedBy",
                        column: x => x.RecordedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperatingCost_OperatingCost_AdjustsId",
                        column: x => x.AdjustsId,
                        principalSchema: "dbo",
                        principalTable: "OperatingCost",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperatingCost_RecurringCostPlan_PlanId",
                        column: x => x.PlanId,
                        principalSchema: "dbo",
                        principalTable: "RecurringCostPlan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OperatingCostPayment",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CostId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperatingCostPayment", x => x.Id);
                    table.CheckConstraint("CK_OperatingCostPayment_Amount", "[Amount] BETWEEN 1 AND 1000000000000");
                    table.ForeignKey(
                        name: "FK_OperatingCostPayment_AspNetUsers_RecordedBy",
                        column: x => x.RecordedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperatingCostPayment_OperatingCost_CostId",
                        column: x => x.CostId,
                        principalSchema: "dbo",
                        principalTable: "OperatingCost",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionCode_RoomTypeId",
                schema: "dbo",
                table: "PromotionCode",
                column: "RoomTypeId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PromotionCode_BudgetAndAudience",
                schema: "dbo",
                table: "PromotionCode",
                sql: "([BudgetVnd] IS NULL OR [BudgetVnd] > 0) AND [Audience] IN (0,1,2)");

            migrationBuilder.CreateIndex(
                name: "UX_BookingChargeLine_SingleActiveTimedRoomRate",
                schema: "dbo",
                table: "BookingChargeLine",
                column: "BookingPetItemId",
                unique: true,
                filter: "[LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [IsActive] = 1 AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BookingChargeLine_RoomNightContract",
                schema: "dbo",
                table: "BookingChargeLine",
                sql: "([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] = N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL) OR ([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] <> N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NOT NULL AND [Quantity] = 1 AND [LineAmount] = [UnitAmount]) OR ([LineType] NOT IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPriceProgram_CreatedBy",
                schema: "dbo",
                table: "BusinessPriceProgram",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPriceProgram_Service_From_To",
                schema: "dbo",
                table: "BusinessPriceProgram",
                columns: new[] { "Service", "From", "To" },
                filter: "[PublishedAtUtc] IS NOT NULL AND [StoppedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPriceTarget_CatalogId",
                schema: "dbo",
                table: "BusinessPriceTarget",
                column: "CatalogId");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogRateRevision_PublishedBy",
                schema: "dbo",
                table: "CatalogRateRevision",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogRateRevision_Service_SourceId_From",
                schema: "dbo",
                table: "CatalogRateRevision",
                columns: new[] { "Service", "SourceId", "From" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClosedCostMonth_ConfirmedBy",
                schema: "dbo",
                table: "ClosedCostMonth",
                column: "ConfirmedBy");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCost_AdjustsId",
                schema: "dbo",
                table: "OperatingCost",
                column: "AdjustsId");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCost_IncurredOn_Id",
                schema: "dbo",
                table: "OperatingCost",
                columns: new[] { "IncurredOn", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCost_PlanId_OccurrenceMonth",
                schema: "dbo",
                table: "OperatingCost",
                columns: new[] { "PlanId", "OccurrenceMonth" },
                unique: true,
                filter: "[PlanId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCost_RecordedBy",
                schema: "dbo",
                table: "OperatingCost",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCostPayment_CostId",
                schema: "dbo",
                table: "OperatingCostPayment",
                column: "CostId");

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCostPayment_PaidOn_Id",
                schema: "dbo",
                table: "OperatingCostPayment",
                columns: new[] { "PaidOn", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCostPayment_RecordedBy",
                schema: "dbo",
                table: "OperatingCostPayment",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCostPlan_CreatedBy",
                schema: "dbo",
                table: "RecurringCostPlan",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringCostPlan_FirstMonth_LastMonth",
                schema: "dbo",
                table: "RecurringCostPlan",
                columns: new[] { "FirstMonth", "LastMonth" });

            migrationBuilder.AddForeignKey(
                name: "FK_PromotionCode_RoomType_RoomTypeId",
                schema: "dbo",
                table: "PromotionCode",
                column: "RoomTypeId",
                principalSchema: "dbo",
                principalTable: "RoomType",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PromotionCode_RoomType_RoomTypeId",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropTable(
                name: "BusinessPriceTarget",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CatalogRateRevision",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ClosedCostMonth",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "OperatingCostPayment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BusinessPriceProgram",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "OperatingCost",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RecurringCostPlan",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_PromotionCode_RoomTypeId",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PromotionCode_BudgetAndAudience",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropIndex(
                name: "UX_BookingChargeLine_SingleActiveTimedRoomRate",
                schema: "dbo",
                table: "BookingChargeLine");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BookingChargeLine_RoomNightContract",
                schema: "dbo",
                table: "BookingChargeLine");

            migrationBuilder.DropColumn(
                name: "AllowWithPricePrograms",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropColumn(
                name: "Audience",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropColumn(
                name: "BudgetVnd",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropColumn(
                name: "RoomTypeId",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropColumn(
                name: "PriceSnapshot",
                schema: "dbo",
                table: "GroomingLine");

            migrationBuilder.DropColumn(
                name: "PriceSnapshot",
                schema: "dbo",
                table: "BookingChargeLine");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BookingChargeLine_RoomNightContract",
                schema: "dbo",
                table: "BookingChargeLine",
                sql: "([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] = N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL) OR ([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] <> N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NOT NULL AND [Quantity] = 1 AND [LineAmount] = [UnitAmount]) OR ([LineType] NOT IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL)");
        }
    }
}
