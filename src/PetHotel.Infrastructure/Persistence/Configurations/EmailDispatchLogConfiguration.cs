using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class EmailDispatchLogConfiguration : IEntityTypeConfiguration<EmailDispatchLog>
{
    public void Configure(EntityTypeBuilder<EmailDispatchLog> builder)
    {
        builder.ToTable("EmailDispatchLog", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_EmailDispatchLog_ProviderName",
                "[ProviderName] IN (N'RESEND', N'SMTP', N'FALLBACK_LOG_ONLY')");
            t.HasCheckConstraint(
                "CK_EmailDispatchLog_DeliveryStatus",
                "[DeliveryStatus] IN (N'QUEUED', N'SENT_TO_PROVIDER', N'SENDING', N'FAILED_RETRYABLE', N'FAILED_PERMANENT', N'FALLBACK_IN_APP_ONLY', N'FALLBACK_LOG_ONLY')");
            t.HasCheckConstraint("CK_EmailDispatchLog_AttemptCount", "[AttemptCount] >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.RecipientUserId).IsRequired(false);
        builder.Property(x => x.RecipientEmail).HasMaxLength(254).IsRequired();
        builder.Property(x => x.TemplateCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(250).IsRequired();
        builder.Property(x => x.RelatedEntityType).HasMaxLength(50);
        builder.Property(x => x.RelatedEntityId).HasMaxLength(64);
        builder.Property(x => x.ProviderName).HasMaxLength(40).IsRequired();
        builder.Property(x => x.DeliveryStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.AttemptCount).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.NextRetryAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ProviderMessageId).HasMaxLength(128);
        builder.Property(x => x.LastErrorSummary).HasMaxLength(500);
        builder.Property(x => x.ProtectedToken).HasMaxLength(4600);
        builder.Property(x => x.EnvironmentMode).HasMaxLength(20);
        builder.HasIndex(x => new { x.ProviderName, x.DeliveryStatus, x.NextRetryAtUtc });
        builder.Property(x => x.IdempotencyKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.SentAtUtc).HasColumnType("datetime2(3)");

        builder.HasIndex(x => x.IdempotencyKey)
            .HasDatabaseName("UX_EmailDispatchLog_IdempotencyKey")
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.RecipientUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_EmailDispatchLog_RecipientUser");
    }
}
