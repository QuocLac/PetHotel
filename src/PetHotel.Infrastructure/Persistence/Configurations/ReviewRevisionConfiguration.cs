using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ReviewRevisionConfiguration : IEntityTypeConfiguration<ReviewRevision>
{
    public void Configure(EntityTypeBuilder<ReviewRevision> b)
    {
        b.ToTable("ReviewRevision", "dbo", t =>
        {
            t.HasCheckConstraint("CK_ReviewRevision_ExactlyOneRoot",
                "([StayReviewId] IS NOT NULL AND [GroomingReviewId] IS NULL) OR ([StayReviewId] IS NULL AND [GroomingReviewId] IS NOT NULL)");
            t.HasCheckConstraint("CK_ReviewRevision_Values", "[RevisionNumber] >= 1 AND [Rating] BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_ReviewRevision_Status", "[ModerationStatus] IN (N'PENDING', N'APPROVED_PUBLIC', N'REJECTED_HIDDEN')");
            t.HasCheckConstraint("CK_ReviewRevision_RejectionReason",
                "[ModerationStatus] <> N'REJECTED_HIDDEN' OR ([ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ModerationReason]))) > 0)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        b.Property(x => x.Rating).HasColumnType("tinyint");
        b.Property(x => x.Title).HasMaxLength(150);
        b.Property(x => x.Comment).HasMaxLength(1500).IsRequired();
        b.Property(x => x.ModerationStatus).HasMaxLength(25).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ModeratedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.ModerationReason).HasMaxLength(500);
        b.HasIndex(x => new { x.StayReviewId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("UX_ReviewRevision_Stay_Version").HasFilter("[StayReviewId] IS NOT NULL");
        b.HasIndex(x => new { x.GroomingReviewId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("UX_ReviewRevision_Grooming_Version").HasFilter("[GroomingReviewId] IS NOT NULL");
        b.HasOne<StayReview>().WithMany().HasForeignKey(x => x.StayReviewId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GroomingReview>().WithMany().HasForeignKey(x => x.GroomingReviewId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ModeratedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
