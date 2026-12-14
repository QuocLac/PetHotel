using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class StayBelongingItemConfiguration : IEntityTypeConfiguration<StayBelongingItem>
{
    public void Configure(EntityTypeBuilder<StayBelongingItem> builder)
    {
        builder.ToTable("StayBelongingItem", "dbo", t =>
        {
            t.HasCheckConstraint("CK_StayBelongingItem_ItemName", "LEN(LTRIM(RTRIM([ItemName]))) > 0");
            t.HasCheckConstraint("CK_StayBelongingItem_Quantity", "[Quantity] >= 1");
            t.HasCheckConstraint(
                "CK_StayBelongingItem_ReturnStatus",
                "[ReturnStatus] IN (N'IN_CUSTODY', N'CONSUMED', N'RETURNED', N'MISSING_OR_DAMAGED')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.StayRecordId).IsRequired();
        builder.Property(x => x.ItemName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Quantity).HasDefaultValue(1).IsRequired();
        builder.Property(x => x.ConditionOnIntake).HasMaxLength(250);
        builder.Property(x => x.ReturnStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.ReturnNote).HasMaxLength(250);

        builder.HasOne<StayRecord>()
            .WithMany()
            .HasForeignKey(x => x.StayRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StayBelongingItem_StayRecord");
    }
}
