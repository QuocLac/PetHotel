using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class VnPaySandboxConfiguration :
    IEntityTypeConfiguration<VnPaySandboxPayment>, IEntityTypeConfiguration<VnPaySandboxRefund>
{
    public void Configure(EntityTypeBuilder<VnPaySandboxPayment> builder)
    {
        builder.ToTable("VnPaySandboxPayment", "dbo", table =>
        {
            table.HasCheckConstraint("CK_VnPaySandboxPayment_Service",
                "([BookingId] IS NOT NULL AND [GroomingAppointmentId] IS NULL AND [Purpose] IN ('DEPOSIT','BALANCE')) OR" +
                " ([BookingId] IS NULL AND [GroomingAppointmentId] IS NOT NULL AND [Purpose] = 'GROOMING')");
            table.HasCheckConstraint("CK_VnPaySandboxPayment_Simulation", "[IsSimulated] = 0 OR [ProviderTransactionId] IS NULL");
            table.HasCheckConstraint("CK_VnPaySandboxPayment_Amount", "[Amount] >= 5000");
            table.HasCheckConstraint("CK_VnPaySandboxPayment_Status",
                "[Status] IN ('PENDING_PROVIDER','SUCCEEDED','FAILED','CANCELLED','EXPIRED','DISCREPANCY')");
        });
        builder.Property(x => x.Purpose).HasMaxLength(20);
        builder.Property(x => x.Status).HasMaxLength(25);
        builder.Property(x => x.Amount).HasPrecision(18, 0);
        builder.Property(x => x.Note).HasMaxLength(100);
        builder.Property(x => x.ProviderTransactionId).HasMaxLength(15);
        builder.HasIndex(x => x.ProviderTransactionId).IsUnique().HasFilter("[ProviderTransactionId] IS NOT NULL");
        builder.HasIndex(x => new { x.BookingId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.GroomingAppointmentId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAtUtc });
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GroomingAppointment>().WithMany().HasForeignKey(x => x.GroomingAppointmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Refunds).WithOne().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<VnPaySandboxRefund> builder)
    {
        builder.ToTable("VnPaySandboxRefund", "dbo", table =>
        {
            table.HasCheckConstraint("CK_VnPaySandboxRefund_Amount", "[Amount] > 0");
            table.HasCheckConstraint("CK_VnPaySandboxRefund_Status",
                "[Status] IN ('PROCESSING','SUCCEEDED','REJECTED','NEEDS_REVIEW')");
        });
        builder.Property(x => x.Amount).HasPrecision(18, 0);
        builder.Property(x => x.Reason).HasMaxLength(300);
        builder.Property(x => x.Status).HasMaxLength(25);
        builder.Property(x => x.ProviderRefundId).HasMaxLength(15);
        builder.HasIndex(x => x.ProviderRefundId).IsUnique().HasFilter("[ProviderRefundId] IS NOT NULL");
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
