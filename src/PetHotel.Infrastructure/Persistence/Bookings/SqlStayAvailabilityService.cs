using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Persistence.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Application.PublicInformation;

namespace PetHotel.Infrastructure.Persistence.Bookings;

/// <summary>Read-only, deliberately conservative availability and server-authoritative room quotes.</summary>
public sealed partial class SqlStayAvailabilityService(AppDbContext db, TimeProvider clock, IPublicInformationReader? publicInfo = null)
{
    private DateTime LocalNow => TimedStay.LocalNow(clock);
    private DateOnly Today => DateOnly.FromDateTime(LocalNow);

    public bool Dates(DateOnly from, DateOnly to) =>
        from >= Today && to > from && to.DayNumber - from.DayNumber <= 60 &&
        from.DayNumber - Today.DayNumber <= 365;

    public bool ValidPeriod(DateOnly from, DateOnly to, TimedStay? timing) => timing is null
        ? Dates(from, to)
        : from == timing.ArrivalDate && to == timing.InventoryEnd &&
            from.DayNumber - Today.DayNumber is >= 0 and <= 365 && timing.Start >= LocalNow &&
            timing.End > timing.Start && timing.End - timing.Start <= TimeSpan.FromDays(60);

    public Task<RoomType?> PublishedRoomType(Guid id, CancellationToken ct) =>
        db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(type => type.Id == id && type.IsActive && type.IsPublished, ct);

    public async Task<IReadOnlyList<Room>> VacantRooms(RoomType type, DateOnly from, DateOnly to, int count, CancellationToken ct,
        Guid? replacingBooking = null, TimedStay? timing = null)
    {
        if (!ValidPeriod(from, to, timing) || count < 1 || count > type.MaxSlotsPerRoom) return [];
        var candidates = await db.Rooms.AsNoTracking().Where(r =>
            r.RoomTypeId == type.Id && r.IsActive &&
            (r.OperationalStatus == "AVAILABLE" || from > Today && r.OperationalStatus == "CLEANING") &&
            r.SlotCapacity >= count).OrderBy(r => r.RoomCode).ToArrayAsync(ct);
        var ids = candidates.Select(x => x.Id).ToArray();
        if (ids.Length == 0) return [];
        var blocked = await db.RoomMaintenanceBlocks.AsNoTracking().Where(b =>
            ids.Contains(b.RoomId) && (b.Status == "SCHEDULED" || b.Status == "IN_PROGRESS") &&
            b.StartDate < to && from < b.EndDate).Select(x => x.RoomId).Distinct().ToArrayAsync(ct);
        var ownAllocations = db.RoomAllocations.Where(a => a.AllocationStatus == "ACTIVE" &&
            db.BookingPetItems.Any(i => i.Id == a.BookingPetItemId && i.BookingId == replacingBooking)).Select(a => a.Id);
        var owned = await db.RoomNightOwnerships.AsNoTracking().Where(n =>
            ids.Contains(n.RoomId) && n.StayDate >= from && n.StayDate < to &&
            (replacingBooking == null || !db.RoomAllocationNights.Any(a => a.RoomId == n.RoomId &&
                a.StayDate == n.StayDate && ownAllocations.Contains(a.RoomAllocationId))))
            .Select(n => n.RoomId).Distinct().ToArrayAsync(ct);
        var allocated = await db.RoomAllocationNights.AsNoTracking().Where(n =>
            ids.Contains(n.RoomId) && n.StayDate >= from && n.StayDate < to &&
            (replacingBooking == null || !ownAllocations.Contains(n.RoomAllocationId)))
            .Select(n => n.RoomId).Distinct().ToArrayAsync(ct);
        var localNow = LocalNow;
        var unreconciled = from <= Today && Today < to
            ? await db.StayRecords.AsNoTracking().Where(s => ids.Contains(s.AssignedRoomId) &&
                s.CheckedOutAtUtc == null && (s.StayStatus == "CHECKED_IN" || s.StayStatus == "INTERRUPTED_MEDICAL") &&
                !db.RoomAllocationNights.Any(n => n.RoomId == s.AssignedRoomId && n.StayDate == Today &&
                    db.RoomAllocations.Any(allocation => allocation.Id == n.RoomAllocationId &&
                        allocation.BookingPetItemId == s.BookingPetItemId)) &&
                !db.BookingPetItems.Any(item => item.Id == s.BookingPetItemId &&
                    db.Bookings.Any(booking => booking.Id == item.BookingId && booking.TimedDepartureLocal > localNow)))
                .Select(s => s.AssignedRoomId).Distinct().ToArrayAsync(ct)
            : [];
        var timedConflicts = await TimedRoomConflicts(ids, from, to, timing, replacingBooking, ct);
        return candidates.Where(x => !blocked.Contains(x.Id) && !owned.Contains(x.Id) &&
            !allocated.Contains(x.Id) && !unreconciled.Contains(x.Id) && !timedConflicts.Contains(x.Id)).ToArray();
    }

