using Microsoft.AspNetCore.WebUtilities;
using PetHotel.Infrastructure.Application.Payments;

namespace PetHotel.Web.Models.Payments;

public static class FinanceDisplay
{
    public const string Root = "/Admin/Finance";
    public static string Link(FinanceFilter f, string? work, int page = 1)
    {
        var query = new Dictionary<string, string?>();
        if (f.Search is not null) query["search"] = f.Search;
        if (f.Service is not null) query["service"] = f.Service;
        if (f.Method is not null) query["method"] = f.Method;
        if (f.From is { } from) query["from"] = from.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (f.To is { } to) query["to"] = to.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        if (work is not null) query["work"] = work;
        if (page > 1) query["page"] = page.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return QueryHelpers.AddQueryString(Root, query);
    }
    public static string Service(string s) => s == "stay" ? "Lưu trú" : "Spa";
    public static string Method(string s) => s switch { "cash" => "Tiền mặt", "transfer" => "Chuyển khoản", _ => "Trực tuyến" };
    public static string Status(FinanceRow row) => row.Status switch
    {
        "SUCCEEDED" => row.IsRefund ? "Đã hoàn" : "Đã xác nhận",
        "PENDING_REVIEW" => "Chờ đối soát",
        "PENDING_PROVIDER" or "INITIATED" => "Chờ xác nhận",
        "DISCREPANCY" => "Cần kiểm tra",
        "NEEDS_REVIEW" => "Cần đối soát khoản hoàn",
        "PENDING_APPROVAL" => "Chờ duyệt hoàn",
        "APPROVED_PROCESSING" or "PROCESSING" => "Đang hoàn",
        "FAILED" => "Thất bại",
        "CANCELLED" => "Đã hủy",
        "EXPIRED" => "Hết hạn",
        "REJECTED" => "Từ chối",
        "RESOLVED" => "Đã xử lý khoản lệch",
        _ => "Chưa xác định"
    };
    public static string Detail(FinanceRow row) => row.OnlinePaymentId is Guid online
        ? $"/Admin/OnlinePayments/{online:D}"
        : row.Service == "stay" ? $"/Admin/Bookings/{row.OrderId:D}#booking-payment"
        : $"/Admin/Grooming/{row.OrderId:D}#grooming-payment";
}
