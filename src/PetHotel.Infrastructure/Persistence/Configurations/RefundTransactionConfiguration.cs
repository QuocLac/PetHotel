using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class RefundTransactionConfiguration : IEntityTypeConfiguration<RefundTransaction>
{
    public void Configure(EntityTypeBuilder<RefundTransaction> builder)
    {
        builder.ToTable("RefundTransaction", "dbo", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_RefundTransaction_RefundAmount", "[RefundAmount] > 0");
            t.HasCheckConstraint(
                "CK_RefundTransaction_RefundMethod",
                "[RefundMethod] IN (N'GATEWAY_REFUND', N'MANUAL_BANK_TRANSFER', N'CASH_AT_COUNTER')");
            t.HasCheckConstraint(
                "CK_RefundTransaction_EnvironmentMode",
                "[EnvironmentMode] IN (N'PRODUCTION', N'SANDBOX', N'MANUAL')");
            t.HasCheckConstraint(
                "CK_RefundTransaction_RefundStatus",
                "[RefundStatus] IN (N'PENDING_APPROVAL', N'APPROVED_PROCESSING', N'SUCCEEDED', N'FAILED', N'REJECTED')");
            t.HasCheckConstraint(
                "CK_RefundTransaction_ReconciliationStatus",
                "[ReconciliationStatus] IN (N'NOT_REQUIRED', N'UNRECONCILED', N'MATCHED', N'DISCREPANCY')");
            t.HasCheckConstraint("CK_RefundTransaction_Reason", "LEN(LTRIM(RTRIM([Reason]))) > 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.RefundCode).HasMaxLength(40).IsRequired()
            .HasSentinel(string.Empty).HasDefaultValueSql(BusinessCodeSql.TemporaryDefault);
        builder.Property(x => x.BookingId).IsRequired();
        builder.Property(x => x.OriginalPaymentTransactionId).IsRequired();
        builder.Property(x => x.BookingChangeRequestId).IsRequired(false);
        builder.Property(x => x.RefundAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.RefundMethod).HasMaxLength(30).IsRequired();
        builder.Property(x => x.EnvironmentMode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.RefundStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.ProviderRefundId).HasMaxLength(128);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.RequestedByUserId).IsRequired();
        builder.Property(x => x.ApprovedByUserId).IsRequired(false);
        builder.Property(x => x.RefundedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ReconciliationStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(x => x.RefundCode)
            .HasDatabaseName("UX_RefundTransaction_RefundCode")
            .IsUnique();

        builder.HasIndex(x => x.IdempotencyKey)
            .HasDatabaseName("UX_RefundTransaction_IdempotencyKey")
            .IsUnique();

        builder.HasOne<PaymentTransaction>()
            .WithMany()
            .HasForeignKey(x => new { x.OriginalPaymentTransactionId, x.BookingId })
            .HasPrincipalKey(x => new { x.Id, x.BookingId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RefundTransaction_Payment_Booking");

        builder.HasOne<BookingChangeRequest>()
            .WithMany()
            .HasForeignKey(x => x.BookingChangeRequestId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RefundTransaction_BookingChangeRequest");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RefundTransaction_RequestedByUser");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_RefundTransaction_ApprovedByUser");
    }
}
