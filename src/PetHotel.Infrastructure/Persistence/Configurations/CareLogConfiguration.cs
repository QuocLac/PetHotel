using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class CareLogConfiguration : IEntityTypeConfiguration<CareLog>
{
    public void Configure(EntityTypeBuilder<CareLog> builder)
    {
        builder.ToTable("CareLog", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_CareLog_CareType",
                "[CareType] IN (N'FEEDING', N'WATER', N'EXERCISE_PLAY', N'MEDICATION', N'HYGIENE_GROOMING', N'GENERAL_OBSERVATION')");
            t.HasCheckConstraint(
                "CK_CareLog_AppetiteOrMood",
                "[AppetiteOrMoodLevel] IS NULL OR [AppetiteOrMoodLevel] IN (N'NORMAL', N'REDUCED', N'REFUSED', N'ENERGETIC', N'ANXIOUS')");
            t.HasCheckConstraint("CK_CareLog_SummaryNote", "LEN(LTRIM(RTRIM([SummaryNote]))) > 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.StayRecordId).IsRequired();
        builder.Property(x => x.CareType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.MedicationInstructionId).IsRequired(false);
        builder.Property(x => x.PerformedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.PerformedByUserId).IsRequired();
        builder.Property(x => x.AppetiteOrMoodLevel).HasMaxLength(25);
        builder.Property(x => x.SummaryNote).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.IsVisibleToCustomer).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasOne<StayRecord>()
            .WithMany()
            .HasForeignKey(x => x.StayRecordId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CareLog_StayRecord");

        builder.HasOne<PetMedicationInstruction>()
            .WithMany()
            .HasForeignKey(x => x.MedicationInstructionId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CareLog_MedicationInstruction");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CareLog_PerformedByUser");
    }
}
