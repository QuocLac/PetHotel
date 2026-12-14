using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class GroomingChargeAdjustmentConfiguration : IEntityTypeConfiguration<GroomingChargeAdjustment>
{
    public void Configure(EntityTypeBuilder<GroomingChargeAdjustment> builder)
    {
        builder.ToTable("GroomingChargeAdjustment", "dbo", table =>
            table.HasCheckConstraint("CK_GroomingChargeAdjustment_Positive", "[Reduction] > 0"));
        builder.Property(x => x.Reduction).HasPrecision(18, 0);
        builder.Property(x => x.Reason).HasMaxLength(400);
        builder.Property(x => x.EvidenceReference).HasMaxLength(100);
        builder.HasIndex(x => new { x.AppointmentId, x.RequestKey }).IsUnique();
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
