using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLog", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_AuditLog_ActorType",
                "[ActorType] IN (N'USER', N'SYSTEM', N'WEBHOOK', N'ANONYMOUS')");
            t.HasCheckConstraint(
                "CK_AuditLog_TextNonEmpty",
                "LEN(LTRIM(RTRIM([ActionCode]))) > 0 AND LEN(LTRIM(RTRIM([Summary]))) > 0 AND ([Reason] IS NULL OR LEN(LTRIM(RTRIM([Reason]))) > 0)");
            t.HasCheckConstraint(
                "CK_AuditLog_IpHashPair",
                "([IpAddressHash] IS NULL AND [IpHashKeyVersion] IS NULL) OR ([IpAddressHash] IS NOT NULL AND [IpHashKeyVersion] IS NOT NULL)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityColumn();
        builder.Property(x => x.OccurredAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ActorUserId).IsRequired(false);
        builder.Property(x => x.ActorType).HasMaxLength(20).IsRequired();
        builder.Property(x => x.ActorRoleSnapshot).HasMaxLength(50);
        builder.Property(x => x.ActionCode).HasMaxLength(80).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(80).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Summary).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.CorrelationId).HasMaxLength(64);
        builder.Property(x => x.IpAddressHash).HasMaxLength(64);
        builder.Property(x => x.IpHashKeyVersion).HasMaxLength(16);

        builder.HasIndex(x => new { x.OccurredAtUtc, x.EntityType, x.EntityId })
            .HasDatabaseName("IX_AuditLog_TimeActorEntity")
            .IsDescending(true, false, false);

        builder.HasIndex(x => new { x.ActorUserId, x.OccurredAtUtc })
            .HasDatabaseName("IX_AuditLog_ActorTime")
            .IsDescending(false, true);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_AuditLog_ActorUser");
    }
}
