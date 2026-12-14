using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomTypeAddonConfiguration : IEntityTypeConfiguration<RoomTypeAddon>
{
    public void Configure(EntityTypeBuilder<RoomTypeAddon> builder)
    {
        builder.ToTable("RoomTypeAddon", "dbo");
        builder.HasKey(x => new { x.RoomTypeId, x.AddonServiceId });
        builder.Property(x => x.IsIncludedComplimentary).IsRequired().HasDefaultValue(false);

        builder.HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_RoomTypeAddon_RoomType");

        builder.HasOne<AddonService>()
            .WithMany()
            .HasForeignKey(x => x.AddonServiceId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomTypeAddon_AddonService");
    }
}
