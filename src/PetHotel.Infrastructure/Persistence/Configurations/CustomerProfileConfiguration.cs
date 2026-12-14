using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class CustomerProfileConfiguration : IEntityTypeConfiguration<CustomerProfile>
{
    public void Configure(EntityTypeBuilder<CustomerProfile> builder)
    {
        builder.ToTable("CustomerProfile", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_CustomerProfile_PreferredContactMethod",
                "[PreferredContactMethod] IN (N'PHONE', N'EMAIL', N'ZALO')");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.PhoneSecondary).HasMaxLength(20);
        builder.Property(x => x.ZaloPhone).HasMaxLength(20);
        builder.Property(x => x.AddressLine).HasMaxLength(300);
        builder.Property(x => x.District).HasMaxLength(100);
        builder.Property(x => x.City).HasMaxLength(100);
        builder.Property(x => x.PreferredContactMethod).HasMaxLength(20).IsRequired().HasDefaultValue("PHONE");
        builder.Property(x => x.InternalStaffNote).HasMaxLength(1000);
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion().IsRequired();

        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("UX_CustomerProfile_UserId")
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<CustomerProfile>(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_CustomerProfile_AspNetUsers");
    }
}