    private async Task<HashSet<Guid>> TimedRoomConflicts(Guid[] rooms, DateOnly arrival, DateOnly departure, TimedStay? timing,
        Guid? replacingBooking, CancellationToken ct)
    {
        var relevant = await (from allocation in db.RoomAllocations.AsNoTracking()
            join item in db.BookingPetItems on allocation.BookingPetItemId equals item.Id
            join booking in db.Bookings on item.BookingId equals booking.Id
            where rooms.Contains(allocation.RoomId) && booking.Id != replacingBooking &&
                allocation.AllocationStatus == "ACTIVE" && allocation.AllocatedFromDate <= departure &&
                allocation.EffectiveToDate >= arrival && (booking.TimedDepartureLocal != null || timing != null)
            select new { allocation.RoomId, Booking = booking }).Distinct().ToArrayAsync(ct);
        if (relevant.Length == 0) return [];
        var stay = timing ?? new(arrival.ToDateTime(TimeOnly.MinValue),
            departure.ToDateTime((publicInfo is null ? null : (await publicInfo.Read(ct)).Hotel?.CheckOut) ?? TimeOnly.MaxValue));
        return relevant.Where(row =>
        {
            if (TimedStay.FromBooking(row.Booking) is { } other) return stay.Overlaps(other.Start, other.End);
            var end = row.Booking.CheckOutDate.ToDateTime(row.Booking.PlannedPickUpTime ?? TimeOnly.MaxValue);
            return stay.Overlaps(row.Booking.CheckInDate.ToDateTime(TimeOnly.MinValue), end);
        }).Select(row => row.RoomId).ToHashSet();
    }

    public async Task<(RoomPricingTier? Tier, decimal Rate)> Price(
        RoomType type, decimal weight, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var tiers = await db.RoomPricingTiers.AsNoTracking().Where(p => p.IsActive &&
            p.RoomTypeId == type.Id && p.MinWeightKg <= weight && weight < p.MaxWeightKg &&
            p.EffectiveFrom <= from && (p.EffectiveTo == null || p.EffectiveTo >= from))
            .Take(2).ToArrayAsync(ct);
        return tiers.Length != 1 ? (null, 0m) : (tiers[0], tiers[0].PricePerNightVnd);
    }

    private static AgreedUnitPrice? RoomPrice(RoomPricingTier tier, RoomType type, decimal weight, DateOnly day,
        TimeOnly? time, int minutes, int count, bool shared, IReadOnlyList<BusinessPriceProgram> programs) =>
        PricePrograms.Apply(tier.Id, StayPricing.Nightly(tier.PricePerNightVnd, tier.AdditionalPetPricePerNightVnd, shared),
            new(PriceService.Stay, type.Id, day, time, type.TargetSpecies, weight, minutes, count), programs);

    private async Task<TimeOnly?> PriceArrivalTime(TimedStay? timing, CancellationToken ct) =>
        timing?.DropOff ?? (publicInfo is null ? null : (await publicInfo.Read(ct)).Hotel?.CheckIn);

    private static decimal HourlyRoomPrice(RoomPricingTier tier, AgreedUnitPrice rate) =>
        tier.PricePerNightVnd == 0 ? TimedStay.HourlyRate(rate.Amount, null)
            : TimedStay.HourlyForPet(TimedStay.HourlyRate(tier.PricePerNightVnd, tier.PricePerHourVnd), tier.PricePerNightVnd, rate.Amount);


