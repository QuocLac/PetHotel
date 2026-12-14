using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class AddonServiceConfiguration : IEntityTypeConfiguration<AddonService>
{
    public void Configure(EntityTypeBuilder<AddonService> builder)
    {
        builder.ToTable("AddonService", "dbo", t =>
        {
            t.HasCheckConstraint("CK_AddonService_TargetSpecies", "[TargetSpecies] IN (N'DOG', N'CAT', N'BOTH')");
            t.HasCheckConstraint(
                "CK_AddonService_PricingUnit",
                "[PricingUnit] IN (N'PER_BOOKING_PET', N'PER_NIGHT', N'PER_OCCURRENCE')");
            t.HasCheckConstraint("CK_AddonService_UnitPrice", "[UnitPrice] >= 0");
            t.HasCheckConstraint(
                "CK_AddonService_WeightBounds",
                "([MinWeightKg] IS NULL OR [MinWeightKg] >= 0) AND ([MaxWeightKg] IS NULL OR [MaxWeightKg] > 0) AND ([MinWeightKg] IS NULL OR [MaxWeightKg] IS NULL OR [MaxWeightKg] > [MinWeightKg])");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.TargetSpecies).HasMaxLength(20).IsRequired();
        builder.Property(x => x.PricingUnit).HasMaxLength(25).IsRequired();
        builder.Property(x => x.UnitPrice).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.MinWeightKg).HasPrecision(5, 2);
        builder.Property(x => x.MaxWeightKg).HasPrecision(5, 2);
        builder.Property(x => x.IsPubliclyVisible).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => x.Code)
            .HasDatabaseName("UX_AddonService_Code")
            .IsUnique();
    }
}
