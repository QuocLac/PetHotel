using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class InAppNotificationConfiguration : IEntityTypeConfiguration<InAppNotification>
{
    public void Configure(EntityTypeBuilder<InAppNotification> builder)
    {
        builder.ToTable("InAppNotification", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_InAppNotification_Priority",
                "[Priority] IN (N'NORMAL', N'HIGH', N'CRITICAL_ALERT')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.RecipientUserId).IsRequired();
        builder.Property(x => x.NotificationType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Priority).HasMaxLength(15).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.MessageBody).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.TargetEntityType).HasMaxLength(50);
        builder.Property(x => x.TargetEntityId).HasMaxLength(64);
        builder.Property(x => x.IsRead).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.ReadAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.DeduplicationKey).HasMaxLength(120);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => new { x.RecipientUserId, x.DeduplicationKey })
            .HasDatabaseName("UX_InAppNotification_Dedup")
            .IsUnique()
            .HasFilter("[DeduplicationKey] IS NOT NULL");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.RecipientUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_InAppNotification_RecipientUser");
    }
}
