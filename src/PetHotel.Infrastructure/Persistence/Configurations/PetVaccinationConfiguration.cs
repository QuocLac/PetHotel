using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PetVaccinationConfiguration : IEntityTypeConfiguration<PetVaccination>
{
    public void Configure(EntityTypeBuilder<PetVaccination> builder)
    {
        builder.ToTable("PetVaccination", "dbo", t =>
        {
            t.HasCheckConstraint("CK_PetVaccination_VaccineTypeCode", "LEN(LTRIM(RTRIM([VaccineTypeCode]))) > 0");
            t.HasCheckConstraint(
                "CK_PetVaccination_VerificationStatus",
                "[VerificationStatus] IN (N'PENDING_REVIEW', N'VERIFIED', N'REJECTED', N'EXPIRED')");
            t.HasCheckConstraint(
                "CK_PetVaccination_Dates",
                "[ExpiresOnDate] IS NULL OR [ExpiresOnDate] >= [AdministeredDate]");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.PetId).IsRequired();
        builder.Property(x => x.VaccineTypeCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.VaccineName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.BatchOrLotNumber).HasMaxLength(80);
        builder.Property(x => x.AdministeredDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.ExpiresOnDate).HasColumnType("date");
        builder.Property(x => x.ClinicOrVetName).HasMaxLength(150);
        builder.Property(x => x.CertificateMediaAssetId).IsRequired(false);
        builder.Property(x => x.VerificationStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.VerifiedByStaffUserId).IsRequired(false);
        builder.Property(x => x.VerifiedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.VerificationNote).HasMaxLength(500);
        builder.Property(x => x.VerificationSource).HasMaxLength(15);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => new { x.VerificationStatus, x.ExpiresOnDate })
            .HasDatabaseName("IX_PetVaccination_VerificationQueue")
            .IncludeProperties(x => new { x.PetId, x.VaccineTypeCode });

        builder.HasOne<Pet>()
            .WithMany()
            .HasForeignKey(x => x.PetId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PetVaccination_Pet");

        builder.HasOne<MediaAsset>()
            .WithMany()
            .HasForeignKey(x => x.CertificateMediaAssetId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PetVaccination_CertificateMedia");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.VerifiedByStaffUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PetVaccination_VerifiedByStaff");
    }
}
