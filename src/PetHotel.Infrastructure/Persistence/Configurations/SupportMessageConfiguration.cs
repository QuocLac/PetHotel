using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class SupportMessageConfiguration : IEntityTypeConfiguration<SupportMessage>
{
    public void Configure(EntityTypeBuilder<SupportMessage> b)
    {
        b.ToTable("SupportMessage", "dbo", t =>
        {
            t.HasCheckConstraint("CK_SupportMessage_Role", "[SenderRole] IN (N'CUSTOMER',N'STAFF',N'AI_CONTEXT')");
            t.HasCheckConstraint("CK_SupportMessage_Photo", "([Image] IS NULL AND [Thumbnail] IS NULL) OR ([Image] IS NOT NULL AND [Thumbnail] IS NOT NULL AND DATALENGTH([Image]) BETWEEN 1 AND 2097152 AND DATALENGTH([Thumbnail]) BETWEEN 1 AND 2097152 AND [SenderRole] <> N'AI_CONTEXT')");
            t.HasCheckConstraint("CK_SupportMessage_Body", "LEN(LTRIM(RTRIM([Body]))) BETWEEN 1 AND 2000");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.SenderRole).HasMaxLength(20).IsRequired();
        b.Property(x => x.Body).HasMaxLength(2000).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x => new { x.SupportRequestId, x.Id });
        b.HasIndex(x => new { x.SupportRequestId, x.SenderUserId, x.ClientMessageId }).IsUnique();
        b.HasOne<SupportRequest>().WithMany().HasForeignKey(x => x.SupportRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SenderUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
