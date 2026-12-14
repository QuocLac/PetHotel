using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BusinessPriceProgramConfiguration : IEntityTypeConfiguration<BusinessPriceProgram>
{
    public void Configure(EntityTypeBuilder<BusinessPriceProgram> b)
    {
        b.ToTable("BusinessPriceProgram", "dbo", table =>
        {
            table.HasCheckConstraint("CK_BusinessPriceProgram_Dates", "[From] <= [To] AND ([StoppedAtUtc] IS NULL OR [StoppedAtUtc] >= [PublishedAtUtc] AND [PublishedAtUtc] IS NOT NULL)");
            table.HasCheckConstraint("CK_BusinessPriceProgram_Scope", "[Service] BETWEEN 0 AND 3 AND [Weekdays] BETWEEN 1 AND 127 AND [Priority] BETWEEN 0 AND 1000");
            table.HasCheckConstraint("CK_BusinessPriceProgram_Amount", "([Adjustment] = 0 AND [Value] BETWEEN -100 AND 300 AND [Value] <> 0) OR ([Adjustment] = 1 AND [Value] <> 0 AND [Value] BETWEEN -1000000000 AND 1000000000 AND FLOOR([Value]) = [Value]) OR ([Adjustment] = 2 AND [Value] BETWEEN 0 AND 1000000000 AND FLOOR([Value]) = [Value] AND [Stackable] = 0)");
        });
        b.HasKey(p => p.Id);
        b.Property(p => p.Name).HasMaxLength(120);
        b.Property(p => p.Species).HasMaxLength(3);
        b.Property(p => p.MinWeightKg).HasPrecision(5, 2);
        b.Property(p => p.MaxWeightKg).HasPrecision(5, 2);
        b.Property(p => p.Value).HasPrecision(16, 2);
        b.Property(p => p.StopReason).HasMaxLength(500);
        b.HasIndex(p => new { p.Service, p.From, p.To }).HasFilter("[PublishedAtUtc] IS NOT NULL AND [StoppedAtUtc] IS NULL");
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(p => p.Targets).WithOne().HasForeignKey(t => t.ProgramId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BusinessPriceTargetConfiguration : IEntityTypeConfiguration<BusinessPriceTarget>
{
    public void Configure(EntityTypeBuilder<BusinessPriceTarget> b)
    {
        b.ToTable("BusinessPriceTarget", "dbo");
        b.HasKey(t => new { t.ProgramId, t.CatalogId });
        b.HasIndex(t => t.CatalogId);
    }
}
