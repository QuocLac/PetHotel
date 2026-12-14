using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BookingChargeLineConfiguration : IEntityTypeConfiguration<BookingChargeLine>
{
    public void Configure(EntityTypeBuilder<BookingChargeLine> builder)
    {
        builder.ToTable("BookingChargeLine", "dbo", t =>
        {
            t.HasCheckConstraint("CK_BookingChargeLine_Quantity", "[Quantity] > 0");
            t.HasCheckConstraint(
                "CK_BookingChargeLine_LineType",
                "[LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET', N'HOLIDAY_SURCHARGE', N'TIME_SURCHARGE', N'CHECKOUT_SURCHARGE', N'ADDON_SERVICE', N'PROMO_DISCOUNT', N'ADJUSTMENT')");
            t.HasCheckConstraint(
                "CK_BookingChargeLine_CreatedStage",
                "[CreatedStage] IN (N'INITIAL_QUOTE', N'CONFIRMATION', N'MODIFICATION', N'CHECKIN', N'CHECKOUT')");
            t.HasCheckConstraint(
                "CK_BookingChargeLine_Sign",
                "([LineType] = N'PROMO_DISCOUNT' AND [LineAmount] < 0) OR ([LineType] = N'ADJUSTMENT' AND [LineAmount] <> 0) OR ([LineType] NOT IN (N'PROMO_DISCOUNT', N'ADJUSTMENT') AND [UnitAmount] >= 0 AND [LineAmount] >= 0)");
            t.HasCheckConstraint(
                "CK_BookingChargeLine_ActiveLifecycle",
                "([IsActive] = 1 AND [SupersededAtUtc] IS NULL) OR ([IsActive] = 0 AND [SupersededAtUtc] IS NOT NULL)");
            t.HasCheckConstraint(
                "CK_BookingChargeLine_RoomNightContract",
                "([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] = N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL) OR ([LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [CreatedStage] <> N'INITIAL_QUOTE' AND [BookingPetItemId] IS NOT NULL AND [PhysicalRoomId] IS NOT NULL AND [Quantity] = 1 AND [LineAmount] = [UnitAmount]) OR ([LineType] NOT IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [PhysicalRoomId] IS NULL AND [StayDate] IS NULL)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BookingId).IsRequired();
        builder.Property(x => x.BookingPetItemId).IsRequired(false);
        builder.Property(x => x.PhysicalRoomId).IsRequired(false);
        builder.Property(x => x.StayDate).HasColumnType("date").IsRequired(false);
        builder.Property(x => x.LineType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.SourceRuleId).IsRequired(false);
        builder.Property(x => x.Description).HasMaxLength(250).IsRequired();
        builder.HasIndex(x => x.BookingPetItemId)
            .HasDatabaseName("UX_BookingChargeLine_SingleActiveTimedRoomRate")
            .IsUnique()
            .HasFilter("[LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [IsActive] = 1 AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NULL");

        builder.Property(x => x.Quantity).HasPrecision(10, 2).IsRequired();
        builder.Property(x => x.UnitAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.LineAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.CreatedStage).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CreatedByUserId).IsRequired(false);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.SupersededAtUtc).HasColumnType("datetime2(3)").IsRequired(false);
        builder.Property(x => x.SupersedesChargeLineId).IsRequired(false);
        builder.Property(x => x.PricingMutationKey).HasMaxLength(140).IsRequired(false);

        builder.HasAlternateKey(x => new { x.Id, x.BookingId })
            .HasName("AK_BookingChargeLine_Id_Booking");

        builder.HasIndex(x => new { x.PhysicalRoomId, x.StayDate })
            .HasDatabaseName("UX_BookingChargeLine_SingleActiveBasePerRoomNight")
            .IsUnique()
            .HasFilter("[LineType] = N'ROOM_BASE' AND [IsActive] = 1 AND [PhysicalRoomId] IS NOT NULL AND [StayDate] IS NOT NULL");

        builder.HasIndex(x => new { x.BookingPetItemId, x.StayDate })
            .HasDatabaseName("UX_BookingChargeLine_SingleActiveRoomRatePerPetNight")
            .IsUnique()
            .HasFilter("[LineType] IN (N'ROOM_BASE', N'ROOM_SHARED_PET') AND [IsActive] = 1 AND [BookingPetItemId] IS NOT NULL AND [StayDate] IS NOT NULL");

        builder.HasIndex(x => x.PricingMutationKey)
            .HasDatabaseName("UX_BookingChargeLine_MutationKey")
            .IsUnique()
            .HasFilter("[PricingMutationKey] IS NOT NULL");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChargeLine_Booking");

        builder.HasOne<BookingPetItem>()
            .WithMany()
            .HasForeignKey(x => x.BookingPetItemId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChargeLine_BookingPetItem");

        builder.HasOne<Room>()
            .WithMany()
            .HasForeignKey(x => x.PhysicalRoomId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChargeLine_PhysicalRoom");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChargeLine_CreatedByUser");

        builder.HasOne<BookingChargeLine>()
            .WithMany()
            .HasForeignKey(nameof(BookingChargeLine.SupersedesChargeLineId), nameof(BookingChargeLine.BookingId))
            .HasPrincipalKey(nameof(BookingChargeLine.Id), nameof(BookingChargeLine.BookingId))
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChargeLine_Supersedes_SameBooking");
    }
}
