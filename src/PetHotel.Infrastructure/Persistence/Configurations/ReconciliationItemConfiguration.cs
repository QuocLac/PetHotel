using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ReconciliationItemConfiguration : IEntityTypeConfiguration<ReconciliationItem>
{
    public void Configure(EntityTypeBuilder<ReconciliationItem> builder)
    {
        builder.ToTable("ReconciliationItem", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_ReconciliationItem_TxnXor",
                "NOT ([PaymentTransactionId] IS NOT NULL AND [RefundTransactionId] IS NOT NULL)");
            t.HasCheckConstraint(
                "CK_ReconciliationItem_MatchStatus",
                "[MatchStatus] IN (N'MATCHED', N'MISSING_IN_SYSTEM', N'MISSING_IN_PROVIDER', N'AMOUNT_MISMATCH', N'STATUS_MISMATCH')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.ReconciliationRecordId).IsRequired();
        builder.Property(x => x.PaymentTransactionId).IsRequired(false);
        builder.Property(x => x.RefundTransactionId).IsRequired(false);
        builder.Property(x => x.ProviderReference).HasMaxLength(128).IsRequired();
        builder.Property(x => x.ProviderAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.SystemAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.MatchStatus).HasMaxLength(30).IsRequired();
        builder.Property(x => x.ResolutionNote).HasMaxLength(500);

        builder.HasOne<ReconciliationRecord>()
            .WithMany()
            .HasForeignKey(x => x.ReconciliationRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ReconciliationItem_Record");

        builder.HasOne<PaymentTransaction>()
            .WithMany()
            .HasForeignKey(x => x.PaymentTransactionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ReconciliationItem_Payment");

        builder.HasOne<RefundTransaction>()
            .WithMany()
            .HasForeignKey(x => x.RefundTransactionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ReconciliationItem_Refund");
    }
}
