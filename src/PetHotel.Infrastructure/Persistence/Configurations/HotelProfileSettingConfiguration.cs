using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class HotelProfileSettingConfiguration : IEntityTypeConfiguration<HotelProfileSetting>
{
    public static readonly DateTime SeedUpdatedAtUtc = new(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<HotelProfileSetting> builder)
    {
        builder.ToTable("HotelProfileSetting", "dbo", t =>
        {
            t.HasCheckConstraint("CK_HotelProfileSetting_Singleton", "[Id] = 1");
            t.HasCheckConstraint(
                "CK_HotelProfileSetting_GeoBounds",
                "([Latitude] IS NULL OR ([Latitude] >= -90 AND [Latitude] <= 90)) AND ([Longitude] IS NULL OR ([Longitude] >= -180 AND [Longitude] <= 180))");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.HotelName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.AddressText).HasMaxLength(300).IsRequired();
        builder.Property(x => x.OpeningHoursText).HasMaxLength(500).IsRequired();
        builder.Property(x => x.StandardCheckInTime).HasColumnType("time(0)").IsRequired();
        builder.Property(x => x.StandardCheckOutTime).HasColumnType("time(0)").IsRequired();
        builder.Property(x => x.HotlinePhone).HasMaxLength(20).IsRequired();
        builder.Property(x => x.SupportEmail).HasMaxLength(254).IsRequired();
        builder.Property(x => x.ZaloContactUrl).HasMaxLength(300);
        builder.Property(x => x.GoogleMapsDirectionsUrl).HasMaxLength(500);
        builder.Property(x => x.GoogleMapsEmbedUrl).HasMaxLength(500);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.UpdatedByUserId).IsRequired(false);
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_HotelProfileSetting_UpdatedByUser");

        builder.HasData(new HotelProfileSetting
        {
            Id = 1,
            HotelName = "Pet Hotel Saigon — Khách sạn & Chăm sóc Nội trú Thú cưng",
            AddressText = "227 Nguyễn Văn Cừ, Phường 4, Quận 5, TP. Hồ Chí Minh",
            OpeningHoursText = "Mở cửa đón khách hàng ngày (Thứ Hai – Chủ Nhật): 08:00 – 20:00. Trực chăm sóc thú nội trú 24/7.",
            StandardCheckInTime = new TimeOnly(14, 0, 0),
            StandardCheckOutTime = new TimeOnly(12, 0, 0),
            HotlinePhone = "02838354266",
            SupportEmail = "support@pethotel.example.com",
            ZaloContactUrl = null,
            GoogleMapsDirectionsUrl = "https://www.google.com/maps/dir/?api=1&destination=10.762622,106.682172",
            GoogleMapsEmbedUrl = null,
            Latitude = 10.762622m,
            Longitude = 106.682172m,
            UpdatedByUserId = null,
            UpdatedAtUtc = SeedUpdatedAtUtc
        });
    }
}
