using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PetPhotoConfiguration : IEntityTypeConfiguration<PetPhoto>
{
    public void Configure(EntityTypeBuilder<PetPhoto> builder)
    {
        builder.ToTable("PetPhoto", "dbo");
        builder.HasKey(p => p.MediaAssetId);
        builder.Property(p => p.MediaAssetId).ValueGeneratedNever();
        builder.Property(p => p.Caption).HasMaxLength(500);
        builder.Property(p => p.CreatedAtUtc).HasColumnType("datetime2(3)");
        builder.HasIndex(p => new { p.PetId, p.CreatedAtUtc, p.MediaAssetId });
        builder.HasOne<MediaAsset>().WithMany().HasForeignKey(p => p.MediaAssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Pet>().WithMany().HasForeignKey(p => p.PetId).OnDelete(DeleteBehavior.Restrict);
    }
}
