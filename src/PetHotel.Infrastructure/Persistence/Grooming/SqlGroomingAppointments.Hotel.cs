using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Grooming;

public sealed partial class SqlGroomingAppointments
{
    private async Task<bool> HotelWindow(GroomingAppointment row, DateTime start, DateTime end, bool atIntake, CancellationToken ct)
    {
        var linked = await (from addon in db.BookingAddonItems
            join item in db.BookingPetItems on addon.BookingPetItemId equals item.Id
            join booking in db.Bookings on item.BookingId equals booking.Id
            where addon.Id == row.BookingAddonItemId && addon.FulfillmentStatus == "SCHEDULED"
            select new { booking.BookingStatus, item.StayItemStatus, booking.CheckInDate, booking.CheckOutDate,
                booking.PlannedDropOffTime, booking.PlannedPickUpTime, booking.ActualCheckInAtUtc,
                booking.TimedDepartureLocal }).SingleOrDefaultAsync(ct);
        if (linked is null) return false;
        if (atIntake && (linked.BookingStatus != "CHECKED_IN" || linked.StayItemStatus != "CHECKED_IN")) return false;
        if (linked.BookingStatus is not ("CONFIRMED" or "CHECKED_IN") || linked.StayItemStatus == "CANCELLED") return false;
        var first = linked.ActualCheckInAtUtc ?? GroomingRules.Utc(linked.CheckInDate.ToDateTime(linked.PlannedDropOffTime ?? new(14, 0)));
        var last = GroomingRules.Utc(linked.TimedDepartureLocal ??
            linked.CheckOutDate.ToDateTime(linked.PlannedPickUpTime ?? new(12, 0)));
        return first <= start && end <= last;
    }

    private async Task<GroomingResult> SettleHotel(GroomingActor actor, GroomingAppointment row, bool performed,
        string note, CancellationToken ct)
    {
        var linked = await (from addon in db.BookingAddonItems
            join item in db.BookingPetItems on addon.BookingPetItemId equals item.Id
            join booking in db.Bookings on item.BookingId equals booking.Id
            where addon.Id == row.BookingAddonItemId select new { Addon = addon, Item = item, Booking = booking }).SingleOrDefaultAsync(ct);
        if (linked is null) return GroomingResult.Missing();
        if (!performed && linked.Addon.FulfillmentStatus == "CANCELLED" ||
            performed && linked.Addon.FulfillmentStatus == "COMPLETED") return GroomingResult.Saved();
        if (linked.Item.StayItemStatus != "CHECKED_IN")
            return GroomingResult.Conflict("Hãy điều chỉnh hoặc hủy dịch vụ theo quy trình kỳ lưu trú trước.");
        var result = await hotelChanges.FulfillGrooming(new PaymentActor(actor.UserId, actor.Role),
            linked.Booking, linked.Addon.Id, performed ? "COMPLETED" : "CANCELLED", note, ct);
        return new(result.Status, result.Message, row.Id);
    }

    public Task<GroomingResult> AttachHotel(GroomingActor actor, Guid addonId, string coat, Guid staffId,
        DateTime localStart, CancellationToken ct) => catalog.Write(async () =>
    {
        if (actor.Role != "ADMIN") return GroomingResult.Missing();
        if (coat is not ("LONG" or "SHORT") || localStart.Year is < 2000 or > 2100)
            return GroomingResult.Invalid("Chọn loại lông, giờ hẹn và groomer.");
        var source = await (from a in db.BookingAddonItems
            join i in db.BookingPetItems on a.BookingPetItemId equals i.Id
            join p in db.Pets on i.PetId equals p.Id
            join owner in db.CustomerProfiles on i.CustomerId equals owner.Id
            where a.Id == addonId && a.Quantity == 1 && a.FulfillmentStatus == "SCHEDULED"
            select new { Row = a, Item = i, Pet = p, Owner = owner.UserId }).SingleOrDefaultAsync(ct);
        if (source is null) return GroomingResult.Missing();
        if (await Rows.AnyAsync(a => a.BookingAddonItemId == addonId, ct))
            return GroomingResult.Conflict("Dòng dịch vụ này đã có lịch Grooming.");
        var offer = (await catalog.PublicOffers(ct)).SingleOrDefault(o => o.HotelAddonServiceId == source.Row.AddonServiceId);
        var rate = offer?.Rates.SingleOrDefault(r => GroomingRules.Fits(r, source.Item.PetSpeciesSnapshot, coat, source.Item.PetWeightKgSnapshot));
        if (offer is null || rate is null) return GroomingResult.Invalid("Cần liên kết dịch vụ Hotel với gói Grooming và thời lượng phù hợp.");
        var line = GroomingRules.Snapshot(offer, rate);
        line.Price = source.Row.LineTotalAmount;
        var mutation = $"ADDON:{addonId:N}";
        line.PriceSnapshot = await db.BookingChargeLines.AsNoTracking().Where(l => l.PricingMutationKey == mutation && l.IsActive)
            .Select(l => l.PriceSnapshot).SingleOrDefaultAsync(ct);
        var quote = new GroomingQuote(new(source.Pet.Id, source.Pet.Name, source.Item.PetSpeciesSnapshot,
            source.Item.PetWeightKgSnapshot), [line]);
        var row = NewAppointment(quote, source.Item.CustomerId, Guid.NewGuid(), coat, localStart);
        row.BookingAddonItemId = addonId;
        row.BookingPetItemId = source.Item.Id;
        var slots = await Slots(DateOnly.FromDateTime(localStart), row.PetId, quote.Lines, null, ct);
        if (!slots.Any(s => s.LocalStart == localStart && s.Staff.Any(x => x.UserId == staffId)) ||
            !await HotelWindow(row, row.StartsAtUtc, row.ReservedUntilUtc, false, ct))
            return GroomingResult.Conflict("Khung giờ không còn trống hoặc nằm ngoài kỳ lưu trú.");
        row.StaffUserId = staffId;
        row.Status = GroomingStatus.Confirmed;
        row.ConfirmedAtUtc = Now;
        source.Row.ScheduledForDate = DateOnly.FromDateTime(localStart);
        Rows.Add(row);
        await Record(row, actor.UserId, GroomingEventKind.Confirmed, "MyPet đã xếp lịch Grooming trong kỳ lưu trú.", ct, notify: true);
        return GroomingResult.Saved(row.Id);
    }, ct);

    public async Task<GroomingHotelOption[]> HotelOptions(Guid? bookingId, CancellationToken ct) => await (
        from addon in db.BookingAddonItems.AsNoTracking()
        join offer in db.Set<GroomingService>().AsNoTracking() on (Guid?)addon.AddonServiceId equals offer.HotelAddonServiceId
        join item in db.BookingPetItems.AsNoTracking() on addon.BookingPetItemId equals item.Id
        join p in db.Pets.AsNoTracking() on item.PetId equals p.Id
        join b in db.Bookings.AsNoTracking() on item.BookingId equals b.Id
        where b.Id == bookingId && (b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN") &&
           addon.Quantity == 1 && addon.FulfillmentStatus == "SCHEDULED" && offer.IsActive &&
           !Rows.Any(a => a.BookingAddonItemId == addon.Id)
        orderby p.Name, offer.Name
        select new GroomingHotelOption(addon.Id, p.Name, addon.ServiceNameSnapshot, addon.LineTotalAmount)).ToArrayAsync(ct);
}
