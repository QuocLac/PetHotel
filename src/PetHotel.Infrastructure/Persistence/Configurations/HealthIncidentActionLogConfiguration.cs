using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class HealthIncidentActionLogConfiguration : IEntityTypeConfiguration<HealthIncidentActionLog>
{
    public void Configure(EntityTypeBuilder<HealthIncidentActionLog> builder)
    {
        builder.ToTable("HealthIncidentActionLog", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_HealthIncidentActionLog_ActionType",
                "[ActionType] IN (N'CALL_OWNER', N'CALL_EMERGENCY_CONTACT', N'SEND_ALERT', N'FIRST_AID', N'VET_TRANSFER', N'STATUS_UPDATE')");
            t.HasCheckConstraint(
                "CK_HealthIncidentActionLog_ContactOutcome",
                "[ContactOutcome] IS NULL OR [ContactOutcome] IN (N'REACHED_CONFIRMED', N'NO_ANSWER', N'LEFT_MESSAGE', N'NOT_APPLICABLE')");
            t.HasCheckConstraint("CK_HealthIncidentActionLog_ActionDetail", "LEN(LTRIM(RTRIM([ActionDetail]))) > 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.HealthIncidentId).IsRequired();
        builder.Property(x => x.ActionType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.ContactTargetSnapshot).HasMaxLength(150);
        builder.Property(x => x.ContactOutcome).HasMaxLength(30);
        builder.Property(x => x.ActionDetail).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.PerformedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.PerformedByUserId).IsRequired();

        builder.HasOne<HealthIncident>()
            .WithMany()
            .HasForeignKey(x => x.HealthIncidentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_HealthIncidentActionLog_Incident");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_HealthIncidentActionLog_PerformedByUser");
    }
}
