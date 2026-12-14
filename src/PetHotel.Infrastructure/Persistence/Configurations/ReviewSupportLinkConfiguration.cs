using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
namespace PetHotel.Infrastructure.Persistence.Configurations;
public sealed class ReviewSupportLinkConfiguration : IEntityTypeConfiguration<ReviewSupportLink>
{
    public void Configure(EntityTypeBuilder<ReviewSupportLink> b)
    {
        b.ToTable("ReviewSupportLink","dbo",t=>t.HasCheckConstraint("CK_ReviewSupportLink_Root","([StayReviewId] IS NOT NULL AND [GroomingReviewId] IS NULL) OR ([StayReviewId] IS NULL AND [GroomingReviewId] IS NOT NULL)"));
        b.HasKey(x=>x.Id); b.Property(x=>x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        b.Property(x=>x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x=>new{x.SupportRequestId,x.StayReviewId}).IsUnique().HasFilter("[StayReviewId] IS NOT NULL");
        b.HasIndex(x=>new{x.SupportRequestId,x.GroomingReviewId}).IsUnique().HasFilter("[GroomingReviewId] IS NOT NULL");
        b.HasOne<SupportRequest>().WithMany().HasForeignKey(x=>x.SupportRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StayReview>().WithMany().HasForeignKey(x=>x.StayReviewId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GroomingReview>().WithMany().HasForeignKey(x=>x.GroomingReviewId).OnDelete(DeleteBehavior.Restrict);
    }
}
