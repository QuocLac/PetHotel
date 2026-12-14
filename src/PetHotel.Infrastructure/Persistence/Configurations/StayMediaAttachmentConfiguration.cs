using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class StayMediaAttachmentConfiguration : IEntityTypeConfiguration<StayMediaAttachment>
{
    public void Configure(EntityTypeBuilder<StayMediaAttachment> builder)
    {
        builder.ToTable("StayMediaAttachment", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_StayMediaAttachment_TargetXor",
                "NOT ([CareLogId] IS NOT NULL AND [HealthIncidentId] IS NOT NULL)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.MediaAssetId).IsRequired();
        builder.Property(x => x.StayRecordId).IsRequired();
        builder.Property(x => x.CareLogId).IsRequired(false);
        builder.Property(x => x.HealthIncidentId).IsRequired(false);
        builder.Property(x => x.Caption).HasMaxLength(300);
        builder.Property(x => x.IsSharedWithOwner).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => x.MediaAssetId)
            .HasDatabaseName("UX_StayMediaAttachment_MediaAsset")
            .IsUnique();

        builder.HasOne<MediaAsset>()
            .WithOne()
            .HasForeignKey<StayMediaAttachment>(x => x.MediaAssetId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayMediaAttachment_MediaAsset");

        builder.HasOne<StayRecord>()
            .WithMany()
            .HasForeignKey(x => x.StayRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayMediaAttachment_StayRecord");

        builder.HasOne<CareLog>()
            .WithMany()
            .HasForeignKey(x => x.CareLogId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayMediaAttachment_CareLog");

        builder.HasOne<HealthIncident>()
            .WithMany()
            .HasForeignKey(x => x.HealthIncidentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayMediaAttachment_HealthIncident");
    }
}
