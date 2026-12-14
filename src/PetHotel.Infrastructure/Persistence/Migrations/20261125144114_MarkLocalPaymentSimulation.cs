using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MarkLocalPaymentSimulation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSimulated",
                schema: "dbo",
                table: "VnPaySandboxPayment",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_VnPaySandboxPayment_Simulation",
                schema: "dbo",
                table: "VnPaySandboxPayment",
                sql: "[IsSimulated] = 0 OR [ProviderTransactionId] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_VnPaySandboxPayment_Simulation",
                schema: "dbo",
                table: "VnPaySandboxPayment");

            migrationBuilder.DropColumn(
                name: "IsSimulated",
                schema: "dbo",
                table: "VnPaySandboxPayment");
        }
    }
}
