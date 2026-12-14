using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        builder.ToTable("RoomType", "dbo", t =>
        {
            t.HasCheckConstraint("CK_RoomType_TargetSpecies", "[TargetSpecies] IN (N'DOG', N'CAT')");
            t.HasCheckConstraint("CK_RoomType_WeightBounds", "[MinWeightKg] >= 0 AND [MaxWeightKg] > [MinWeightKg]");
            t.HasCheckConstraint(
                "CK_RoomType_Dimensions",
                "[AreaSqm] > 0 AND ([MaxHeightCm] IS NULL OR [MaxHeightCm] > 0) AND ([LengthCm] IS NULL OR [LengthCm] > 0) AND ([WidthCm] IS NULL OR [WidthCm] > 0) AND ([HeightCm] IS NULL OR [HeightCm] > 0)");
            t.HasCheckConstraint("CK_RoomType_MaxSlots", "[MaxSlotsPerRoom] >= 1 AND [MaxSlotsPerRoom] <= 10");
            t.HasCheckConstraint(
                "CK_RoomType_CombinedWeight",
                "[MaxCombinedWeightKg] IS NULL OR ([MaxCombinedWeightKg] > 0 AND [MaxCombinedWeightKg] <= 200.00)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(140).IsRequired();
        builder.Property(x => x.ShortSummary).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.TargetSpecies).HasMaxLength(20).IsRequired();
        builder.Property(x => x.MinWeightKg).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.MaxWeightKg).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.MaxCombinedWeightKg).HasPrecision(6, 2);
        builder.Property(x => x.MaxHeightCm).IsRequired(false);
        builder.Property(x => x.AreaSqm).HasPrecision(6, 2).IsRequired();
        builder.Property(x => x.LengthCm).IsRequired(false);
        builder.Property(x => x.WidthCm).IsRequired(false);
        builder.Property(x => x.HeightCm).IsRequired(false);
        builder.Property(x => x.MaxSlotsPerRoom).IsRequired().HasDefaultValue(1);
        builder.Property(x => x.SuitabilityNote).HasMaxLength(500);
        builder.Property(x => x.DisplayOrder).IsRequired();
        builder.Property(x => x.IsPublished).IsRequired();
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(x => x.Code)
            .HasDatabaseName("UX_RoomType_Code")
            .IsUnique();

        builder.HasIndex(x => x.Slug)
            .HasDatabaseName("UX_RoomType_Slug")
            .IsUnique();

        builder.HasIndex(x => new { x.IsPublished, x.IsActive, x.TargetSpecies, x.MinWeightKg, x.MaxWeightKg })
            .HasDatabaseName("IX_RoomType_CustomerSearch")
            .IncludeProperties(x => new { x.AreaSqm, x.Code, x.Name });
    }
}
