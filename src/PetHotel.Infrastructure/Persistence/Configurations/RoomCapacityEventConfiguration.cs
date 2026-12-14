using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RoomCapacityEventConfiguration : IEntityTypeConfiguration<RoomCapacityEvent>
{
    public void Configure(EntityTypeBuilder<RoomCapacityEvent> builder)
    {
        builder.ToTable("RoomCapacityEvent", "dbo");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityColumn();
        builder.Property(x => x.AtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.InService).IsRequired();
        builder.HasIndex(x => new { x.RoomId, x.AtUtc, x.Id })
            .HasDatabaseName("IX_RoomCapacityEvent_Room_Time");
    }
}
