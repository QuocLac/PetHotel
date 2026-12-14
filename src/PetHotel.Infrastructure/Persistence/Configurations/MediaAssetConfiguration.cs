using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    public void Configure(EntityTypeBuilder<MediaAsset> builder)
    {
        builder.ToTable("MediaAsset", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_MediaAsset_AssetCategory",
                "[AssetCategory] IN (N'ROOM_TYPE_PUBLIC', N'PET_AVATAR', N'PET_ALBUM', N'VACCINE_CERTIFICATE', N'STAY_CARE_UPDATE', N'INCIDENT_EVIDENCE')");
            t.HasCheckConstraint(
                "CK_MediaAsset_VisibilityScope",
                "[VisibilityScope] IN (N'PUBLIC', N'OWNER_AND_STAFF', N'STAFF_ONLY')");
            t.HasCheckConstraint(
                "CK_MediaAsset_MediaKind",
                "[MediaKind] IN (N'IMAGE', N'VIDEO', N'DOCUMENT_PDF')");
            t.HasCheckConstraint(
                "CK_MediaAsset_LifecycleStatus",
                "[LifecycleStatus] IN (N'PENDING_UPLOAD', N'ACTIVE', N'SOFT_DELETED', N'PURGED_RETENTION')");
            t.HasCheckConstraint(
                "CK_MediaAsset_OwnershipScope",
                "([VisibilityScope] = N'PUBLIC' AND [AssetCategory] = N'ROOM_TYPE_PUBLIC' AND [OwnerCustomerId] IS NULL) OR ([VisibilityScope] <> N'PUBLIC' AND [AssetCategory] <> N'ROOM_TYPE_PUBLIC' AND [OwnerCustomerId] IS NOT NULL)");
            t.HasCheckConstraint("CK_MediaAsset_SizeBytes", "[SizeBytes] > 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.OwnerCustomerId).IsRequired(false);
        builder.Property(x => x.UploadedByUserId).IsRequired();
        builder.Property(x => x.AssetCategory).HasMaxLength(30).IsRequired();
        builder.Property(x => x.VisibilityScope).HasMaxLength(20).IsRequired();
        builder.Property(x => x.MediaKind).HasMaxLength(15).IsRequired();
        builder.Property(x => x.StorageProvider).HasMaxLength(30).IsRequired();
        builder.Property(x => x.StorageObjectKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.SizeBytes).IsRequired();
        builder.Property(x => x.Sha256Checksum).HasColumnType("char(64)").HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(x => x.LifecycleStatus).HasMaxLength(20).IsRequired();
        builder.Property(x => x.RetentionExpiresAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.DeletedAtUtc).HasColumnType("datetime2(3)");

        builder.HasIndex(x => new { x.StorageProvider, x.StorageObjectKey })
            .HasDatabaseName("UX_MediaAsset_StorageKey")
            .IsUnique();

        builder.HasOne<CustomerProfile>()
            .WithMany()
            .HasForeignKey(x => x.OwnerCustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MediaAsset_OwnerCustomer");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_MediaAsset_UploadedByUser");
    }
}
