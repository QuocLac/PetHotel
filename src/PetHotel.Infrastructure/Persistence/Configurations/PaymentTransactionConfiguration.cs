using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransaction", "dbo", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_PaymentTransaction_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_PaymentTransaction_CurrencyCode", "[CurrencyCode] = 'VND'");
            t.HasCheckConstraint("CK_PaymentTransaction_ProviderName", "LEN(LTRIM(RTRIM([ProviderName]))) > 0");
            t.HasCheckConstraint(
                "CK_PaymentTransaction_PaymentPurpose",
                "[PaymentPurpose] IN (N'DEPOSIT', N'BALANCE_SETTLEMENT', N'FULL_PAYMENT', N'ADDITIONAL_CHARGE')");
            t.HasCheckConstraint(
                "CK_PaymentTransaction_PaymentMethod",
                "[PaymentMethod] IN (N'GATEWAY_ONLINE', N'BANK_TRANSFER_VERIFIED', N'CASH_AT_COUNTER')");
            t.HasCheckConstraint(
                "CK_PaymentTransaction_EnvironmentMode",
                "[EnvironmentMode] IN (N'PRODUCTION', N'SANDBOX', N'MANUAL')");
            t.HasCheckConstraint(
                "CK_PaymentTransaction_TransactionStatus",
                "[TransactionStatus] IN (N'INITIATED', N'PENDING_PROVIDER', N'SUCCEEDED', N'FAILED', N'EXPIRED', N'CANCELLED')");
            t.HasCheckConstraint(
                "CK_PaymentTransaction_ReconciliationStatus",
                "[ReconciliationStatus] IN (N'NOT_REQUIRED', N'UNRECONCILED', N'MATCHED', N'DISCREPANCY')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.PaymentCode).HasMaxLength(40).IsRequired()
            .HasSentinel(string.Empty).HasDefaultValueSql(BusinessCodeSql.TemporaryDefault);
        builder.Property(x => x.BookingId).IsRequired();
        builder.Property(x => x.PaymentPurpose).HasMaxLength(25).IsRequired();
        builder.Property(x => x.PaymentMethod).HasMaxLength(30).IsRequired();
        builder.Property(x => x.ProviderName).HasMaxLength(40).IsRequired();
        builder.Property(x => x.EnvironmentMode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.CurrencyCode).HasColumnType("char(3)").HasMaxLength(3).IsUnicode(false).IsRequired();
        builder.Property(x => x.TransactionStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.ProviderTransactionId).HasMaxLength(128);
        builder.Property(x => x.ProviderReferenceCode).HasMaxLength(128);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        builder.Property(x => x.InitiatedByUserId).IsRequired(false);
        builder.Property(x => x.ConfirmedByStaffUserId).IsRequired(false);
        builder.Property(x => x.PaidAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ExpiresAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.FailureCode).HasMaxLength(80);
        builder.Property(x => x.FailureMessage).HasMaxLength(500);
        builder.Property(x => x.ReconciliationStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasAlternateKey(x => new { x.Id, x.BookingId })
            .HasName("AK_PaymentTransaction_Id_Booking");

        builder.HasIndex(x => x.PaymentCode)
            .HasDatabaseName("UX_PaymentTransaction_PaymentCode")
            .IsUnique();

        builder.HasIndex(x => x.IdempotencyKey)
            .HasDatabaseName("UX_PaymentTransaction_IdempotencyKey")
            .IsUnique();

        builder.HasIndex(x => new { x.ProviderName, x.ProviderTransactionId })
            .HasDatabaseName("UX_PaymentTransaction_ProviderTxn")
            .IsUnique()
            .HasFilter("[ProviderTransactionId] IS NOT NULL");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PaymentTransaction_Booking");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.InitiatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PaymentTransaction_InitiatedByUser");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ConfirmedByStaffUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PaymentTransaction_ConfirmedByStaffUser");
    }
}
