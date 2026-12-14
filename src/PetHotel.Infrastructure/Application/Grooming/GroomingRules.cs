using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Grooming;

public sealed record GroomingResult(int Status, string Message, Guid? Id = null)
{
    public bool Succeeded => Status is >= 200 and < 300;
    public static GroomingResult Saved(Guid? id = null) => new(200, "Đã lưu thay đổi.", id);
    public static GroomingResult Missing() => new(404, "Không tìm thấy lịch hẹn hoặc thông tin đã chọn.");
    public static GroomingResult Invalid(string text) => new(422, text);
    public static GroomingResult Conflict(string text) => new(409, text);
}

public sealed record GroomingActor(Guid UserId, string Role);
public sealed record GroomingPet(Guid Id, string Name, string Species, decimal WeightKg);
public sealed record GroomingStaff(Guid UserId, string Name);
public sealed record GroomingQuote(GroomingPet Pet, IReadOnlyList<GroomingLine> Lines)
{
    public decimal Price => Lines.Sum(x => x.Price);
    public int WorkMinutes => Lines.Sum(x => x.Minutes);
    public int ReservedMinutes => GroomingScheduling.ReservedMinutes(Lines);
}

public static class GroomingRules
{
    public const int SlotMinutes = 15;
    public const int ScheduleHorizonDays = 90;

    public static DateTime InVietnam(DateTime utc) => DateTime.SpecifyKind(utc.AddHours(7), DateTimeKind.Unspecified);
    public static DateTime Utc(DateTime vietnamTime) => DateTime.SpecifyKind(vietnamTime.AddHours(-7), DateTimeKind.Utc);
    public static bool Overlaps(DateTime start, DateTime end, DateTime otherStart, DateTime otherEnd) =>
        start < otherEnd && otherStart < end;

    public static bool HoldsTime(GroomingStatus status) => status is GroomingStatus.Confirmed or
        GroomingStatus.CheckedIn or GroomingStatus.InProgress or GroomingStatus.ReadyForPickup;

    public static bool Fits(GroomingRate rate, string species, string coat, decimal weight) =>
        rate.IsActive && rate.Species == species && rate.Coat == coat &&
        weight >= rate.FromKg && (rate.UnderKg is null || weight < rate.UnderKg);

    public static bool Weight(decimal kg) => kg is > 0 and <= 999.99m && kg == decimal.Round(kg, 2);
    public static bool Dong(decimal amount) => amount is >= 0 and <= 1_000_000_000m && amount == decimal.Truncate(amount);
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public static bool CanMove(GroomingStatus current, GroomingStatus next) => (current, next) switch
    {
        (GroomingStatus.Pending, GroomingStatus.Confirmed or GroomingStatus.Cancelled or GroomingStatus.Rejected) => true,
        (GroomingStatus.Confirmed, GroomingStatus.CheckedIn or GroomingStatus.Cancelled or GroomingStatus.NoShow) => true,
        (GroomingStatus.CheckedIn, GroomingStatus.InProgress or GroomingStatus.Interrupted) => true,
        (GroomingStatus.InProgress, GroomingStatus.ReadyForPickup or GroomingStatus.Interrupted) => true,
        (GroomingStatus.ReadyForPickup, GroomingStatus.Completed or GroomingStatus.Interrupted) => true,
        _ => false
    };

    public static GroomingLine Snapshot(GroomingService service, GroomingRate rate) => new()
    {
        Id = Guid.NewGuid(),
        ServiceId = service.Id,
        RateId = rate.Id,
        Name = service.Name,
        Components = string.Join(", ", service.Components.Select(x => x.Service.Name).Order()),
        IsPackage = service.IsPackage,
        Price = rate.Price,
        Minutes = rate.Minutes,
        BufferMinutes = rate.BufferMinutes,
        Status = GroomingLineStatus.Agreed
    };
}
