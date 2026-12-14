using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BookingPetItemConfiguration : IEntityTypeConfiguration<BookingPetItem>
{
    public void Configure(EntityTypeBuilder<BookingPetItem> builder)
    {
        builder.ToTable("BookingPetItem", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_BookingPetItem_SpeciesWeightRate",
                "[PetSpeciesSnapshot] IN (N'DOG', N'CAT') AND [PetWeightKgSnapshot] > 0 AND [QuotedBaseNightlyRate] >= 0");
            t.HasCheckConstraint(
                "CK_BookingPetItem_StayItemStatus",
                "[StayItemStatus] IN (N'PENDING', N'ALLOCATED', N'CHECKED_IN', N'CHECKED_OUT', N'CANCELLED')");
            t.HasCheckConstraint(
                "CK_BookingPetItem_ShareGroup",
                "[RoomShareGroupNo] IS NULL OR [RoomShareGroupNo] >= 1");
            t.HasCheckConstraint(
                "CK_BookingPetItem_TargetRoomGroup",
                "[TargetSharedRoomId] IS NULL OR [RoomShareGroupNo] IS NOT NULL");
            t.HasCheckConstraint(
                "CK_BookingPetItem_SharedRate",
                "[QuotedSharedNightlyRate] IS NULL OR ([QuotedSharedNightlyRate] >= 0 AND [QuotedSharedNightlyRate] <= [QuotedBaseNightlyRate])");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BookingId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.PetId).IsRequired();
        builder.Property(x => x.RequestedRoomTypeId).IsRequired();
        builder.Property(x => x.RoomShareGroupNo).IsRequired(false);
        builder.Property(x => x.TargetSharedRoomId).IsRequired(false);
        builder.Property(x => x.PetSpeciesSnapshot).HasMaxLength(20).IsRequired();
        builder.Property(x => x.PetWeightKgSnapshot).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.AppliedPricingTierId).IsRequired(false);
        builder.Property(x => x.QuotedBaseNightlyRate).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.QuotedSharedNightlyRate).HasPrecision(18, 0).IsRequired(false);
        builder.Property(x => x.SpecialCareNote).HasMaxLength(500);
        builder.Property(x => x.IntakeHoldReason).HasMaxLength(500);
        builder.Property(x => x.IntakeObservationOnHold).HasMaxLength(1000);
        builder.Property(x => x.StayItemStatus).HasMaxLength(25).IsRequired();

        builder.HasAlternateKey(x => new { x.Id, x.PetId })
            .HasName("AK_BookingPetItem_Id_PetId");

        builder.HasIndex(x => new { x.BookingId, x.PetId })
            .HasDatabaseName("UX_BookingPetItem_BookingPet")
            .IsUnique();

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => new { x.BookingId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingPetItem_Booking_Customer");

        builder.HasOne<Pet>()
            .WithMany()
            .HasForeignKey(x => new { x.PetId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingPetItem_Pet_Customer");

        builder.HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RequestedRoomTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingPetItem_RequestedRoomType");

        builder.HasOne<Room>()
            .WithMany()
            .HasForeignKey(x => x.TargetSharedRoomId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingPetItem_TargetSharedRoom");

        builder.HasOne<RoomPricingTier>()
            .WithMany()
            .HasForeignKey(x => x.AppliedPricingTierId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingPetItem_AppliedPricingTier");
    }
}
