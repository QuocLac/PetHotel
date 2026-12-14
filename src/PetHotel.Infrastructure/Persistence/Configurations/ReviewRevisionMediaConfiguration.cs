using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ReviewRevisionMediaConfiguration : IEntityTypeConfiguration<ReviewRevisionMedia>
{
    public void Configure(EntityTypeBuilder<ReviewRevisionMedia> builder)
    {
        builder.ToTable("ReviewRevisionMedia", "dbo", t => t.HasCheckConstraint("CK_ReviewRevisionMedia_Position",
            "[Position] BETWEEN 1 AND 5"));
        builder.HasKey(x => new { x.RevisionId, x.MediaId });
        builder.HasIndex(x => new { x.RevisionId, x.Position }).IsUnique();
        builder.HasOne<ReviewRevision>().WithMany().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ReviewMedia>().WithMany().HasForeignKey(x => x.MediaId).OnDelete(DeleteBehavior.Restrict);
    }
}
