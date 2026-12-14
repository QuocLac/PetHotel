using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class SupportConversationReadConfiguration : IEntityTypeConfiguration<SupportConversationRead>
{
    public void Configure(EntityTypeBuilder<SupportConversationRead> b)
    {
        b.ToTable("SupportConversationRead", "dbo", t => t.HasCheckConstraint("CK_SupportConversationRead_Cursor", "[LastReadMessageId] >= 0"));
        b.HasKey(x => new { x.SupportRequestId, x.UserId });
        b.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)");
        b.HasOne<SupportRequest>().WithMany().HasForeignKey(x => x.SupportRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
