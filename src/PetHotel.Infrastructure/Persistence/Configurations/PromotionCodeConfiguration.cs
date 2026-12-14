using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PromotionCodeConfiguration : IEntityTypeConfiguration<PromotionCode>
{
    public void Configure(EntityTypeBuilder<PromotionCode> builder)
    {
        builder.ToTable("PromotionCode", "dbo", t =>
        {
            t.HasCheckConstraint("CK_PromotionCode_AutoPublic", "[AutoApply] = 0 OR [IsPubliclyListed] = 1");
            t.HasCheckConstraint("CK_PromotionCode_BudgetAndAudience", "([BudgetVnd] IS NULL OR [BudgetVnd] > 0) AND [Audience] IN (0,1,2)");
            t.HasCheckConstraint(
                "CK_PromotionCode_DiscountType",
                "[DiscountType] IN (N'PERCENTAGE', N'FIXED_AMOUNT')");
            t.HasCheckConstraint(
                "CK_PromotionCode_DiscountXor",
                "([DiscountType] = N'FIXED_AMOUNT' AND [FlatAmountVnd] IS NOT NULL AND [FlatAmountVnd] > 0 AND [RatePercent] IS NULL AND [MaxDiscountCapAmount] IS NULL) OR ([DiscountType] = N'PERCENTAGE' AND [RatePercent] IS NOT NULL AND [RatePercent] > 0 AND [RatePercent] <= 100.00 AND [FlatAmountVnd] IS NULL AND ([MaxDiscountCapAmount] IS NULL OR [MaxDiscountCapAmount] > 0))");
            t.HasCheckConstraint(
                "CK_PromotionCode_UsageBounds",
                "[MinBookingSubtotalAmount] >= 0 AND [MinNightsRequired] >= 1 AND [ValidToUtc] > [ValidFromUtc] AND [MaxUsagePerCustomer] >= 1 AND [CurrentConfirmedUsageCount] >= 0 AND ([MaxTotalUsageCount] IS NULL OR ([MaxTotalUsageCount] >= 1 AND [CurrentConfirmedUsageCount] <= [MaxTotalUsageCount]))");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.BudgetVnd).HasPrecision(18, 0);
        builder.HasOne<RoomType>().WithMany().HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.DiscountType).HasMaxLength(20).IsRequired();
        builder.Property(x => x.FlatAmountVnd).HasPrecision(18, 0);
        builder.Property(x => x.RatePercent).HasPrecision(5, 2);
        builder.Property(x => x.MaxDiscountCapAmount).HasPrecision(18, 0);
        builder.Property(x => x.MinBookingSubtotalAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.MinNightsRequired).HasDefaultValue(1).IsRequired();
        builder.Property(x => x.ValidFromUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ValidToUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.MaxTotalUsageCount).IsRequired(false);
        builder.Property(x => x.CurrentConfirmedUsageCount).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.MaxUsagePerCustomer).HasDefaultValue(1).IsRequired();
        builder.Property(x => x.AllowOnHolidayDates).IsRequired();
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(x => x.Code)
            .HasDatabaseName("UX_PromotionCode_Code")
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PromotionCode_CreatedByUser");
    }
}
