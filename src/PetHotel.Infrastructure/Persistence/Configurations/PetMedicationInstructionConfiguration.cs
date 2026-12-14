using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PetMedicationInstructionConfiguration : IEntityTypeConfiguration<PetMedicationInstruction>
{
    public void Configure(EntityTypeBuilder<PetMedicationInstruction> builder)
    {
        builder.ToTable("PetMedicationInstruction", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_PetMedicationInstruction_Route",
                "[AdministrationRoute] IN (N'ORAL', N'TOPICAL', N'EYE_DROPS', N'EAR_DROPS', N'OTHER')");
            t.HasCheckConstraint(
                "CK_PetMedicationInstruction_Dates",
                "[EndDate] IS NULL OR [StartDate] IS NULL OR [EndDate] >= [StartDate]");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.PetId).IsRequired();
        builder.Property(x => x.MedicationName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Dosage).HasMaxLength(100).IsRequired();
        builder.Property(x => x.FrequencyAndTiming).HasMaxLength(150).IsRequired();
        builder.Property(x => x.AdministrationRoute).HasMaxLength(50).IsRequired();
        builder.Property(x => x.StartDate).HasColumnType("date");
        builder.Property(x => x.EndDate).HasColumnType("date");
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasOne<Pet>()
            .WithMany()
            .HasForeignKey(x => x.PetId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PetMedicationInstruction_Pet");
    }
}
