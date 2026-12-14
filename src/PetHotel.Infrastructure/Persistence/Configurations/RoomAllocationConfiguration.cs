using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomAllocationConfiguration : IEntityTypeConfiguration<RoomAllocation>
{
    public void Configure(EntityTypeBuilder<RoomAllocation> builder)
    {
        builder.ToTable("RoomAllocation", "dbo", t =>
        {
            t.HasCheckConstraint("CK_RoomAllocation_Dates", "[AllocatedToDate] > [AllocatedFromDate]");
            t.HasCheckConstraint(
                "CK_RoomAllocation_EffectiveTo",
                "[EffectiveToDate] >= [AllocatedFromDate] AND [EffectiveToDate] <= [AllocatedToDate]");
            t.HasCheckConstraint("CK_RoomAllocation_Slot", "[SlotNumber] >= 1 AND [SlotNumber] <= 10");
            t.HasCheckConstraint(
                "CK_RoomAllocation_Status",
                "[AllocationStatus] IN (N'ACTIVE', N'COMPLETED', N'RELEASED')");
            t.HasCheckConstraint(
                "CK_RoomAllocation_StatusLifecycle",
                "([AllocationStatus] IN (N'ACTIVE', N'COMPLETED') AND [EffectiveToDate] > [AllocatedFromDate] AND [ReleasedAtUtc] IS NULL AND [ReleaseReason] IS NULL) OR ([AllocationStatus] = N'RELEASED' AND [EffectiveToDate] = [AllocatedFromDate] AND [ReleasedAtUtc] IS NOT NULL AND [ReleaseReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ReleaseReason]))) > 0)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BookingPetItemId).IsRequired();
        builder.Property(x => x.PetId).IsRequired();
        builder.Property(x => x.RoomId).IsRequired();
        builder.Property(x => x.SlotNumber).IsRequired().HasDefaultValue(1);
        builder.Property(x => x.AllocatedFromDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.AllocatedToDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.EffectiveToDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.AllocationStatus).HasMaxLength(20).IsRequired();
        builder.Property(x => x.AllocatedByUserId).IsRequired();
        builder.Property(x => x.AllocatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ReleasedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ReleaseReason).HasMaxLength(300);

        builder.HasAlternateKey(x => new
        {
            x.Id,
            x.RoomId,
            x.SlotNumber,
            x.PetId,
            x.AllocatedFromDate,
            x.AllocatedToDate
        }).HasName("AK_RoomAllocation_NightKey");

        builder.HasIndex(x => new { x.BookingPetItemId, x.AllocationStatus, x.AllocatedFromDate })
            .HasDatabaseName("IX_RoomAllocation_BookingPetItem");

        builder.HasOne<BookingPetItem>()
            .WithMany()
            .HasForeignKey(x => new { x.BookingPetItemId, x.PetId })
            .HasPrincipalKey(x => new { x.Id, x.PetId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomAllocation_BookingPetItem_Pet");

        builder.HasOne<Room>()
            .WithMany()
            .HasForeignKey(x => x.RoomId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomAllocation_Room");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.AllocatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomAllocation_AllocatedByUser");
    }
}
