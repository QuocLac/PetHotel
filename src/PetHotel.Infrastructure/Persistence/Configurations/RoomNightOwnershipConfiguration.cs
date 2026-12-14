using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomNightOwnershipConfiguration : IEntityTypeConfiguration<RoomNightOwnership>
{
    public void Configure(EntityTypeBuilder<RoomNightOwnership> builder)
    {
        builder.ToTable("RoomNightOwnership", "dbo");

        builder.HasKey(x => new { x.RoomId, x.StayDate })
            .HasName("PK_RoomNightOwnership");

        builder.Property(x => x.RoomId).IsRequired();
        builder.Property(x => x.StayDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.ClaimedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasAlternateKey(x => new { x.RoomId, x.StayDate, x.CustomerId })
            .HasName("AK_RoomNightOwnership_Owner");

        builder.HasIndex(x => new { x.CustomerId, x.StayDate, x.RoomId })
            .HasDatabaseName("IX_RoomNightOwnership_Customer_Date");

        builder.HasOne<Room>()
            .WithMany()
            .HasForeignKey(x => x.RoomId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomNightOwnership_Room");

        builder.HasOne<CustomerProfile>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RoomNightOwnership_Customer");
    }
}
