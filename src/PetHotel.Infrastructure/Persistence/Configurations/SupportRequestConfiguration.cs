using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class SupportRequestConfiguration : IEntityTypeConfiguration<SupportRequest>
{
    public void Configure(EntityTypeBuilder<SupportRequest> builder)
    {
        builder.ToTable("SupportRequest", "dbo", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint(
                "CK_SupportRequest_PreferredChannel",
                "[PreferredChannel] IN (N'PHONE_CALL', N'ZALO', N'EMAIL', N'LIVE_CHAT')");
            t.HasCheckConstraint(
                "CK_SupportRequest_SourceContext",
                "[SourceContext] IN (N'CONTACT_PAGE', N'BOOKING_DETAIL', N'CHATBOT_ESCALATION')");
            t.HasCheckConstraint(
                "CK_SupportRequest_Status",
                "[Status] IN (N'OPEN', N'IN_PROGRESS', N'RESOLVED', N'CLOSED')");
            t.HasCheckConstraint(
                "CK_SupportRequest_RequiredText",
                "LEN(LTRIM(RTRIM([ContactName]))) > 0 AND LEN(LTRIM(RTRIM([TopicSummary]))) > 0 AND (([PreferredChannel] = N'LIVE_CHAT' AND [SourceContext] = N'CHATBOT_ESCALATION' AND [CustomerId] IS NOT NULL AND [RelatedBookingId] IS NULL) OR ([PreferredChannel] <> N'LIVE_CHAT' AND LEN(LTRIM(RTRIM([ContactPhone]))) > 0))");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.TicketCode).HasMaxLength(32).IsRequired()
            .HasSentinel(string.Empty).HasDefaultValueSql(BusinessCodeSql.TemporaryDefault);
        builder.Property(x => x.CustomerId).IsRequired(false);
        builder.Property(x => x.ContactName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.ContactPhone).HasMaxLength(20).IsRequired();
        builder.Property(x => x.ContactEmail).HasMaxLength(254);
        builder.Property(x => x.PreferredChannel).HasMaxLength(20).IsRequired();
        builder.Property(x => x.SourceContext).HasMaxLength(30).IsRequired();
        builder.Property(x => x.RelatedBookingId).IsRequired(false);
        builder.Property(x => x.TopicSummary).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.AssignedStaffUserId).IsRequired(false);
        builder.Property(x => x.StaffResolutionNote).HasMaxLength(1000);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.ResolvedAtUtc).HasColumnType("datetime2(3)");

        builder.HasIndex(x => x.TicketCode)
            .HasDatabaseName("UX_SupportRequest_TicketCode")
            .IsUnique();

        builder.HasOne<CustomerProfile>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SupportRequest_Customer");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.RelatedBookingId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SupportRequest_Booking");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.AssignedStaffUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_SupportRequest_AssignedStaffUser");
    }
}