    public async Task<IReadOnlyList<StayOffer>> Search(StayQuery input, CancellationToken ct = default)
    {
        if (!ValidPeriod(input.From, input.To, input.Timing) || input.Species is not ("DOG" or "CAT") ||
            input.WeightKg is <= 0 or > 200 || input.PetCount is < 1 or > 10) return [];
        var types = await db.RoomTypes.AsNoTracking().Where(t => t.IsActive && t.IsPublished &&
            t.TargetSpecies == input.Species && t.MinWeightKg <= input.WeightKg &&
            t.MaxWeightKg >= input.WeightKg).OrderBy(t => t.DisplayOrder).ToArrayAsync(ct);
        var offers = new List<StayOffer>();
        var programs = await SqlActivePricePrograms.Read(db, PriceService.Stay, input.From, input.From, ct);
        var time = await PriceArrivalTime(input.Timing, ct);
        var days = input.To.DayNumber - input.From.DayNumber;
        var length = input.Timing?.Minutes ?? days * TimedStay.MinutesPerDay;
        foreach (var type in types)
        {
            if (type.MaxSlotsPerRoom < input.PetCount || type.MaxCombinedWeightKg is { } max &&
                input.WeightKg * input.PetCount > max) continue;
            var rooms = await VacantRooms(type, input.From, input.To, input.PetCount, ct, timing: input.Timing);
            if (rooms.Count == 0) continue;
            var (tier, _) = await Price(type, input.WeightKg, input.From, input.To, ct);
            if (tier is null) continue;
            var anchor = RoomPrice(tier, type, input.WeightKg, input.From, time, length, input.PetCount, false, programs);
            var shared = input.PetCount == 1 ? anchor : RoomPrice(tier, type, input.WeightKg, input.From, time, length, input.PetCount, true, programs);
            if (anchor is null || shared is null) continue;
            var total = input.Timing is { } timing
                ? timing.Price(anchor.Amount, HourlyRoomPrice(tier, anchor)) +
                    (input.PetCount - 1) * timing.Price(shared.Amount, HourlyRoomPrice(tier, shared))
                : days * (anchor.Amount + (input.PetCount - 1) * shared.Amount);
            offers.Add(new(type.Id, type.Name, type.TargetSpecies, type.MaxSlotsPerRoom, total, rooms.Count));
        }
        return offers;
    }

    internal IQueryable<Booking> Conflicts(IReadOnlyList<Guid> petIds, DateOnly start, DateOnly end,
        TimedStay? timing = null) =>
        OverlappingPetStays(ActivePetStays(petIds), start, end, timing).Select(stay => stay.Booking);

    public async Task<IReadOnlyDictionary<Guid, PetStayNotice>> PetStayNotices(Guid userId,
        IReadOnlyList<Guid> petIds, TimedStay timing, CancellationToken ct)
    {
        if (petIds.Count == 0) return new Dictionary<Guid, PetStayNotice>();
        var owned = ActivePetStays(petIds).Where(stay => db.CustomerProfiles.Any(customer =>
            customer.UserId == userId && customer.Id == stay.Booking.CustomerId));
        var overlaps = await OverlappingPetStays(owned, timing.ArrivalDate, timing.InventoryEnd, timing).ToArrayAsync(ct);
        var notices = overlaps.OrderByDescending(stay => stay.ItemStatus == "CHECKED_IN")
            .ThenBy(stay => stay.Booking.BookingStatus == "PENDING")
            .ThenBy(stay => stay.Booking.CheckInDate).ThenBy(stay => stay.Booking.Id)
            .GroupBy(stay => stay.PetId).ToDictionary(group => group.Key, group => Notice(group.First(), true));
        var remaining = petIds.Where(id => !notices.ContainsKey(id)).ToArray();
        if (remaining.Length == 0) return notices;

        var current = await owned.Where(stay => remaining.Contains(stay.PetId) &&
                stay.Booking.BookingStatus == "CHECKED_IN" && stay.ItemStatus == "CHECKED_IN")
            .OrderByDescending(stay => stay.Booking.CheckInDate).ThenBy(stay => stay.Booking.Id).ToArrayAsync(ct);
        foreach (var stay in current) notices.TryAdd(stay.PetId, Notice(stay, false));
        return notices;

        static PetStayNotice Notice(PetStayRow row, bool blocks)
        {
            var booking = row.Booking;
            var window = TimedStay.FromBooking(booking);
            var status = row.ItemStatus == "CHECKED_IN" ? "CHECKED_IN"
                : booking.BookingStatus == "PENDING" ? "PENDING" : "CONFIRMED";
            return new(booking.Id, booking.BookingCode, status, booking.CheckInDate,
                window?.DepartureDate ?? booking.CheckOutDate, window, blocks);
        }
    }

    private sealed class PetStayRow
    {
        public Guid PetId { get; init; }
        public required string ItemStatus { get; init; }
        public required Booking Booking { get; init; }
    }

    private IQueryable<PetStayRow> ActivePetStays(IReadOnlyList<Guid> petIds) =>
        from item in db.BookingPetItems.AsNoTracking()
        join booking in db.Bookings.AsNoTracking() on item.BookingId equals booking.Id
        where petIds.Contains(item.PetId) && item.StayItemStatus != "CANCELLED" &&
            (booking.BookingStatus == "PENDING" || booking.BookingStatus == "CONFIRMED" || booking.BookingStatus == "CHECKED_IN")
        select new PetStayRow { PetId = item.PetId, ItemStatus = item.StayItemStatus, Booking = booking };

