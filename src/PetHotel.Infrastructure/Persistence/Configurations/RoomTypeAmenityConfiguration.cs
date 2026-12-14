using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomTypeAmenityConfiguration : IEntityTypeConfiguration<RoomTypeAmenity>
{
    public void Configure(EntityTypeBuilder<RoomTypeAmenity> builder)
    {
        builder.ToTable("RoomTypeAmenity", "dbo");
        builder.HasKey(x => new { x.RoomTypeId, x.AmenityId });
        builder.Property(x => x.Note).HasMaxLength(200);

        builder.HasOne<RoomType>()
            .WithMany()
            .HasForeignKey(x => x.RoomTypeId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_RoomTypeAmenity_RoomType");

        builder.HasOne<Amenity>()
            .WithMany()
            .HasForeignKey(x => x.AmenityId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomTypeAmenity_Amenity");
    }
}
