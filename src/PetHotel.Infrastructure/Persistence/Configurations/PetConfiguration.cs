using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PetConfiguration : IEntityTypeConfiguration<Pet>
{
    public void Configure(EntityTypeBuilder<Pet> builder)
    {
        builder.ToTable("Pet", "dbo", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_Pet_Species", "[Species] IN (N'DOG', N'CAT')");
            t.HasCheckConstraint("CK_Pet_Sex", "[Sex] IN (N'MALE', N'FEMALE', N'UNKNOWN')");
            t.HasCheckConstraint("CK_Pet_WeightKg", "[WeightKg] > 0 AND [WeightKg] <= 150");
            t.HasCheckConstraint("CK_Pet_EstimatedAgeMonths", "[EstimatedAgeMonths] IS NULL OR [EstimatedAgeMonths] >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.PetCode).HasMaxLength(32).IsRequired()
            .HasSentinel(string.Empty).HasDefaultValueSql(BusinessCodeSql.TemporaryDefault);
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Species).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Breed).HasMaxLength(100);
        builder.Property(x => x.Sex).HasMaxLength(15).IsRequired();
        builder.Property(x => x.IsNeutered).IsRequired(false);
        builder.Property(x => x.BirthDate).HasColumnType("date");
        builder.Property(x => x.EstimatedAgeMonths).IsRequired(false);
        builder.Property(x => x.WeightKg).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.CoatColor).HasMaxLength(80);
        builder.Property(x => x.MicrochipNumber).HasMaxLength(50);
        builder.Property(x => x.AvatarMediaAssetId).IsRequired(false);
        builder.Property(x => x.PreferredEmergencyContactId).IsRequired(false);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasAlternateKey(x => new { x.Id, x.CustomerId })
            .HasName("AK_Pet_Id_Customer");

        builder.HasIndex(x => x.PetCode)
            .HasDatabaseName("UX_Pet_PetCode")
            .IsUnique();

        builder.HasIndex(x => new { x.CustomerId, x.IsActive })
            .HasDatabaseName("IX_Pet_CustomerActive");

        builder.HasIndex(x => x.NormalizedName)
            .HasDatabaseName("IX_Pet_NormalizedName");

        builder.HasOne<CustomerProfile>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Pet_Customer");

        builder.HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(x => x.AvatarMediaAssetId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Pet_AvatarMediaAsset");

        builder.HasOne<EmergencyContact>()
            .WithMany()
            .HasForeignKey(x => x.PreferredEmergencyContactId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Pet_PreferredEmergencyContact");
    }
}
