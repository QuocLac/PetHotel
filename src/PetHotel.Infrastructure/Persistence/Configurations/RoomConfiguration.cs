using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Room", "dbo", t =>
        {
            t.HasTrigger("TR_Room_CapacityHistory");
            t.HasCheckConstraint(
                "CK_Room_OperationalStatus",
                "[OperationalStatus] IN (N'AVAILABLE', N'CLEANING', N'MAINTENANCE', N'OUT_OF_SERVICE')");
            t.HasCheckConstraint("CK_Room_SlotCapacity", "[SlotCapacity] >= 1 AND [SlotCapacity] <= 10");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.RoomTypeId).IsRequired();
        builder.Property(x => x.RoomCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.FloorOrZone).HasMaxLength(50);
        builder.Property(x => x.OperationalStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.SlotCapacity).IsRequired().HasDefaultValue(1);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(x => x.RoomCode)
            .HasDatabaseName("UX_Room_RoomCode")
            .IsUnique();

        builder.HasIndex(x => new { x.RoomTypeId, x.OperationalStatus, x.IsActive })
            .HasDatabaseName("IX_Room_AvailabilityLookup")
            .IncludeProperties(x => new { x.RoomCode, x.SlotCapacity });

        builder.HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Room_RoomType");
    }
}
