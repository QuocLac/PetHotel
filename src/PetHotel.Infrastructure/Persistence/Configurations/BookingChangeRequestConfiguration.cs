using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class BookingChangeRequestConfiguration : IEntityTypeConfiguration<BookingChangeRequest>
{
    public void Configure(EntityTypeBuilder<BookingChangeRequest> builder)
    {
        builder.ToTable("BookingChangeRequest", "dbo", t =>
        {
            t.HasCheckConstraint("CK_BookingChangeRequest_RequestType", "[RequestType] IN (N'DATE_CHANGE', N'CANCELLATION', N'TIME_CHANGE', N'ADDON')");
            t.HasCheckConstraint(
                "CK_BookingChangeRequest_RequestStatus",
                "[RequestStatus] IN (N'PENDING', N'APPROVED', N'REJECTED', N'WITHDRAWN')");
            t.HasCheckConstraint(
                "CK_ChangeRequest_Dates",
                "([RequestType] = N'DATE_CHANGE' AND [ProposedCheckInDate] IS NOT NULL AND [ProposedCheckOutDate] IS NOT NULL AND [ProposedCheckOutDate] > [ProposedCheckInDate]) OR ([RequestType] IN (N'CANCELLATION', N'TIME_CHANGE', N'ADDON') AND [ProposedCheckInDate] IS NULL AND [ProposedCheckOutDate] IS NULL)");
            t.HasCheckConstraint("CK_BookingChangeRequest_CustomerReason", "LEN(LTRIM(RTRIM([CustomerReason]))) > 0");
            t.HasCheckConstraint("CK_BookingChangeRequest_TimingSettlement",
                "[TimingSettlementSnapshot] IS NULL OR ([RequestType] = N'TIME_CHANGE' AND [RequestStatus] = N'APPROVED' AND ISJSON([TimingSettlementSnapshot]) = 1)");
            t.HasCheckConstraint(
                "CK_BookingChangeRequest_RefundableAmount",
                "[CalculatedRefundableAmountSnapshot] IS NULL OR [CalculatedRefundableAmountSnapshot] >= 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.BookingId).IsRequired();
        builder.Property(x => x.RequestedByUserId).IsRequired();
        builder.Property(x => x.RequestType).HasMaxLength(20).IsRequired();
        builder.Property(x => x.ProposedCheckInDate).HasColumnType("date");
        builder.Property(x => x.ProposedCheckOutDate).HasColumnType("date");
        builder.Property(x => x.CustomerReason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.RequestStatus).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CalculatedRefundableAmountSnapshot).HasPrecision(18, 0);
        builder.Property(x => x.AppliedPolicyNoteSnapshot).HasMaxLength(300);
        builder.Property(x => x.ReviewedByUserId).IsRequired(false);
        builder.Property(x => x.ReviewedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.StaffDecisionNote).HasMaxLength(500);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => x.BookingId)
            .HasDatabaseName("UX_BookingChangeRequest_Pending")
            .IsUnique()
            .HasFilter("[RequestStatus] = N'PENDING'");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChangeRequest_Booking");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChangeRequest_RequestedByUser");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_BookingChangeRequest_ReviewedByUser");
    }
}
