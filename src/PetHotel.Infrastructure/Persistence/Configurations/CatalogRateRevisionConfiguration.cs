using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class CatalogRateRevisionConfiguration : IEntityTypeConfiguration<CatalogRateRevision>
{
    public void Configure(EntityTypeBuilder<CatalogRateRevision> b)
    {
        b.ToTable("CatalogRateRevision", "dbo", t =>
        {
            t.HasCheckConstraint("CK_CatalogRateRevision_Values", "[Service] IN (2,3) AND [From] <= [To] AND [Amount] >= 0");
        });
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.Service, x.SourceId, x.From }).IsUnique();
        b.Property(x => x.Amount).HasPrecision(18, 0);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PublishedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
