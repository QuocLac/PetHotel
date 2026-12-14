using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PetHotel.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261121120000_AddPetCareIntakeSnapshot")]
public sealed class AddPetCareIntakeSnapshot : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("IntakeHoldReason", "BookingPetItem", "nvarchar(500)",
            maxLength: 500, schema: "dbo", nullable: true);
        migrationBuilder.AddColumn<string>("IntakeObservationOnHold", "BookingPetItem", "nvarchar(1000)",
            maxLength: 1000, schema: "dbo", nullable: true);
        migrationBuilder.AddColumn<string>("VerificationSource", "PetVaccination", "nvarchar(15)",
            maxLength: 15, schema: "dbo", nullable: true);
        migrationBuilder.AddColumn<string>("IntakeCareSnapshotJson", "StayRecord", "nvarchar(max)",
            schema: "dbo", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("IntakeCareSnapshotJson", "StayRecord", "dbo");
        migrationBuilder.DropColumn("VerificationSource", "PetVaccination", "dbo");
        migrationBuilder.DropColumn("IntakeObservationOnHold", "BookingPetItem", "dbo");
        migrationBuilder.DropColumn("IntakeHoldReason", "BookingPetItem", "dbo");
    }
}
