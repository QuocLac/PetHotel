using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ReconciliationRecordConfiguration : IEntityTypeConfiguration<ReconciliationRecord>
{
    public void Configure(EntityTypeBuilder<ReconciliationRecord> builder)
    {
        builder.ToTable("ReconciliationRecord", "dbo", t =>
        {
            t.HasCheckConstraint("CK_ReconciliationRecord_Period", "[PeriodEndUtc] > [PeriodStartUtc]");
            t.HasCheckConstraint(
                "CK_ReconciliationRecord_Counts",
                "[TotalMatchedCount] >= 0 AND [TotalDiscrepancyCount] >= 0");
            t.HasCheckConstraint(
                "CK_ReconciliationRecord_Status",
                "[Status] IN (N'OPEN', N'BALANCED', N'DISCREPANCY_OPEN', N'RESOLVED')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BatchCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.ProviderName).HasMaxLength(40).IsRequired();
        builder.Property(x => x.PeriodStartUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.PeriodEndUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.TotalMatchedCount).IsRequired();
        builder.Property(x => x.TotalDiscrepancyCount).IsRequired();
        builder.Property(x => x.ProviderReportedNetAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.SystemRecordedNetAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(25).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.ExecutedByUserId).IsRequired();
        builder.Property(x => x.ExecutedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => x.BatchCode)
            .HasDatabaseName("UX_ReconciliationRecord_BatchCode")
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ExecutedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ReconciliationRecord_ExecutedByUser");
    }
}
