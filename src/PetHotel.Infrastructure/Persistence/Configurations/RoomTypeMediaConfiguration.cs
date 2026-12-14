using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomTypeMediaConfiguration : IEntityTypeConfiguration<RoomTypeMedia>
{
    public void Configure(EntityTypeBuilder<RoomTypeMedia> builder)
    {
        builder.ToTable("RoomTypeMedia", "dbo");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.RoomTypeId).IsRequired();
        builder.Property(x => x.MediaAssetId).IsRequired();
        builder.Property(x => x.Caption).HasMaxLength(200);
        builder.Property(x => x.SortOrder).IsRequired().HasDefaultValue(0);
        builder.Property(x => x.IsPrimary).IsRequired().HasDefaultValue(false);

        builder.HasIndex(x => x.RoomTypeId)
            .HasDatabaseName("UX_RoomTypeMedia_Primary")
            .IsUnique()
            .HasFilter("[IsPrimary] = 1");

        builder.HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomTypeMedia_RoomType");

        builder.HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(x => x.MediaAssetId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomTypeMedia_MediaAsset");
    }
}
