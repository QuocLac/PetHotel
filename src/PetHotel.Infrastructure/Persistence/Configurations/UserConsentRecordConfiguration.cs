using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class UserConsentRecordConfiguration : IEntityTypeConfiguration<UserConsentRecord>
{
    public void Configure(EntityTypeBuilder<UserConsentRecord> builder)
    {
        builder.ToTable("UserConsentRecord", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_UserConsent_ConsentType",
                "[ConsentType] IN (N'PRIVACY_POLICY', N'MARKETING_COMMUNICATION')");
            t.HasCheckConstraint(
                "CK_UserConsent_PolicyCodeMatch",
                "([ConsentType] = N'PRIVACY_POLICY' AND [PolicyEntryCode] = N'PRIVACY_POLICY') OR ([ConsentType] = N'MARKETING_COMMUNICATION' AND [PolicyEntryCode] = N'MARKETING_CONSENT_TERMS')");
            t.HasCheckConstraint(
                "CK_UserConsent_SourceChannel",
                "[SourceChannel] IN (N'REGISTRATION_FORM', N'ACCOUNT_PRIVACY_SETTINGS', N'BOOKING_CHECKOUT')");
            t.HasCheckConstraint(
                "CK_UserConsent_IpHashPair",
                "([IpAddressHash] IS NULL AND [IpHashKeyVersion] IS NULL) OR ([IpAddressHash] IS NOT NULL AND [IpHashKeyVersion] IS NOT NULL)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();

        builder.Property(x => x.ConsentSequence)
            .ValueGeneratedOnAdd()
            .UseIdentityColumn()
            .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.ConsentType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.PolicyEntryCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.PolicyVersion).HasMaxLength(32).IsRequired();
        builder.Property(x => x.IsGranted).IsRequired();
        builder.Property(x => x.SourceChannel).HasMaxLength(40).IsRequired();
        builder.Property(x => x.IpAddressHash).HasMaxLength(64);
        builder.Property(x => x.IpHashKeyVersion).HasMaxLength(16);
        builder.Property(x => x.ActionAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => x.ConsentSequence)
            .HasDatabaseName("UX_UserConsentRecord_ConsentSequence")
            .IsUnique();

        builder.HasIndex(x => new { x.UserId, x.ConsentType, x.ActionAtUtc, x.ConsentSequence })
            .HasDatabaseName("IX_UserConsentRecord_Lookup")
            .IsDescending(false, false, true, true);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_UserConsent_User");

        builder.HasOne<PolicyFaqEntry>()
            .WithMany()
            .HasForeignKey(x => new { x.PolicyEntryCode, x.PolicyVersion })
            .HasPrincipalKey(x => new { x.EntryCode, x.VersionTag })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_UserConsent_PolicyVersion");
    }
}
