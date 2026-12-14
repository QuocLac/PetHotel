using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class HealthIncidentConfiguration : IEntityTypeConfiguration<HealthIncident>
{
    public void Configure(EntityTypeBuilder<HealthIncident> builder)
    {
        builder.ToTable("HealthIncident", "dbo", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint(
                "CK_HealthIncident_Severity",
                "[Severity] IN (N'LOW', N'MODERATE', N'URGENT', N'CRITICAL_EMERGENCY')");
            t.HasCheckConstraint(
                "CK_HealthIncident_IncidentStatus",
                "[IncidentStatus] IN (N'OPEN', N'CONTACTING_OWNER', N'IN_TREATMENT', N'RESOLVED', N'CLOSED')");
            t.HasCheckConstraint("CK_HealthIncident_Symptoms", "LEN(LTRIM(RTRIM([SymptomsAndDescription]))) > 0");
            t.HasCheckConstraint(
                "CK_HealthIncident_Resolution",
                "[IncidentStatus] NOT IN (N'RESOLVED', N'CLOSED') OR ([ResolvedAtUtc] IS NOT NULL AND [ResolutionSummary] IS NOT NULL AND LEN(LTRIM(RTRIM([ResolutionSummary]))) > 0)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.IncidentCode).HasMaxLength(32).IsRequired()
            .HasSentinel(string.Empty).HasDefaultValueSql(BusinessCodeSql.TemporaryDefault);
        builder.Property(x => x.StayRecordId).IsRequired();
        builder.Property(x => x.Severity).HasMaxLength(25).IsRequired();
        builder.Property(x => x.IncidentStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.DetectedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ReportedByUserId).IsRequired();
        builder.Property(x => x.SymptomsAndDescription).HasMaxLength(1500).IsRequired();
        builder.Property(x => x.ImmediateFirstAidTaken).HasMaxLength(1000);
        builder.Property(x => x.EmergencyContactAttempted).IsRequired();
        builder.Property(x => x.VetEscalationRequired).IsRequired();
        builder.Property(x => x.ResolvedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ResolutionSummary).HasMaxLength(1000);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(x => x.IncidentCode)
            .HasDatabaseName("UX_HealthIncident_IncidentCode")
            .IsUnique();

        builder.HasIndex(x => new { x.IncidentStatus, x.Severity, x.DetectedAtUtc })
            .HasDatabaseName("IX_HealthIncident_OpenPriority")
            .IsDescending(false, false, true);

        builder.HasOne<StayRecord>()
            .WithMany()
            .HasForeignKey(x => x.StayRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_HealthIncident_StayRecord");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ReportedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_HealthIncident_ReportedByUser");
    }
}
