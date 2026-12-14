using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class GroomingConfiguration :
    IEntityTypeConfiguration<GroomingCategory>, IEntityTypeConfiguration<GroomingService>,
    IEntityTypeConfiguration<GroomingPackageItem>, IEntityTypeConfiguration<GroomingRate>,
    IEntityTypeConfiguration<GroomingCapability>, IEntityTypeConfiguration<GroomingShift>,
    IEntityTypeConfiguration<GroomingAppointment>, IEntityTypeConfiguration<GroomingLine>,
    IEntityTypeConfiguration<GroomingEvent>, IEntityTypeConfiguration<GroomingPayment>,
    IEntityTypeConfiguration<GroomingPhoto>
{
    public void Configure(EntityTypeBuilder<GroomingCategory> b)
    {
        b.ToTable("GroomingCategory", "dbo");
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => x.Name).IsUnique();
    }

    public void Configure(EntityTypeBuilder<GroomingService> b)
    {
        b.ToTable("GroomingService", "dbo");
        b.Property(x => x.Name).HasMaxLength(120);
        b.Property(x => x.Description).HasMaxLength(650);
        b.Property(x => x.CoverPath).HasMaxLength(150);
        b.HasIndex(x => new { x.CategoryId, x.Name }).IsUnique();
        b.HasIndex(x => x.HotelAddonServiceId).IsUnique();
        b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AddonService>().WithMany().HasForeignKey(x => x.HotelAddonServiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Rates).WithOne().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Components).WithOne().HasForeignKey(x => x.PackageId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<GroomingPackageItem> b)
    {
        b.ToTable("GroomingPackageItem", "dbo", t =>
            t.HasCheckConstraint("CK_GroomingPackageItem_Distinct", "[PackageId] <> [ServiceId]"));
        b.HasKey(x => new { x.PackageId, x.ServiceId });
        b.HasOne(x => x.Service).WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<GroomingRate> b)
    {
        b.ToTable("GroomingRate", "dbo", t =>
            t.HasCheckConstraint("CK_GroomingRate_Values",
                "[Species] IN ('DOG','CAT') AND [Coat] IN ('SHORT','LONG') AND [FromKg] >= 0 AND " +
                "([UnderKg] IS NULL OR [UnderKg] > [FromKg]) AND [Price] >= 0 AND [Minutes] BETWEEN 5 AND 360 " +
                "AND [BufferMinutes] BETWEEN 0 AND 120"));
        b.Property(x => x.Species).HasMaxLength(10);
        b.Property(x => x.Coat).HasMaxLength(10);
        b.Property(x => x.FromKg).HasPrecision(5, 2);
        b.Property(x => x.UnderKg).HasPrecision(5, 2);
        b.Property(x => x.Price).HasPrecision(18, 0);
        b.HasIndex(x => new { x.ServiceId, x.Species, x.Coat, x.IsActive, x.FromKg });
        b.HasAlternateKey(x => new { x.Id, x.ServiceId });
    }

    public void Configure(EntityTypeBuilder<GroomingCapability> b)
    {
        b.ToTable("GroomingCapability", "dbo");
        b.HasKey(x => new { x.StaffUserId, x.ServiceId });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.StaffUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GroomingService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<GroomingShift> b)
    {
        b.ToTable("GroomingShift", "dbo", t =>
            t.HasCheckConstraint("CK_GroomingShift_Range", "[StartsAtUtc] < [EndsAtUtc]"));
        b.Property(x => x.Note).HasMaxLength(200);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.StaffUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.StaffUserId, x.StartsAtUtc, x.EndsAtUtc });
    }

    public void Configure(EntityTypeBuilder<GroomingAppointment> b)
    {
        b.ToTable("GroomingAppointment", "dbo", t =>
        {
            t.HasCheckConstraint("CK_GroomingAppointment_Range", "[StartsAtUtc] < [ReservedUntilUtc]");
            t.HasCheckConstraint("CK_GroomingAppointment_Amounts",
                "[OriginalQuote] >= 0 AND ([FinalAmount] IS NULL OR [FinalAmount] >= 0) AND [QuotedWeightKg] > 0 " +
                "AND ([IntakeWeightKg] IS NULL OR [IntakeWeightKg] > 0)");
            t.HasCheckConstraint("CK_GroomingAppointment_Hotel",
                "([BookingAddonItemId] IS NULL AND [BookingPetItemId] IS NULL) OR " +
                "([BookingAddonItemId] IS NOT NULL AND [BookingPetItemId] IS NOT NULL)");
        });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.PetName).HasMaxLength(100);
        b.Property(x => x.Species).HasMaxLength(10);
        b.Property(x => x.Coat).HasMaxLength(10);
        b.Property(x => x.CustomerNote).HasMaxLength(600);
        b.Property(x => x.IntakeNote).HasMaxLength(600);
        b.Property(x => x.StopReason).HasMaxLength(600);
        b.Property(x => x.QuotedWeightKg).HasPrecision(5, 2);
        b.Property(x => x.IntakeWeightKg).HasPrecision(5, 2);
        b.Property(x => x.OriginalQuote).HasPrecision(18, 0);
        b.Property(x => x.FinalAmount).HasPrecision(18, 0);
        b.HasIndex(x => new { x.CustomerId, x.RequestKey }).IsUnique();
        b.HasIndex(x => new { x.StaffUserId, x.StartsAtUtc, x.ReservedUntilUtc });
        b.HasIndex(x => new { x.PetId, x.StartsAtUtc, x.ReservedUntilUtc });
        b.HasIndex(x => x.BookingAddonItemId).IsUnique();
        b.HasOne<Pet>().WithMany().HasForeignKey(x => new { x.PetId, x.CustomerId })
            .HasPrincipalKey(x => new { x.Id, x.CustomerId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BookingPetItem>().WithMany().HasForeignKey(x => new { x.BookingPetItemId, x.PetId })
            .HasPrincipalKey(x => new { x.Id, x.PetId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BookingAddonItem>().WithMany().HasForeignKey(x => new { x.BookingAddonItemId, x.BookingPetItemId })
            .HasPrincipalKey(x => new { x.Id, x.BookingPetItemId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.StaffUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PerformedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Adjustments).WithOne().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Payments).WithOne().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Photos).WithOne().HasForeignKey(x => x.AppointmentId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<GroomingLine> b)
    {
        b.ToTable("GroomingLine", "dbo", t => t.HasCheckConstraint("CK_GroomingLine_Values",
            "[Price] >= 0 AND [Minutes] BETWEEN 5 AND 360 AND [BufferMinutes] BETWEEN 0 AND 120"));
        b.Property(x => x.Name).HasMaxLength(120);
        b.Property(x => x.Components).HasMaxLength(1000);
        b.Property(x => x.Price).HasPrecision(18, 0);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(25);
        b.HasAlternateKey(x => new { x.Id, x.AppointmentId });
        b.HasOne<GroomingLine>().WithMany().HasForeignKey(x => new { x.ReplacesLineId, x.AppointmentId })
            .HasPrincipalKey(x => new { x.Id, x.AppointmentId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<GroomingRate>().WithMany().HasForeignKey(x => new { x.RateId, x.ServiceId })
            .HasPrincipalKey(x => new { x.Id, x.ServiceId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AcceptedByUserId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<GroomingEvent> b)
    {
        b.ToTable("GroomingEvent", "dbo");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Note).HasMaxLength(700);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AppointmentId, x.OccurredAtUtc });
    }

    public void Configure(EntityTypeBuilder<GroomingPayment> b)
    {
        b.ToTable("GroomingPayment", "dbo", t => t.HasCheckConstraint("CK_GroomingPayment_Values",
            "[Amount] > 0 AND (([Kind] = 'Refund' AND [RefundedPaymentId] IS NOT NULL) OR " +
            "([Kind] <> 'Refund' AND [RefundedPaymentId] IS NULL))"));
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Amount).HasPrecision(18, 0);
        b.Property(x => x.Reference).HasMaxLength(100);
        b.HasIndex(x => new { x.AppointmentId, x.RequestKey }).IsUnique();
        b.HasIndex(x => x.Reference).IsUnique().HasFilter("[Reference] IS NOT NULL AND [Status] = 'Confirmed'");
        b.HasAlternateKey(x => new { x.Id, x.AppointmentId });
        b.HasOne<GroomingPayment>().WithMany().HasForeignKey(x => new { x.RefundedPaymentId, x.AppointmentId })
            .HasPrincipalKey(x => new { x.Id, x.AppointmentId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ConfirmedByUserId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<GroomingPhoto> b)
    {
        b.ToTable("GroomingPhoto", "dbo", t =>
            t.HasCheckConstraint("CK_GroomingPhoto_Stage", "[Stage] IN ('BEFORE','AFTER')"));
        b.Property(x => x.StorageKey).HasMaxLength(180);
        b.Property(x => x.Stage).HasMaxLength(10);
        b.HasIndex(x => x.StorageKey).IsUnique();
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
