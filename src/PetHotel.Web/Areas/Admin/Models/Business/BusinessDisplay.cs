using System.Globalization;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Web.Areas.Admin.Models.Business;

public static class BusinessDisplay
{
    public static string Date(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string LocalDate(DateTime utc) => utc.AddHours(7).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    public static string PriceGroup(PriceService group) => group switch
    {
        PriceService.Stay => "Lưu trú", PriceService.Spa => "Spa & Grooming",
        PriceService.Addon => "Dịch vụ bổ sung", _ => "Tất cả dịch vụ"
    };
    public static string Status(BusinessPriceProgram row, DateOnly today) => row.StoppedAtUtc.HasValue ? "Đã ngừng áp dụng"
        : row.PublishedAtUtc is null ? "Bản nháp" : row.To < today ? "Hết hiệu lực"
        : row.From > today ? "Chờ áp dụng" : "Đang áp dụng";
    public static string Adjustment(PriceAdjustment adjustment) => adjustment switch
    {
        PriceAdjustment.Percent => "Điều chỉnh theo tỷ lệ (%)", PriceAdjustment.Amount => "Điều chỉnh theo số tiền (₫)",
        _ => "Ấn định đơn giá (₫)"
    };
    public static string Category(CostCategory category) => category switch
    {
        CostCategory.Staffing => "Nhân sự", CostCategory.StaySupplies => "Vật tư lưu trú",
        CostCategory.SpaSupplies => "Vật tư Spa", CostCategory.Rent => "Mặt bằng",
        CostCategory.Utilities => "Tiện ích", CostCategory.Maintenance => "Bảo trì", CostCategory.Marketing => "Tiếp thị",
        CostCategory.TransactionFees => "Phí giao dịch", _ => "Chi phí khác"
    };
    public static string Behavior(CostBehavior behavior) => behavior == CostBehavior.Variable ? "Biến đổi" : "Cố định";
    public static string CostGroup(CostService service) => service switch
    {
        CostService.Stay => "Lưu trú", CostService.Spa => "Spa & Grooming", _ => "Dùng chung"
    };
    public static string Driver(CostDriver driver) => driver switch
    {
        CostDriver.Revenue => "Doanh thu thuần", CostDriver.Services => "Lượt đã hoàn thành",
        CostDriver.ServiceMinutes => "Thời lượng phục vụ", CostDriver.StaffMinutes => "Giờ công đã ghi nhận", _ => "Ghi trực tiếp"
    };
    public static string Audience(PromotionAudience audience) => audience switch
    {
        PromotionAudience.FirstStay => "Khách lưu trú lần đầu", PromotionAudience.Returning => "Khách đã lưu trú",
        _ => "Tất cả khách hàng"
    };
}
