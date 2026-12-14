using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class GroomingReviewConfiguration : IEntityTypeConfiguration<GroomingReview>
{
    public void Configure(EntityTypeBuilder<GroomingReview> builder)
    {
        builder.ToTable("GroomingReview", "dbo", t =>
        {
            t.HasCheckConstraint("CK_GroomingReview_Rating", "[Rating] BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_GroomingReview_RevisionNumbers",
                "[LatestRevisionNumber] >= 1 AND ([PublishedRevisionNumber] IS NULL OR ([PublishedRevisionNumber] >= 1 AND [PublishedRevisionNumber] <= [LatestRevisionNumber]))");
            t.HasCheckConstraint(
                "CK_GroomingReview_ModerationStatus",
                "[ModerationStatus] IN (N'PENDING', N'APPROVED_PUBLIC', N'REJECTED_HIDDEN')");
            t.HasCheckConstraint(
                "CK_GroomingReview_ModerationReason",
                "[ModerationStatus] <> N'REJECTED_HIDDEN' OR ([ModeratedAtUtc] IS NOT NULL AND [ModerationReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ModerationReason]))) > 0)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.AppointmentId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.Rating).HasColumnType("tinyint").IsRequired();
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Comment).HasMaxLength(1500).IsRequired();
        builder.Property(x => x.ModerationStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.ModeratedByUserId).IsRequired(false);
        builder.Property(x => x.ModeratedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ModerationReason).HasMaxLength(500);
        builder.Property(x => x.StaffPublicReply).HasMaxLength(1000);
        builder.Property(x => x.RepliedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.Property(x => x.LatestRevisionNumber).HasDefaultValue(1);
        builder.Property(x => x.PublishedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.WithdrawnAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ServiceSnapshotJson);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.AppointmentId)
            .HasDatabaseName("UX_GroomingReview_AppointmentId")
            .IsUnique();

        builder.HasOne<GroomingAppointment>()
            .WithMany()
            .HasForeignKey(x => new { x.AppointmentId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_GroomingReview_Appointment_Customer");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ModeratedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_GroomingReview_ModeratedByUser");
    }
}
