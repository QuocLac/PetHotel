using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddM7BusinessReporting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPubliclyListed",
                schema: "dbo",
                table: "PromotionCode",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "PromotionCodeId",
                schema: "dbo",
                table: "OperatingCost",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StaffMinutesReference",
                schema: "dbo",
                table: "ClosedCostMonth",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperatingCost_PromotionCodeId",
                schema: "dbo",
                table: "OperatingCost",
                column: "PromotionCodeId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OperatingCost_Promotion",
                schema: "dbo",
                table: "OperatingCost",
                sql: "[PromotionCodeId] IS NULL OR [Category] = 6");

            migrationBuilder.AddForeignKey(
                name: "FK_OperatingCost_PromotionCode_PromotionCodeId",
                schema: "dbo",
                table: "OperatingCost",
                column: "PromotionCodeId",
                principalSchema: "dbo",
                principalTable: "PromotionCode",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OperatingCost_PromotionCode_PromotionCodeId",
                schema: "dbo",
                table: "OperatingCost");

            migrationBuilder.DropIndex(
                name: "IX_OperatingCost_PromotionCodeId",
                schema: "dbo",
                table: "OperatingCost");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OperatingCost_Promotion",
                schema: "dbo",
                table: "OperatingCost");

            migrationBuilder.DropColumn(
                name: "IsPubliclyListed",
                schema: "dbo",
                table: "PromotionCode");

            migrationBuilder.DropColumn(
                name: "PromotionCodeId",
                schema: "dbo",
                table: "OperatingCost");

            migrationBuilder.DropColumn(
                name: "StaffMinutesReference",
                schema: "dbo",
                table: "ClosedCostMonth");
        }
    }
}
