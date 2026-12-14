using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

internal sealed class RecognizedService
{
    public Guid Id { get; init; }
    public Guid EntryId { get; init; }
    public bool IsAdjustment { get; init; }
    public Guid CustomerId { get; init; }
    public string Code { get; init; } = "";
    public DateTime DateUtc { get; init; }
    public decimal Net { get; init; }
    public decimal Discount { get; init; }
    public decimal Addons { get; init; }
    public CostService Service { get; init; }
}

internal static class RecognizedServices
{
    internal static IQueryable<RecognizedService> Hotel(AppDbContext db, DateTime from, DateTime to, Guid? customer = null) =>
        db.Bookings.AsNoTracking().Where(b => b.BookingStatus == "CHECKED_OUT" &&
            b.ActualCheckOutAtUtc >= from && b.ActualCheckOutAtUtc < to && (customer == null || b.CustomerId == customer))
            .Select(b => new RecognizedService
            {
                Id = b.Id, EntryId = b.Id, IsAdjustment = false, CustomerId = b.CustomerId, Code = b.BookingCode, DateUtc = b.ActualCheckOutAtUtc!.Value,
                Net = b.FinalTotalAmount, Discount = b.DiscountAmount, Addons = b.SubtotalAddonAmount, Service = CostService.Stay
            });

    internal static IQueryable<RecognizedService> Spa(AppDbContext db, DateTime first, DateTime last, Guid? customer = null)
    {
        var spa = db.Set<GroomingAppointment>().AsNoTracking().Where(a => a.BookingAddonItemId == null &&
            (a.Status == GroomingStatus.Completed || a.Status == GroomingStatus.Interrupted) &&
            a.HandedOverAtUtc != null && (customer == null || a.CustomerId == customer));
        var completed = from a in spa
                        where a.HandedOverAtUtc >= first && a.HandedOverAtUtc < last
                        let discount = a.Adjustments.Where(x => x.RecordedAtUtc <= a.HandedOverAtUtc)
                            .Sum(x => (decimal?)x.Reduction) ?? 0
                        select new RecognizedService
                        {
                            Id = a.Id, EntryId = a.Id, IsAdjustment = false, CustomerId = a.CustomerId, Code = "",
                            DateUtc = a.HandedOverAtUtc!.Value, Net = (a.FinalAmount ?? 0) - discount,
                            Discount = discount, Addons = 0, Service = CostService.Spa
                        };
        var lateAdjustments = from a in spa
                              from adjustment in a.Adjustments
                              where adjustment.RecordedAtUtc > a.HandedOverAtUtc &&
                                    adjustment.RecordedAtUtc >= first && adjustment.RecordedAtUtc < last
                              select new RecognizedService
                              {
                                  Id = a.Id, EntryId = adjustment.Id, IsAdjustment = true, CustomerId = a.CustomerId, Code = "",
                                  DateUtc = adjustment.RecordedAtUtc, Net = -adjustment.Reduction,
                                  Discount = adjustment.Reduction, Addons = 0, Service = CostService.Spa
                              };
        return completed.Concat(lateAdjustments);
    }
}
