using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomMaintenanceBlockConfiguration : IEntityTypeConfiguration<RoomMaintenanceBlock>
{
    public void Configure(EntityTypeBuilder<RoomMaintenanceBlock> builder)
    {
        builder.ToTable("RoomMaintenanceBlock", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_RoomMaintenanceBlock_BlockType",
                "[BlockType] IN (N'DEEP_CLEANING', N'REPAIR_MAINTENANCE', N'QUARANTINE_SANITIZATION', N'OUT_OF_SERVICE')");
            t.HasCheckConstraint(
                "CK_RoomMaintenanceBlock_Status",
                "[Status] IN (N'SCHEDULED', N'IN_PROGRESS', N'COMPLETED', N'CANCELLED')");
            t.HasCheckConstraint("CK_RoomMaintenanceBlock_Dates", "[EndDate] > [StartDate]");
            t.HasCheckConstraint("CK_RoomMaintenanceBlock_Reason", "LEN(LTRIM(RTRIM([Reason]))) > 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.RoomId).IsRequired();
        builder.Property(x => x.BlockType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.StartDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.EndDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.CompletedAtUtc).HasColumnType("datetime2(3)");

        builder.HasIndex(x => new { x.RoomId, x.StartDate, x.EndDate })
            .HasDatabaseName("IX_RoomMaintenanceBlock_RoomDates")
            .HasFilter("[Status] IN (N'SCHEDULED', N'IN_PROGRESS')");

        builder.HasOne<Room>()
            .WithMany()
            .HasForeignKey(x => x.RoomId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomMaintenanceBlock_Room");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomMaintenanceBlock_CreatedByUser");
    }
}
