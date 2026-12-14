using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetHotel.Infrastructure.Persistence.Migrations;

public partial class AddM7RoomCapacityHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "RoomCapacityEvent", schema: "dbo",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                RoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                InService = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_RoomCapacityEvent", x => x.Id));
        migrationBuilder.CreateIndex(name: "IX_RoomCapacityEvent_Room_Time", table: "RoomCapacityEvent",
            columns: new[] { "RoomId", "AtUtc", "Id" }, schema: "dbo");
        // A transaction-locked baseline avoids inventing past states or losing concurrent updates.
        migrationBuilder.Sql("""
            DECLARE @locked bigint;
            SELECT @locked = COUNT_BIG(*) FROM dbo.Room WITH (TABLOCKX, HOLDLOCK);
            DECLARE @at datetime2(7) = SYSUTCDATETIME();
            INSERT dbo.RoomCapacityEvent(RoomId, AtUtc, InService) VALUES(NULL, @at, 0);
            INSERT dbo.RoomCapacityEvent(RoomId, AtUtc, InService)
            SELECT Id, @at, CASE WHEN IsActive = 1 AND OperationalStatus IN (N'AVAILABLE', N'CLEANING') THEN 1 ELSE 0 END
            FROM dbo.Room;
            """);
        migrationBuilder.Sql("""
            EXEC(N'CREATE TRIGGER dbo.TR_Room_CapacityHistory ON dbo.Room
            WITH EXECUTE AS OWNER
            AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                DECLARE @at datetime2(7) = SYSUTCDATETIME();
                INSERT dbo.RoomCapacityEvent(RoomId, AtUtc, InService)
                SELECT COALESCE(i.Id, d.Id), @at,
                    CASE WHEN i.IsActive = 1 AND i.OperationalStatus IN (N''AVAILABLE'', N''CLEANING'') THEN 1 ELSE 0 END
                FROM inserted i FULL OUTER JOIN deleted d ON i.Id = d.Id
                WHERE i.Id IS NULL OR d.Id IS NULL OR
                    (CASE WHEN i.IsActive = 1 AND i.OperationalStatus IN (N''AVAILABLE'', N''CLEANING'') THEN 1 ELSE 0 END)
                    <> (CASE WHEN d.IsActive = 1 AND d.OperationalStatus IN (N''AVAILABLE'', N''CLEANING'') THEN 1 ELSE 0 END);
            END');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM dbo.RoomCapacityEvent WHERE RoomId IS NOT NULL
                       AND AtUtc > (SELECT MIN(AtUtc) FROM dbo.RoomCapacityEvent WHERE RoomId IS NULL))
                THROW 51000, 'Room capacity history must be preserved before rollback.', 1;
            DROP TRIGGER dbo.TR_Room_CapacityHistory;
            """);
        migrationBuilder.DropTable("RoomCapacityEvent", "dbo");
    }
}
