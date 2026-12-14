using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;
namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ReviewReportConfiguration : IEntityTypeConfiguration<ReviewReport>
{
    public void Configure(EntityTypeBuilder<ReviewReport> b)
    {
        b.ToTable("ReviewReport","dbo",t=>{
            t.HasCheckConstraint("CK_ReviewReport_Category","[Category] IN (N'Privacy',N'HarassmentOrAbuse',N'SpamOrFraud',N'IllegalOrUnsafeContent',N'UnrelatedContent')");
            t.HasCheckConstraint("CK_ReviewReport_Resolution","([Status]=N'OPEN' AND [ResolvedByUserId] IS NULL AND [ResolvedAtUtc] IS NULL AND [Resolution] IS NULL) OR ([Status] IN (N'DISMISSED',N'REVIEWED') AND [ResolvedByUserId] IS NOT NULL AND [ResolvedAtUtc] IS NOT NULL AND [Resolution] IS NOT NULL AND LEN(LTRIM(RTRIM([Resolution]))) > 0)");
            t.HasCheckConstraint("CK_ReviewReport_Reason","LEN(LTRIM(RTRIM([Reason]))) > 0");
        });
        b.HasKey(x=>x.Id); b.Property(x=>x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        b.Property(x=>x.Category).HasMaxLength(32).IsRequired(); b.Property(x=>x.Reason).HasMaxLength(500).IsRequired();
        b.Property(x=>x.Status).HasMaxLength(16).IsRequired(); b.Property(x=>x.Resolution).HasMaxLength(500);
        b.Property(x=>x.CreatedAtUtc).HasColumnType("datetime2(3)"); b.Property(x=>x.ResolvedAtUtc).HasColumnType("datetime2(3)");
        b.HasIndex(x=>new{x.ReviewRevisionId,x.ReporterUserId}).IsUnique(); b.HasIndex(x=>new{x.Status,x.CreatedAtUtc});
        b.HasOne<ReviewRevision>().WithMany().HasForeignKey(x=>x.ReviewRevisionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ReporterUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
