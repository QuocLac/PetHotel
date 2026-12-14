using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PaymentWebhookInboxConfiguration : IEntityTypeConfiguration<PaymentWebhookInbox>
{
    public void Configure(EntityTypeBuilder<PaymentWebhookInbox> builder)
    {
        builder.ToTable("PaymentWebhookInbox", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_PaymentWebhookInbox_ProcessingStatus",
                "[ProcessingStatus] IN (N'RECEIVED', N'PROCESSED', N'DUPLICATE_IGNORED', N'SIGNATURE_INVALID', N'FAILED')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.ProviderName).HasMaxLength(40).IsRequired();
        builder.Property(x => x.ProviderEventId).HasMaxLength(128).IsRequired();
        builder.Property(x => x.EventType).HasMaxLength(80).IsRequired();
        builder.Property(x => x.PaymentTransactionId).IsRequired(false);
        builder.Property(x => x.SignatureVerified).IsRequired();
        builder.Property(x => x.PayloadSha256).HasColumnType("char(64)").HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(x => x.SanitizedSummary).HasMaxLength(1000);
        builder.Property(x => x.ProcessingStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.ReceivedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ProcessedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ErrorMessage).HasMaxLength(500);

        builder.HasIndex(x => new { x.ProviderName, x.ProviderEventId })
            .HasDatabaseName("UX_PaymentWebhookInbox_ProviderEvent")
            .IsUnique();

        builder.HasOne<PaymentTransaction>()
            .WithMany()
            .HasForeignKey(x => x.PaymentTransactionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PaymentWebhookInbox_PaymentTransaction");
    }
}
