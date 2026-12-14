using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PromotionRedemptionConfiguration : IEntityTypeConfiguration<PromotionRedemption>
{
    public void Configure(EntityTypeBuilder<PromotionRedemption> builder)
    {
        builder.ToTable("PromotionRedemption", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_PromotionRedemption_RedemptionStatus",
                "[RedemptionStatus] IN (N'RESERVED_ON_QUOTE', N'APPLIED', N'RELEASED')");
            t.HasCheckConstraint(
                "CK_PromotionRedemption_StatusMeta",
                "[DiscountAmountSnapshot] > 0 AND (([RedemptionStatus] IN (N'RESERVED_ON_QUOTE', N'APPLIED') AND [ReleasedAtUtc] IS NULL AND [ReleaseReason] IS NULL) OR ([RedemptionStatus] = N'RELEASED' AND [ReleasedAtUtc] IS NOT NULL AND [ReleaseReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ReleaseReason]))) > 0))");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.PromotionCodeId).IsRequired();
        builder.Property(x => x.BookingId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.DiscountAmountSnapshot).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.RedemptionStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.RedeemedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ReleasedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ReleaseReason).HasMaxLength(200);

        builder.HasIndex(x => x.BookingId)
            .HasDatabaseName("UX_PromotionRedemption_ActivePerBooking")
            .IsUnique()
            .HasFilter("[RedemptionStatus] IN (N'RESERVED_ON_QUOTE', N'APPLIED')");

        builder.HasIndex(x => new { x.PromotionCodeId, x.CustomerId, x.RedemptionStatus })
            .HasDatabaseName("IX_PromotionRedemption_CodeCustomerStatus");

        builder.HasOne<PromotionCode>()
            .WithMany()
            .HasForeignKey(x => x.PromotionCodeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PromotionRedemption_Code");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => new { x.BookingId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PromotionRedemption_BookingCustomer");
    }
}
