using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class StaffProfileConfiguration : IEntityTypeConfiguration<StaffProfile>
{
    public void Configure(EntityTypeBuilder<StaffProfile> builder)
    {
        builder.ToTable("StaffProfile", "dbo", t =>
        {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_StaffProfile_StaffCode", "LEN(LTRIM(RTRIM([StaffCode]))) > 0");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd().HasValueGenerator<SequentialGuidValueGenerator>();
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.StaffCode).HasMaxLength(32).IsRequired()
            .HasSentinel(string.Empty).HasDefaultValueSql(BusinessCodeSql.TemporaryDefault);
        builder.Property(x => x.JobTitle).HasMaxLength(100);
        builder.Property(x => x.IsActiveDuty).IsRequired();
        builder.Property(x => x.HiredDate).HasColumnType("date");
        builder.Property(x => x.CreatedByUserId).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("UX_StaffProfile_UserId")
            .IsUnique();

        builder.HasIndex(x => x.StaffCode)
            .HasDatabaseName("UX_StaffProfile_StaffCode")
            .IsUnique();

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<StaffProfile>(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StaffProfile_User");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_StaffProfile_CreatedByUser");
    }
}
