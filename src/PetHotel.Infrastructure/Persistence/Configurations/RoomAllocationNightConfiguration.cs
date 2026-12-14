using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomAllocationNightConfiguration : IEntityTypeConfiguration<RoomAllocationNight>
{
    public void Configure(EntityTypeBuilder<RoomAllocationNight> builder)
    {
        builder.ToTable("RoomAllocationNight", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_Night_InRange",
                "[StayDate] >= [AllocatedFromDate] AND [StayDate] < [AllocatedToDate]");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityColumn();
        builder.Property(x => x.RoomAllocationId).IsRequired();
        builder.Property(x => x.RoomId).IsRequired();
        builder.Property(x => x.SlotNumber).IsRequired();
        builder.Property(x => x.PetId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.AllocatedFromDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.AllocatedToDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.StayDate).HasColumnType("date").IsRequired();

        builder.HasIndex(x => new { x.RoomId, x.SlotNumber, x.StayDate })
            .HasDatabaseName("UX_Night_RoomSlotDate")
            .IsUnique();

        builder.HasIndex(x => new { x.PetId, x.StayDate })
            .HasDatabaseName("UX_Night_PetDate")
            .IsUnique();

        builder.HasIndex(x => new { x.RoomAllocationId, x.StayDate })
            .HasDatabaseName("UX_Night_AllocDate")
            .IsUnique();

        builder.HasIndex(x => new { x.RoomId, x.StayDate, x.CustomerId })
            .HasDatabaseName("IX_Night_RoomDateCustomer");

        builder.HasOne<RoomAllocation>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.RoomAllocationId,
                x.RoomId,
                x.SlotNumber,
                x.PetId,
                x.AllocatedFromDate,
                x.AllocatedToDate
            })
            .HasPrincipalKey(x => new
            {
                x.Id,
                x.RoomId,
                x.SlotNumber,
                x.PetId,
                x.AllocatedFromDate,
                x.AllocatedToDate
            })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Night_Allocation");

        builder.HasOne<Pet>()
            .WithMany()
            .HasForeignKey(x => new { x.PetId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Night_Pet_Customer");

        builder.HasOne<RoomNightOwnership>()
            .WithMany()
            .HasForeignKey(x => new { x.RoomId, x.StayDate, x.CustomerId })
            .HasPrincipalKey(x => new { x.RoomId, x.StayDate, x.CustomerId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Night_RoomNightOwner");
    }
}
