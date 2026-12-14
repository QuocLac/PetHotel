using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Booking", "dbo", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_Booking_Dates", "[CheckOutDate] > [CheckInDate]");
            t.HasCheckConstraint("CK_Booking_TimedStay", """
                [TimedDepartureLocal] IS NULL OR (
                    [PlannedDropOffTime] IS NOT NULL AND [PlannedPickUpTime] IS NOT NULL
                    AND CONVERT(time(0), [TimedDepartureLocal]) = [PlannedPickUpTime]
                    AND [TimedDepartureLocal] <= CONVERT(datetime2(0), [CheckOutDate])
                    AND [TimedDepartureLocal] > CONVERT(datetime2(0), DATEADD(day, -1, [CheckOutDate]))
                    AND [TimedDepartureLocal] > CONVERT(datetime2(0), DATEADD(second, DATEDIFF(second, CAST('00:00:00' AS time), [PlannedDropOffTime]), CONVERT(datetime2(0), [CheckInDate]))))
                """);
            t.HasCheckConstraint(
                "CK_Booking_BookingStatus",
                "[BookingStatus] IN (N'PENDING', N'CONFIRMED', N'REJECTED', N'CHECKED_IN', N'CHECKED_OUT', N'CANCELLED', N'NO_SHOW')");
            t.HasCheckConstraint(
                "CK_Booking_PaymentStatus",
                "[PaymentStatus] IN (N'UNPAID', N'DEPOSIT_PENDING', N'DEPOSIT_PAID', N'PARTIALLY_PAID', N'PAID_IN_FULL', N'REFUND_PENDING', N'PARTIALLY_REFUNDED', N'REFUNDED')");
            t.HasCheckConstraint("CK_Booking_CurrencyCode", "[CurrencyCode] = 'VND'");
            t.HasCheckConstraint(
                "CK_Booking_Amounts",
                "[SubtotalRoomAmount] >= 0 AND [SubtotalAddonAmount] >= 0 AND [SubtotalSurchargeAmount] >= 0 AND [DiscountAmount] >= 0 AND [FinalTotalAmount] >= 0 AND [RequiredDepositAmount] >= 0 AND [RequiredDepositAmount] <= [FinalTotalAmount]");
            t.HasCheckConstraint(
                "CK_Booking_RejectionReason",
                "[BookingStatus] <> N'REJECTED' OR ([RejectionReason] IS NOT NULL AND LEN(LTRIM(RTRIM([RejectionReason]))) > 0)");
            t.HasCheckConstraint(
                "CK_Booking_CancellationMeta",
                "[BookingStatus] <> N'CANCELLED' OR ([CancelledAtUtc] IS NOT NULL AND [CancellationReason] IS NOT NULL AND LEN(LTRIM(RTRIM([CancellationReason]))) > 0)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BookingCode).HasMaxLength(32).IsRequired()
            .HasSentinel(string.Empty).HasDefaultValueSql(BusinessCodeSql.TemporaryDefault);
        builder.Property(x => x.SubmissionKey).HasMaxLength(24);
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.CheckInDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.CheckOutDate).HasColumnType("date").IsRequired();
        builder.Property(x => x.NightsCount)
            .HasComputedColumnSql("DATEDIFF(DAY, [CheckInDate], [CheckOutDate])", stored: true);
        builder.Property(x => x.PlannedDropOffTime).HasColumnType("time(0)");
        builder.Property(x => x.PlannedPickUpTime).HasColumnType("time(0)");
        builder.Property(x => x.TimedDepartureLocal).HasColumnType("datetime2(0)");
        builder.Property(x => x.CustomerNote).HasMaxLength(1000);
        builder.Property(x => x.StaffInternalNote).HasMaxLength(1000);
        builder.Property(x => x.BookingStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.PaymentStatus).HasMaxLength(25).IsRequired();
        builder.Property(x => x.AppliedPromotionCodeId).IsRequired(false);
        builder.Property(x => x.AppliedPromoCodeSnapshot).HasMaxLength(50);
        builder.Property(x => x.CurrencyCode).HasColumnType("char(3)").HasMaxLength(3).IsUnicode(false).IsRequired();
        builder.Property(x => x.SubtotalRoomAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.SubtotalAddonAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.SubtotalSurchargeAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.DiscountAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.FinalTotalAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.RequiredDepositAmount).HasPrecision(18, 0).IsRequired();
        builder.Property(x => x.DepositDueAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.SubmittedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ResponsibleStaffUserId).IsRequired(false);
        builder.Property(x => x.ReviewedByUserId).IsRequired(false);
        builder.Property(x => x.ReviewedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.CancelledAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.CancellationReason).HasMaxLength(500);
        builder.Property(x => x.ActualCheckInAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ActualCheckOutAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasAlternateKey(x => new { x.Id, x.CustomerId })
            .HasName("AK_Booking_Id_Customer");

        builder.HasIndex(x => new { x.ResponsibleStaffUserId, x.BookingStatus, x.CheckInDate }).HasDatabaseName("IX_Booking_ResponsibleStaff_Status_Date");

        builder.HasIndex(x => new { x.CustomerId, x.SubmissionKey })
            .IsUnique().HasDatabaseName("UX_Booking_Customer_SubmissionKey")
            .HasFilter("[SubmissionKey] IS NOT NULL");

        builder.HasIndex(x => x.BookingCode)
            .HasDatabaseName("UX_Booking_BookingCode")
            .IsUnique();

        builder.HasIndex(x => new { x.BookingStatus, x.CheckInDate, x.SubmittedAtUtc })
            .HasDatabaseName("IX_Booking_StaffQueue")
            .IncludeProperties(x => new
            {
                x.CustomerId,
                x.PaymentStatus,
                x.FinalTotalAmount,
                x.DepositDueAtUtc,
                x.BookingCode
            });

        builder.HasIndex(x => new { x.CustomerId, x.SubmittedAtUtc })
            .HasDatabaseName("IX_Booking_CustomerHistory")
            .IsDescending(false, true)
            .IncludeProperties(x => new
            {
                x.BookingStatus,
                x.PaymentStatus,
                x.CheckInDate,
                x.CheckOutDate,
                x.FinalTotalAmount
            });

        builder.HasOne<CustomerProfile>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Booking_Customer");

        builder.HasOne<PromotionCode>()
            .WithMany()
            .HasForeignKey(x => x.AppliedPromotionCodeId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Booking_AppliedPromotionCode");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ResponsibleStaffUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Booking_ResponsibleStaffUser");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Booking_ReviewedByUser");
    }
}
