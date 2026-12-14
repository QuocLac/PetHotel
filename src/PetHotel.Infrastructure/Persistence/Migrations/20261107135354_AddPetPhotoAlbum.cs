using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPetPhotoAlbum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_MediaAsset_AssetCategory",
                schema: "dbo",
                table: "MediaAsset");

            migrationBuilder.CreateTable(
                name: "PetPhoto",
                schema: "dbo",
                columns: table => new
                {
                    MediaAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetPhoto", x => x.MediaAssetId);
                    table.ForeignKey(
                        name: "FK_PetPhoto_MediaAsset_MediaAssetId",
                        column: x => x.MediaAssetId,
                        principalSchema: "dbo",
                        principalTable: "MediaAsset",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PetPhoto_Pet_PetId",
                        column: x => x.PetId,
                        principalSchema: "dbo",
                        principalTable: "Pet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MediaAsset_AssetCategory",
                schema: "dbo",
                table: "MediaAsset",
                sql: "[AssetCategory] IN (N'ROOM_TYPE_PUBLIC', N'PET_AVATAR', N'PET_ALBUM', N'VACCINE_CERTIFICATE', N'STAY_CARE_UPDATE', N'INCIDENT_EVIDENCE')");

            migrationBuilder.CreateIndex(
                name: "IX_PetPhoto_PetId_CreatedAtUtc_MediaAssetId",
                schema: "dbo",
                table: "PetPhoto",
                columns: new[] { "PetId", "CreatedAtUtc", "MediaAssetId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PetPhoto",
                schema: "dbo");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MediaAsset_AssetCategory",
                schema: "dbo",
                table: "MediaAsset");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MediaAsset_AssetCategory",
                schema: "dbo",
                table: "MediaAsset",
                sql: "[AssetCategory] IN (N'ROOM_TYPE_PUBLIC', N'PET_AVATAR', N'VACCINE_CERTIFICATE', N'STAY_CARE_UPDATE', N'INCIDENT_EVIDENCE')");
        }
    }
}
