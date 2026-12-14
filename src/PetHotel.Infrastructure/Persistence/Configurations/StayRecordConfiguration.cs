using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class StayRecordConfiguration : IEntityTypeConfiguration<StayRecord>
{
    public void Configure(EntityTypeBuilder<StayRecord> builder)
    {
        builder.ToTable("StayRecord", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_StayRecord_StayStatus",
                "[StayStatus] IN (N'CHECKED_IN', N'CHECKED_OUT', N'INTERRUPTED_MEDICAL')");
            t.HasCheckConstraint(
                "CK_StayRecord_Weights",
                "[CheckInWeightKg] > 0 AND ([CheckOutWeightKg] IS NULL OR [CheckOutWeightKg] > 0)");
            t.HasCheckConstraint(
                "CK_StayRecord_CheckOutTime",
                "[CheckedOutAtUtc] IS NULL OR [CheckedOutAtUtc] >= [CheckedInAtUtc]");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BookingPetItemId).IsRequired();
        builder.Property(x => x.AssignedRoomId).IsRequired();
        builder.Property(x => x.StayStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.CheckedInAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.CheckedInByUserId).IsRequired();
        builder.Property(x => x.CheckInWeightKg).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.VaccineVerifiedAtCheckIn).IsRequired();
        builder.Property(x => x.VaccineVerificationSummarySnapshot).HasMaxLength(500).IsRequired();
        builder.Property(x => x.IntakeHealthConditionNote).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.HandedOverByPersonName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.HandedOverByPersonPhone).HasMaxLength(20);
        builder.Property(x => x.CheckedOutAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.CheckedOutByUserId).IsRequired(false);
        builder.Property(x => x.CheckOutWeightKg).HasPrecision(5, 2);
        builder.Property(x => x.CheckoutHealthConditionNote).HasMaxLength(1000);
        builder.Property(x => x.ReceivedByPersonName).HasMaxLength(150);
        builder.Property(x => x.ReceivedByPersonPhone).HasMaxLength(20);
        builder.Property(x => x.BelongingsReturnedConfirmed).IsRequired(false);
        builder.Property(x => x.SettlementConfirmedAtCheckout).IsRequired(false);

        builder.HasIndex(x => x.BookingPetItemId)
            .HasDatabaseName("UX_StayRecord_BookingPetItem")
            .IsUnique();

        builder.HasOne<BookingPetItem>()
            .WithOne()
            .HasForeignKey<StayRecord>(x => x.BookingPetItemId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayRecord_BookingPetItem");

        builder.HasOne<Room>()
            .WithMany()
            .HasForeignKey(x => x.AssignedRoomId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayRecord_AssignedRoom");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CheckedInByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayRecord_CheckedInByUser");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CheckedOutByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayRecord_CheckedOutByUser");
    }
}
