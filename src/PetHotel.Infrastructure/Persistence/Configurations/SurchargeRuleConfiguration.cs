using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class SurchargeRuleConfiguration : IEntityTypeConfiguration<SurchargeRule>
{
    public void Configure(EntityTypeBuilder<SurchargeRule> builder)
    {
        builder.ToTable("SurchargeRule", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_SurchargeRule_Category",
                "[RuleCategory] IN (N'EARLY_CHECKIN', N'LATE_CHECKOUT', N'HOLIDAY_SURCHARGE', N'EXTRA_CARE', N'OTHER')");
            t.HasCheckConstraint(
                "CK_SurchargeRule_CalculationMethod",
                "[CalculationMethod] IN (N'FIXED_AMOUNT', N'PERCENT_OF_BASE_NIGHT', N'PER_HOUR')");
            t.HasCheckConstraint(
                "CK_SurchargeRule_MethodXor",
                "([CalculationMethod] IN (N'FIXED_AMOUNT', N'PER_HOUR') AND [FlatAmountVnd] IS NOT NULL AND [FlatAmountVnd] >= 0 AND [RatePercent] IS NULL) OR ([CalculationMethod] = N'PERCENT_OF_BASE_NIGHT' AND [RatePercent] IS NOT NULL AND [RatePercent] > 0 AND [RatePercent] <= 300.00 AND [FlatAmountVnd] IS NULL)");
            t.HasCheckConstraint(
                "CK_SurchargeRule_Dates",
                "[AppliesToDate] IS NULL OR [AppliesFromDate] IS NULL OR [AppliesToDate] >= [AppliesFromDate]");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.RuleCategory).HasMaxLength(30).IsRequired();
        builder.Property(x => x.CalculationMethod).HasMaxLength(25).IsRequired();
        builder.Property(x => x.FlatAmountVnd).HasPrecision(18, 0);
        builder.Property(x => x.RatePercent).HasPrecision(5, 2);
        builder.Property(x => x.AppliesFromDate).HasColumnType("date");
        builder.Property(x => x.AppliesToDate).HasColumnType("date");
        builder.Property(x => x.TriggerTimeStart).HasColumnType("time(0)");
        builder.Property(x => x.TriggerTimeEnd).HasColumnType("time(0)");
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.IsPubliclyListed).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => x.Code)
            .HasDatabaseName("UX_SurchargeRule_Code")
            .IsUnique();
    }
}
