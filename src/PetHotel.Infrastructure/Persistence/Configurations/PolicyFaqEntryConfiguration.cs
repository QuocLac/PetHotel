using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class PolicyFaqEntryConfiguration : IEntityTypeConfiguration<PolicyFaqEntry>
{
    public static readonly Guid PrivacyPolicyV1Id = new("55555555-5555-4555-8555-000000000001");
    public static readonly Guid MarketingConsentTermsV1Id = new("55555555-5555-4555-8555-000000000002");
    public static readonly DateTime SeedApprovedAtUtc = new(2026, 10, 30, 0, 0, 0, DateTimeKind.Utc);

    public const string PrivacyPolicyV1Body =
        "1. Phạm vi dữ liệu thu thập: Pet Hotel thu thập thông tin định danh và liên hệ của chủ nuôi (họ tên, email, số điện thoại), người liên hệ khẩn cấp, hồ sơ thú cưng (đặc điểm thể chất, lịch sử tiêm phòng, tình trạng sức khỏe, khẩu phần ăn, hướng dẫn dùng thuốc, hình ảnh/video chăm sóc nội trú), hồ sơ đặt phòng, giao dịch thanh toán/hoàn tiền và dấu vết bảo mật kỹ thuật (mã băm giả danh HMAC-SHA256 IpAddressHash kèm phiên bản khóa, không lưu địa chỉ IP thô trong cơ sở dữ liệu).\n" +
        "2. Mục đích xử lý: Quản lý tài khoản và xác thực quyền sở hữu; kiểm tra điều kiện an toàn, sức khỏe và sức chứa phòng lưu trú; thực hiện chăm sóc nội trú và liên lạc khẩn cấp khi phát sinh sự cố y tế; xuất bảng kê chi phí, thanh toán, hoàn tiền và đối soát; phòng chống truy cập trái phép và kiểm toán vận hành.\n" +
        "3. Bảo mật và chia sẻ dữ liệu: Hồ sơ thú cưng và tư liệu hình ảnh chăm sóc được phân quyền truy cập riêng tư giữa chủ sở hữu hợp pháp và nhân sự vận hành (OWNER_AND_STAFF), không công khai tự do. Pet Hotel không bán dữ liệu cá nhân cho bên thứ ba; chỉ chuyển giao thông tin tối thiểu cần thiết cho đối tác hạ tầng thanh toán, gửi email hoặc xác thực đăng nhập khi chức năng tương ứng được kích hoạt hợp lệ.\n" +
        "4. Lưu trữ và quyền của chủ thể dữ liệu: Sổ cái đồng ý chính sách và nhật ký kiểm toán được lưu giữ tối thiểu 24 tháng phục vụ tra soát an toàn; chứng từ đặt phòng, lưu trú và thanh toán được bảo toàn theo quy định kế toán - vận hành. Khách hàng có quyền xem, cập nhật thông tin liên hệ và gửi yêu cầu hỗ trợ về dữ liệu cá nhân qua kênh hỗ trợ chính thức của khách sạn.";

    public const string MarketingConsentTermsV1Body =
        "1. Tính chất tự nguyện: Việc đồng ý nhận thông tin khuyến mãi và tiếp thị từ Pet Hotel là hoàn toàn tự nguyện (mặc định không tích chọn sẵn khi đăng ký) và không phải là điều kiện bắt buộc để tạo tài khoản hay sử dụng dịch vụ đặt phòng nội trú.\n" +
        "2. Phạm vi thông tin gửi: Khi Quý khách chủ động cấp quyền (Opt-in), Pet Hotel được phép gửi thông báo về chương trình ưu đãi theo mùa, mã giảm giá (Promotion Code) và bản tin chăm sóc thú cưng tới địa chỉ email đăng ký của Quý khách.\n" +
        "3. Quyền rút lại sự đồng ý bất cứ lúc nào (Opt-out): Quý khách có thể hủy nhận tin tiếp thị bất kỳ lúc nào tại mục Cài đặt Quyền riêng tư của tài khoản. Mọi thao tác cấp hoặc rút lại sự đồng ý đều được ghi nhận minh bạch kèm dấu thời gian và phiên bản điều khoản trong sổ cái UserConsentRecord. Ngay khi rút lại sự đồng ý, hệ thống dừng gửi email tiếp thị nhưng vẫn duy trì các thông báo giao dịch thiết yếu (xác nhận đặt phòng, đặt lại mật khẩu và cảnh báo y tế khẩn cấp của thú cưng đang lưu trú).";

    public void Configure(EntityTypeBuilder<PolicyFaqEntry> builder)
    {
        builder.ToTable("PolicyFaqEntry", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_PolicyFaqEntry_ContentType",
                "[ContentType] IN (N'SERVICE_POLICY', N'FAQ_ITEM', N'PRIVACY_POLICY')");
            t.HasCheckConstraint(
                "CK_PolicyFaqEntry_Category",
                "[Category] IN (N'BOOKING', N'VACCINE', N'PRICING', N'CARE', N'PRIVACY', N'GENERAL')");
            t.HasCheckConstraint(
                "CK_PolicyFaqEntry_CurrentMustBePublished",
                "[IsCurrentVersion] = 0 OR [IsPublished] = 1");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.EntryCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(80).IsRequired();
        builder.Property(x => x.TitleOrQuestion).HasMaxLength(250).IsRequired();
        builder.Property(x => x.ApprovedBodyOrAnswer).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.VersionTag).HasMaxLength(32).IsRequired();
        builder.Property(x => x.SortOrder).IsRequired();
        builder.Property(x => x.IsPublished).IsRequired();
        builder.Property(x => x.IsCurrentVersion).IsRequired();
        builder.Property(x => x.ApprovedByUserId).IsRequired(false);
        builder.Property(x => x.ApprovedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(3)").IsRequired();

        builder.HasAlternateKey(x => new { x.EntryCode, x.VersionTag })
            .HasName("UX_PolicyFaqEntry_CodeVersion");

        builder.HasIndex(x => x.EntryCode)
            .HasDatabaseName("UX_PolicyFaqEntry_CurrentPerCode")
            .IsUnique()
            .HasFilter("[IsCurrentVersion] = 1");

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_PolicyFaqEntry_ApprovedByUser");

        builder.HasData(
            new PolicyFaqEntry
            {
                Id = PrivacyPolicyV1Id,
                EntryCode = "PRIVACY_POLICY",
                ContentType = "PRIVACY_POLICY",
                Category = "PRIVACY",
                TitleOrQuestion = "Chính sách Bảo vệ Dữ liệu Cá nhân (Phiên bản v1.0)",
                ApprovedBodyOrAnswer = PrivacyPolicyV1Body,
                VersionTag = "v1.0",
                SortOrder = 10,
                IsPublished = true,
                IsCurrentVersion = true,
                ApprovedByUserId = null,
                ApprovedAtUtc = SeedApprovedAtUtc,
                UpdatedAtUtc = SeedApprovedAtUtc
            },
            new PolicyFaqEntry
            {
                Id = MarketingConsentTermsV1Id,
                EntryCode = "MARKETING_CONSENT_TERMS",
                ContentType = "PRIVACY_POLICY",
                Category = "PRIVACY",
                TitleOrQuestion = "Điều khoản Đồng ý Nhận Thông tin Khuyến mãi & Tiếp thị (Phiên bản v1.0)",
                ApprovedBodyOrAnswer = MarketingConsentTermsV1Body,
                VersionTag = "v1.0",
                SortOrder = 20,
                IsPublished = true,
                IsCurrentVersion = true,
                ApprovedByUserId = null,
                ApprovedAtUtc = SeedApprovedAtUtc,
                UpdatedAtUtc = SeedApprovedAtUtc
            });
    }
}
