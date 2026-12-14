using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Pets;

namespace PetHotel.Infrastructure.Persistence.Pets;

public sealed class SqlStayWorkQueue(AppDbContext db, TimeProvider clock)
{
    public async Task<WorkQueuePage> Search(Guid user, string role, string? keyword, string? filter, int page, CancellationToken ct)
    {
        const int size = 20;
        keyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
        var today = PetRules.BusinessDay(clock.GetUtcNow());
        var tomorrow = today.AddDays(1);
        var midnight = new DateTimeOffset(today.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).UtcDateTime;
        var incidents = db.HealthIncidents.AsNoTracking();
        var scope = from booking in db.Bookings.AsNoTracking()
            join item in db.BookingPetItems.AsNoTracking() on booking.Id equals item.BookingId
            join pet in db.Pets.AsNoTracking() on item.PetId equals pet.Id
            join visit in db.StayRecords.AsNoTracking() on item.Id equals visit.BookingPetItemId into visits
            from visit in visits.DefaultIfEmpty()
            where booking.CustomerId == item.CustomerId && pet.CustomerId == item.CustomerId &&
                (role == "ADMIN" || role == "STAFF" && booking.ResponsibleStaffUserId == user &&
                    db.StaffProfiles.Any(s => s.UserId == user && s.IsActiveDuty)) &&
                (booking.BookingStatus == "CONFIRMED" || booking.BookingStatus == "CHECKED_IN" || booking.BookingStatus == "CHECKED_OUT") &&
                (item.StayItemStatus == "ALLOCATED" || item.StayItemStatus == "CHECKED_IN" || item.StayItemStatus == "CHECKED_OUT")
            select new { Booking = booking, Item = item, Pet = pet, StayId = visit == null ? (Guid?)null : visit.Id };
        if (keyword is not null)
        {
            var name = keyword.Replace('đ', 'd').Replace('Đ', 'D');
            scope = scope.Where(x => EF.Functions.Collate(x.Booking.BookingCode, "Latin1_General_100_CI_AI").Contains(keyword) ||
                EF.Functions.Collate(x.Pet.Name.Replace("đ", "d").Replace("Đ", "D"), "Latin1_General_100_CI_AI").Contains(name) ||
                x.StayId != null && incidents.Any(i => i.StayRecordId == x.StayId &&
                    EF.Functions.Collate(i.IncidentCode, "Latin1_General_100_CI_AI").Contains(keyword)));
        }
        var open = incidents.Where(i => i.IncidentStatus != "RESOLVED" && i.IncidentStatus != "CLOSED");
        var rows = scope.Select(x => new
        {
            x.Booking, x.Item, x.Pet,
            OpenIncident = x.StayId != null && open.Any(i => i.StayRecordId == x.StayId),
            Urgent = x.StayId != null && open.Any(i => i.StayRecordId == x.StayId &&
                (i.Severity == "URGENT" || i.Severity == "CRITICAL_EMERGENCY")),
            NoCare = x.Item.StayItemStatus == "CHECKED_IN" && x.StayId != null &&
                !db.CareLogs.Any(c => c.StayRecordId == x.StayId && c.PerformedAtUtc >= midnight),
            Arrival = x.Item.StayItemStatus == "ALLOCATED" && x.Booking.CheckInDate <= tomorrow,
            Departure = x.Item.StayItemStatus == "CHECKED_IN" && x.Booking.CheckOutDate <= tomorrow
        });
        rows = filter switch
        {
            "urgent" => rows.Where(x => x.Urgent),
            "incident" => rows.Where(x => x.OpenIncident),
            "care" => rows.Where(x => x.NoCare),
            "arrival" => rows.Where(x => x.Arrival),
            "departure" => rows.Where(x => x.Departure),
            _ when keyword is null => rows.Where(x => x.Item.StayItemStatus != "CHECKED_OUT" || x.OpenIncident),
            _ => rows
        };
        var total = await rows.CountAsync(ct);
        var pages = Math.Max(1, (total - 1) / size + 1);
        page = Math.Clamp(page, 1, pages);
        var items = await rows.OrderByDescending(x => x.Urgent).ThenByDescending(x => x.OpenIncident)
            .ThenByDescending(x => x.Arrival || x.Departure).ThenByDescending(x => x.NoCare)
            .ThenBy(x => x.Item.StayItemStatus == "CHECKED_IN" ? x.Booking.CheckOutDate : x.Booking.CheckInDate)
            .ThenBy(x => x.Item.Id).Skip((page - 1) * size).Take(size)
            .Select(x => new WorkQueueItem(x.Booking.Id, x.Item.Id, x.Booking.BookingCode, x.Pet.Name,
                x.Booking.CheckInDate, x.Booking.CheckOutDate, x.Item.StayItemStatus,
                x.Urgent, x.OpenIncident, x.NoCare, x.Arrival || x.Departure)).ToArrayAsync(ct);
        return new(keyword, filter, page, pages, total, items);
    }
}
