using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Configurations;

public sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public static readonly Guid CustomerRoleId = new("11111111-1111-4111-8111-000000000001");
    public static readonly Guid StaffRoleId = new("11111111-1111-4111-8111-000000000002");
    public static readonly Guid AdminRoleId = new("11111111-1111-4111-8111-000000000003");

    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.ToTable("AspNetRoles", "dbo", t =>
        {
            t.HasCheckConstraint(
                "CK_AspNetRoles_SystemCatalog",
                "[NormalizedName] IN (N'CUSTOMER', N'STAFF', N'ADMIN') AND [IsSystemRole] = 1");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedName).HasMaxLength(256).IsRequired();
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken().IsRequired(false);
        builder.Property(x => x.Description).HasMaxLength(250).IsRequired(false);
        builder.Property(x => x.IsSystemRole).IsRequired().HasDefaultValue(true);

        builder.HasIndex(x => x.NormalizedName)
            .HasDatabaseName("UX_AspNetRoles_NormalizedName")
            .IsUnique()
            .HasFilter(null);

        builder.HasData(
            new ApplicationRole
            {
                Id = CustomerRoleId,
                Name = "CUSTOMER",
                NormalizedName = "CUSTOMER",
                ConcurrencyStamp = "11111111-1111-4111-9111-000000000001",
                Description = "Khách hàng đặt phòng, quản lý hồ sơ thú cưng và theo dõi lưu trú thuộc quyền sở hữu cá nhân.",
                IsSystemRole = true
            },
            new ApplicationRole
            {
                Id = StaffRoleId,
                Name = "STAFF",
                NormalizedName = "STAFF",
                ConcurrencyStamp = "11111111-1111-4111-9111-000000000002",
                Description = "Nhân viên vận hành quầy, duyệt phân phòng, check-in/out, ghi nhật ký chăm sóc và xử lý hỗ trợ hàng ngày.",
                IsSystemRole = true
            },
            new ApplicationRole
            {
                Id = AdminRoleId,
                Name = "ADMIN",
                NormalizedName = "ADMIN",
                ConcurrencyStamp = "11111111-1111-4111-9111-000000000003",
                Description = "Quản trị viên hệ thống, quản lý nhân sự/RBAC, cấu hình danh mục phòng/giá/khuyến mãi, hoàn tiền/đối soát và tra cứu kiểm toán.",
                IsSystemRole = true
            });
    }
}
