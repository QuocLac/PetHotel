using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomPricingTierConfiguration : IEntityTypeConfiguration<RoomPricingTier>
{
    public void Configure(EntityTypeBuilder<RoomPricingTier> builder)
    {
        builder.ToTable("RoomPricingTier", "dbo", t =>
        {
            t.HasCheckConstraint("CK_RoomPricingTier_WeightBounds", "[MinWeightKg] >= 0 AND [MaxWeightKg] > [MinWeightKg]");
            t.HasCheckConstraint("CK_RoomPricingTier_BaseRate", "[PricePerNightVnd] >= 0");
            t.HasCheckConstraint("CK_RoomPricingTier_HourlyRate",
                "[PricePerHourVnd] IS NULL OR ([PricePerHourVnd] > 0 AND [PricePerHourVnd] <= [PricePerNightVnd] AND [PricePerHourVnd] * 24 >= [PricePerNightVnd])");
            t.HasCheckConstraint(
                "CK_RoomPricingTier_SharedRate",
                "[AdditionalPetPricePerNightVnd] IS NULL OR ([AdditionalPetPricePerNightVnd] >= 0 AND [AdditionalPetPricePerNightVnd] <= [PricePerNightVnd])");
            t.HasCheckConstraint("CK_RoomPricingTier_Dates", "[EffectiveTo] IS NULL OR [EffectiveTo] >= [EffectiveFrom]");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.RoomTypeId).IsRequired();
        builder.Property(x => x.TierName).HasMaxLength(80).IsRequired();
        builder.Property(x => x.MinWeightKg).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.MaxWeightKg).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.PricePerNightVnd).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.AdditionalPetPricePerNightVnd).HasPrecision(18, 0).IsRequired(false);
        builder.Property(x => x.PricePerHourVnd).HasPrecision(18, 0);
        builder.Property(x => x.EffectiveFrom).HasColumnType("date").IsRequired();
        builder.Property(x => x.EffectiveTo).HasColumnType("date");
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomPricingTier_RoomType");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomPricingTier_CreatedByUser");
    }
}
