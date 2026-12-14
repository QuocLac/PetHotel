using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations;

public partial class AddM7VoucherAutoApply : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "AutoApply", schema: "dbo", table: "PromotionCode",
            type: "bit", nullable: false, defaultValue: false);
        migrationBuilder.AddCheckConstraint(name: "CK_PromotionCode_AutoPublic", schema: "dbo",
            table: "PromotionCode", sql: "[AutoApply] = 0 OR [IsPubliclyListed] = 1");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(name: "CK_PromotionCode_AutoPublic", schema: "dbo", table: "PromotionCode");
        migrationBuilder.DropColumn(name: "AutoApply", schema: "dbo", table: "PromotionCode");
    }
}
