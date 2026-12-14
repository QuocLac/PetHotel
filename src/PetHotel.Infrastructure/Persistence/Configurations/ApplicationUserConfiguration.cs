using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("AspNetUsers", "dbo", t =>
        {
            t.HasCheckConstraint("CK_AspNetUsers_AccessFailedCount", "[AccessFailedCount] >= 0");
            t.HasCheckConstraint("CK_AspNetUsers_FullName", "LEN(LTRIM(RTRIM([FullName]))) > 0");
            t.HasCheckConstraint("CK_AspNetUsers_AccountStatus", "[AccountStatus] IN (N'ACTIVE', N'LOCKED', N'DEACTIVATED')");
            t.HasCheckConstraint("CK_AspNetUsers_DeactivatedMeta", "[AccountStatus] <> N'DEACTIVATED' OR [DeactivatedAtUtc] IS NOT NULL");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id)
            .ValueGeneratedOnAdd()
            .HasValueGenerator<SequentialGuidValueGenerator>();

        builder.Property(x => x.UserName).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedUserName).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.EmailConfirmed).IsRequired();
        builder.Property(x => x.PasswordHash).IsRequired(false);
        builder.Property(x => x.SecurityStamp).IsRequired();
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken().IsRequired(false);
        builder.Property(x => x.PhoneNumber).HasMaxLength(20).IsRequired(false);
        builder.Property(x => x.PhoneNumberConfirmed).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.TwoFactorEnabled).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.LockoutEnd).IsRequired(false);
        builder.Property(x => x.LockoutEnabled).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.AccessFailedCount).IsRequired().HasDefaultValue(0);

        builder.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.AvatarStorageKey).HasMaxLength(36).IsUnicode(false).IsRequired(false);
        builder.Property(x => x.AccountStatus).HasMaxLength(20).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.DeactivatedAtUtc).HasColumnType("datetime2(3)").IsRequired(false);
        builder.Property(x => x.LastLoginAtUtc).HasColumnType("datetime2(3)").IsRequired(false);

        builder.HasIndex(x => x.NormalizedUserName)
            .HasDatabaseName("UX_AspNetUsers_NormalizedUserName")
            .IsUnique()
            .HasFilter(null);

        builder.HasIndex(x => x.NormalizedEmail)
            .HasDatabaseName("UX_AspNetUsers_NormalizedEmail")
            .IsUnique()
            .HasFilter(null);
    }
}
