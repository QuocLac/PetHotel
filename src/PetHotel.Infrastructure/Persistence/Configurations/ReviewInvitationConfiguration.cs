using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ReviewInvitationConfiguration : IEntityTypeConfiguration<ReviewInvitation>
{
    public void Configure(EntityTypeBuilder<ReviewInvitation> b)
    {
        b.ToTable("ReviewInvitation", "dbo", t =>
        {
            t.HasCheckConstraint("CK_ReviewInvitation_Source", "([BookingId] IS NOT NULL AND [AppointmentId] IS NULL) OR ([BookingId] IS NULL AND [AppointmentId] IS NOT NULL AND [RoomTypeId] IS NULL)");
            t.HasCheckConstraint("CK_ReviewInvitation_Window", "[DeadlineUtc] = DATEADD(day, 14, [EligibleAtUtc]) AND [Stage] BETWEEN 0 AND 3");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        b.Property(x => x.EligibleAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.DeadlineUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.OptedOutAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.StoppedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ServiceSnapshotJson).IsRequired();
        b.HasIndex(x => x.BookingId).IsUnique().HasFilter("[BookingId] IS NOT NULL");
        b.HasIndex(x => x.AppointmentId).IsUnique().HasFilter("[AppointmentId] IS NOT NULL");
        b.HasIndex(x => new { x.StoppedAtUtc, x.DeadlineUtc });
        b.HasOne<Booking>().WithMany().HasForeignKey(x => new { x.BookingId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GroomingAppointment>().WithMany().HasForeignKey(x => new { x.AppointmentId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<RoomType>().WithMany().HasForeignKey(x => x.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
