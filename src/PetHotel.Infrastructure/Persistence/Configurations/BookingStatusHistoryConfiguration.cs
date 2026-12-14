using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BookingStatusHistoryConfiguration : IEntityTypeConfiguration<BookingStatusHistory>
{
    public void Configure(EntityTypeBuilder<BookingStatusHistory> builder)
    {
        builder.ToTable("BookingStatusHistory", "dbo");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityColumn();
        builder.Property(x => x.BookingId).IsRequired();
        builder.Property(x => x.FromStatus).HasMaxLength(25);
        builder.Property(x => x.ToStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.ChangedByUserId).IsRequired(false);
        builder.Property(x => x.ChangedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.Note).HasMaxLength(500);

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingStatusHistory_Booking");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ChangedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingStatusHistory_ChangedByUser");
    }
}
