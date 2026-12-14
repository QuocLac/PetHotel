using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PetHealthProfileConfiguration : IEntityTypeConfiguration<PetHealthProfile>
{
    public void Configure(EntityTypeBuilder<PetHealthProfile> builder)
    {
        builder.ToTable("PetHealthProfile", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_PetHealthProfile_FeedingScheduleNote",
                "LEN(LTRIM(RTRIM([FeedingScheduleNote]))) > 0");
        });

        builder.HasKey(x => x.PetId);
        builder.Property(x => x.PetId).ValueGeneratedNever();
        builder.Property(x => x.Allergies).HasMaxLength(1000);
        builder.Property(x => x.MedicalConditions).HasMaxLength(1000);
        builder.Property(x => x.BehavioralNotes).HasMaxLength(1000);
        builder.Property(x => x.FeedingScheduleNote).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.SpecialCareInstructions).HasMaxLength(1000);
        builder.Property(x => x.VetClinicName).HasMaxLength(150);
        builder.Property(x => x.VetPhone).HasMaxLength(20);
        builder.Property(x => x.UpdatedByUserId).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasOne<Pet>()
            .WithOne()
            .HasForeignKey<PetHealthProfile>(x => x.PetId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PetHealthProfile_Pet");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PetHealthProfile_UpdatedByUser");
    }
}
