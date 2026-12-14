using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BookingAddonItemConfiguration : IEntityTypeConfiguration<BookingAddonItem>
{
    public void Configure(EntityTypeBuilder<BookingAddonItem> builder)
    {
        builder.ToTable("BookingAddonItem", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_BookingAddonItem_Amounts",
                "[Quantity] >= 1 AND [UnitPriceSnapshot] >= 0 AND [LineTotalAmount] >= 0");
            t.HasCheckConstraint(
                "CK_BookingAddonItem_FulfillmentStatus",
                "[FulfillmentStatus] IN (N'SCHEDULED', N'IN_PROGRESS', N'COMPLETED', N'CANCELLED')");
            t.HasCheckConstraint("CK_BookingAddonItem_FulfilledQuantity",
                "[FulfilledQuantity] IS NULL OR ([FulfillmentStatus] = N'COMPLETED' AND [FulfilledQuantity] BETWEEN 1 AND [Quantity]) OR ([FulfillmentStatus] = N'CANCELLED' AND [FulfilledQuantity] = 0)");
            t.HasCheckConstraint(
                "CK_BookingAddonItem_AddedStage",
                "[AddedStage] IN (N'AT_BOOKING', N'DURING_STAY', N'AT_CHECKOUT')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BookingPetItemId).IsRequired();
        builder.Property(x => x.AddonServiceId).IsRequired();
        builder.Property(x => x.ScheduledForDate).HasColumnType("date");
        builder.Property(x => x.Quantity).IsRequired();
        builder.Property(x => x.ServiceNameSnapshot).HasMaxLength(120).IsRequired();
        builder.Property(x => x.PricingUnitSnapshot).HasMaxLength(25).IsRequired();
        builder.Property(x => x.UnitPriceSnapshot).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.LineTotalAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.FulfillmentStatus).HasMaxLength(20).IsRequired();
        builder.Property(x => x.AddedStage).HasMaxLength(20).IsRequired();

        builder.HasOne<BookingPetItem>()
            .WithMany()
            .HasForeignKey(x => x.BookingPetItemId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingAddonItem_BookingPetItem");

        builder.HasOne<AddonService>()
            .WithMany()
            .HasForeignKey(x => x.AddonServiceId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingAddonItem_AddonService");
    }
}