    private IQueryable<PetStayRow> OverlappingPetStays(IQueryable<PetStayRow> stays, DateOnly start, DateOnly end,
        TimedStay? timing)
    {
        var today = Today;
        var now = LocalNow;
        var startAt = timing?.Start;
        var dropOff = timing?.DropOff;
        var departure = timing?.DepartureDate ?? end;
        var pickup = timing?.PickUp;
        return from stay in stays
            let booking = stay.Booking
            where (stay.ItemStatus == "CHECKED_IN" && start == today &&
                  (booking.CheckOutDate <= start || booking.TimedDepartureLocal <= now)) ||
                 (booking.CheckInDate < end && start < booking.CheckOutDate ||
                   booking.CheckInDate == end && booking.TimedDepartureLocal != null && timing == null ||
                   booking.CheckOutDate == start && booking.TimedDepartureLocal == null && timing != null &&
                       (booking.PlannedPickUpTime == null || dropOff < booking.PlannedPickUpTime)) &&
                  (booking.TimedDepartureLocal == null || timing == null ||
                   (booking.TimedDepartureLocal > startAt &&
                    (booking.CheckInDate < departure || booking.CheckInDate == departure && booking.PlannedDropOffTime < pickup)))
            select stay;
    }

    public async Task<StayQuoteResult> Quote(Guid userId, Guid roomTypeId, DateOnly from, DateOnly to,
        IReadOnlyList<Guid> petIds, CancellationToken ct = default, QuoteOptions? options = null, Guid? replacingBooking = null, TimedStay? timing = null)
    {
        if (!ValidPeriod(from, to, timing) || petIds is null || petIds.Count is < 1 or > 10 ||
            petIds.Contains(Guid.Empty) || petIds.Distinct().Count() != petIds.Count)
            return new(422, "Kiểm tra lại ngày nhận, ngày trả và danh sách thú cưng.");
        var customerId = await db.CustomerProfiles.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (customerId is null) return new(403, "Bạn chưa có hồ sơ khách hàng hợp lệ.");
        var pets = await db.Pets.AsNoTracking().Where(p => p.CustomerId == customerId &&
            petIds.Contains(p.Id) && p.IsActive).OrderBy(p => p.Id).ToArrayAsync(ct);
        if (pets.Length != petIds.Count) return new(403, "Chỉ có thể đặt phòng cho thú cưng đang hoạt động thuộc hồ sơ của bạn.");
        if (await Conflicts(petIds, from, to, timing).AnyAsync(x => x.Id != replacingBooking, ct))
            return new(409, "Lịch của bé vừa kiểm tra bị trùng. Xem kỳ lưu trú ở hồ sơ bên dưới hoặc chọn khung giờ khác.");
        var type = await PublishedRoomType(roomTypeId, ct);
        if (type is null || !StayPricing.Fits(type, pets))
            return new(422, "Các bé không phù hợp loài, cân nặng hoặc sức chứa của loại phòng.");
        if ((await VacantRooms(type, from, to, pets.Length, ct, replacingBooking, timing)).Count == 0)
            return new(409, "Lịch phòng đã kín hoặc có bảo trì; chọn ngày khác.");
        var programs = await SqlActivePricePrograms.Read(db, PriceService.Stay, from, from, ct);
        var arrivalTime = await PriceArrivalTime(timing, ct);
        var minutes = timing?.Minutes ?? (to.DayNumber - from.DayNumber) * TimedStay.MinutesPerDay;
        var lines = new List<StayQuoteLine>();
        for (var i = 0; i < pets.Length; i++)
        {
            var p = pets[i];
            var (tier, baseRate) = await Price(type, p.WeightKg, from, to, ct);
            if (tier is null) return new(422, "Chưa có biểu giá cho loại phòng và ngày bé đến.");
            var rate = RoomPrice(tier, type, p.WeightKg, from, arrivalTime, minutes, pets.Length, i > 0, programs);
            if (rate is null) return new(422, "MyPet cần kiểm tra chính sách giá cho kỳ lưu trú này.");
            lines.Add(new(p.Id, p.Name, p.Species, p.WeightKg, tier.Id, i == 0 ? rate.Amount : baseRate, rate.Amount, i > 0)
            {
                HourlyRate = HourlyRoomPrice(tier, rate), Rate = rate, ReferenceDaily = tier.PricePerNightVnd,
                ReferenceHourly = TimedStay.HourlyRate(tier.PricePerNightVnd, tier.PricePerHourVnd)
            });
        }
        var total = timing is null ? StayPricing.Total(lines, to.DayNumber - from.DayNumber)
            : lines.Sum(line => timing.Price(line.ChargedNightlyRate, line.HourlyRate));
        if (total < 0 || total > 1_000_000_000_000m) return new(422, "Tổng tiền không hợp lệ.");
        var hash = StayPricing.Fingerprint(customerId.Value, type.Id, from, to, lines, timing);
        return await PriceOptions(new(customerId.Value, type.Id, type.Name, from, to, lines, total, hash) { Timing = timing },
            options, replacingBooking, ct);
    }
}
