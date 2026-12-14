using System.Globalization;
using PetHotel.Infrastructure.Application.Bookings;

namespace PetHotel.Web.Models.Bookings;

public static class BookingDisplay
{
    public static string AddonUnit(string unit) => unit switch
    {
        "PER_BOOKING_PET" => "bé/kỳ", "PER_NIGHT" => "đêm", _ => "lần"
    };
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("vi-VN");

    public static string Money(decimal amount) => $"{amount.ToString("N0", Culture)} ₫";
    public static string Weight(decimal weight) => $"{weight.ToString("0.##", Culture)} kg";
    public static string Species(string species) => species switch { "DOG" => "Chó", "CAT" => "Mèo", _ => "Thú cưng" };
    public static string Date(DateOnly day) => day.ToString("dd/MM/yyyy", Culture);
    public static string InputDate(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Portrait(BookingPetPreview? pet, Guid bookingId, bool staff)
    {
        if (pet is null || pet.PhotoId is not { } photo) return string.Empty;
        return staff
            ? $"/Staff/Pets/{pet.Id}/Portrait/BOOKING/{bookingId}"
            : $"/Customer/Pets/{pet.Id}/Photos/{photo}?size=thumb";
    }

    public static string Status(string status) => status switch
    {
        "PENDING" => "Chờ xác nhận",
        "CONFIRMED" => "Đã xác nhận",
        "REJECTED" => "Không được duyệt",
        "CHECKED_IN" => "Đang lưu trú",
        "CHECKED_OUT" => "Đã trả bé",
        "CANCELLED" => "Đã hủy",
        "NO_SHOW" => "Bé không đến",
        _ => "Đang cập nhật"
    };

    public static string Tone(string status) => status switch
    {
        "PENDING" => "waiting",
        "CONFIRMED" or "CHECKED_IN" => "ready",
        "REJECTED" or "CANCELLED" or "NO_SHOW" => "muted",
        _ => "neutral"
    };

    public static string Payment(string status) => status switch
    {
        "UNPAID" => "Chưa thanh toán",
        "DEPOSIT_PENDING" => "Chờ đặt cọc",
        "DEPOSIT_PAID" => "Đã đặt cọc",
        "PARTIALLY_PAID" => "Đã thanh toán một phần",
        "PAID_IN_FULL" => "Đã thanh toán",
        "REFUND_PENDING" => "Chờ hoàn tiền",
        "PARTIALLY_REFUNDED" => "Đã hoàn một phần",
        "REFUNDED" => "Đã hoàn tiền",
        _ => "Đang cập nhật"
    };
}
