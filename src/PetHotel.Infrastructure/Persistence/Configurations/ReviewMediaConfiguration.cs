using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ReviewMediaConfiguration : IEntityTypeConfiguration<ReviewMedia>
{
    public void Configure(EntityTypeBuilder<ReviewMedia> builder)
    {
        builder.ToTable("ReviewMedia", "dbo", t => t.HasCheckConstraint("CK_ReviewMedia_Bytes",
            "DATALENGTH([Image]) BETWEEN 1 AND 2097152 AND DATALENGTH([Thumbnail]) BETWEEN 1 AND 2097152"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.Image).IsRequired();
        builder.Property(x => x.Thumbnail).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        builder.HasOne<ReviewRevision>().WithMany().HasForeignKey(x => x.OriginalRevisionId).OnDelete(DeleteBehavior.Restrict);
    }
}
