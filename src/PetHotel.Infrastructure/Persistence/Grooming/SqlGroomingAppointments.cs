using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Persistence.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Bookings;

namespace PetHotel.Infrastructure.Persistence.Grooming;

public sealed partial class SqlGroomingAppointments(
    AppDbContext db, SqlGroomingCatalog catalog, SqlBookingChanges hotelChanges, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateOnly Today => DateOnly.FromDateTime(GroomingRules.InVietnam(Now));
    private DbSet<GroomingAppointment> Rows => db.Set<GroomingAppointment>();

    private IQueryable<GroomingAppointment> Visible(GroomingActor actor)
    {
        var activeStaff = catalog.ActiveStaff();
        return actor.Role switch
        {
            "CUSTOMER" => Rows.Where(a => db.CustomerProfiles.Any(c => c.Id == a.CustomerId && c.UserId == actor.UserId)),
            "STAFF" => Rows.Where(a => a.StaffUserId == actor.UserId && activeStaff.Any(user => user.Id == actor.UserId)),
            "ADMIN" => Rows,
            _ => Rows.Where(_ => false)
        };
    }

    public Task<GroomingPet[]> OwnPets(Guid userId, CancellationToken ct) =>
        (from p in db.Pets.AsNoTracking()
         join owner in db.CustomerProfiles.AsNoTracking() on p.CustomerId equals owner.Id
         where p.IsActive && owner.UserId == userId
         orderby p.Name
         select new GroomingPet(p.Id, p.Name, p.Species, p.WeightKg)).ToArrayAsync(ct);

    public async Task<GroomingQuote?> Quote(Guid userId, Guid petId, string coat, Guid[] services, CancellationToken ct,
        DateOnly? serviceDate = null, TimeOnly? serviceTime = null)
    {
        if (coat is not ("SHORT" or "LONG") || services.Length is < 1 or > 6 || services.Distinct().Count() != services.Length)
            return null;

        var pet = await (from p in db.Pets.AsNoTracking()
                         join owner in db.CustomerProfiles.AsNoTracking() on p.CustomerId equals owner.Id
                         where p.Id == petId && p.IsActive && owner.UserId == userId
                         select new GroomingPet(p.Id, p.Name, p.Species, p.WeightKg)).SingleOrDefaultAsync(ct);
        if (pet is null) return null;

        var offers = await catalog.Offers().Where(s => services.Contains(s.Id) && s.IsActive && s.Category.IsActive &&
            !s.Components.Any(c => !c.Service.IsActive ||
                !db.Set<GroomingCategory>().Any(k => k.Id == c.Service.CategoryId && k.IsActive))).ToArrayAsync(ct);
        if (offers.Length != services.Length || offers.Count(x => x.IsPackage) > 1 ||
            offers.SelectMany(x => x.Components).Any(c => services.Contains(c.ServiceId)))
            return null;

        var lines = new List<GroomingLine>();
        foreach (var offer in offers.OrderBy(x => x.Id))
        {
            var rate = offer.Rates.SingleOrDefault(x => GroomingRules.Fits(x, pet.Species, coat, pet.WeightKg));
            if (rate is null) return null;
            lines.Add(GroomingRules.Snapshot(offer, rate));
        }

        var quote = new GroomingQuote(pet, lines);
        if (quote.ReservedMinutes > 480) return null;
        var day = serviceDate ?? Today;
        return await PriceLines(lines, day, serviceTime, pet.Species, pet.WeightKg, quote.ReservedMinutes, ct) ? quote : null;
    }

    private async Task<bool> PriceLines(IReadOnlyList<GroomingLine> lines, DateOnly day, TimeOnly? serviceTime,
        string species, decimal weight, int minutes, CancellationToken ct)
    {
        var programs = await SqlActivePricePrograms.Read(db, PriceService.Spa, day, day, ct);
        var revisions = await SqlCatalogRateRevisions.Read(db, PriceService.Spa, lines.Select(l => l.RateId).ToArray(), day, day, ct);
        foreach (var line in lines)
        {
            var (version, amount) = SqlCatalogRateRevisions.Pick(revisions, line.RateId, day, line.Price);
            var price = PricePrograms.Apply(version, amount,
                new(PriceService.Spa, line.ServiceId, day, serviceTime, species, weight, minutes, 1), programs);
            if (price is null || price.Amount > 1_000_000_000m) return false;
            line.Price = price.Amount;
            line.PriceSnapshot = price.Snapshot();
        }
        return true;
    }

    public static string Fingerprint(GroomingQuote quote) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        quote.Pet.Id, quote.Pet.WeightKg, quote.Pet.Species,
        Lines = quote.Lines.Select(x => new { x.ServiceId, x.RateId, x.Name, x.Components, x.Price, x.PriceSnapshot, x.Minutes, x.BufferMinutes })
    })));

    public async Task<GroomingSlot[]> Slots(DateOnly date, Guid petId, IReadOnlyCollection<GroomingLine> lines,
        Guid? exceptId, CancellationToken ct)
    {
        if (date < Today || date.DayNumber - Today.DayNumber > GroomingRules.ScheduleHorizonDays || lines.Count == 0)
            return [];

        var duration = GroomingScheduling.ReservedMinutes(lines);
        var from = GroomingRules.Utc(date.ToDateTime(TimeOnly.MinValue));
        var until = from.AddDays(1);
        var required = lines.Select(x => x.ServiceId).Distinct().ToArray();
        var staff = await catalog.ActiveStaff().Where(user => db.Set<GroomingCapability>()
            .Count(capability => capability.StaffUserId == user.Id && required.Contains(capability.ServiceId)) == required.Length)
            .OrderBy(user => user.FullName).Select(user => new GroomingStaff(user.Id, user.FullName)).ToArrayAsync(ct);
        var ids = staff.Select(s => s.UserId).ToArray();
        var shifts = await db.Set<GroomingShift>().AsNoTracking().Where(s =>
            ids.Contains(s.StaffUserId) && s.StartsAtUtc < until && from < s.EndsAtUtc).ToArrayAsync(ct);
        var now = Now;
        var busy = await Reservations(from, until, petId, ids, exceptId, now, ct);
        return GroomingScheduling.FindSlots(from, until, now, duration, petId, staff, shifts, busy);
    }

    private Task<GroomingReservation[]> Reservations(DateTime from, DateTime until, Guid petId, Guid[] staffIds,
        Guid? exceptId, DateTime now, CancellationToken ct) => Rows.AsNoTracking().Where(a => a.Id != exceptId &&
            (a.PetId == petId || a.StaffUserId != null && staffIds.Contains(a.StaffUserId.Value)) &&
            (a.Status == GroomingStatus.Confirmed && a.StartsAtUtc < until && a.ReservedUntilUtc > from ||
             a.PetId == petId && a.CheckedInAtUtc < until && a.HandedOverAtUtc == null ||
             (a.Status == GroomingStatus.CheckedIn || a.Status == GroomingStatus.InProgress) && a.StartsAtUtc < until &&
                (a.ReservedUntilUtc > from || a.ReservedUntilUtc <= now)))
        .Select(a => new GroomingReservation(a.PetId, a.StaffUserId, a.StartsAtUtc, a.ReservedUntilUtc,
            a.CheckedInAtUtc, a.HandedOverAtUtc, a.Status)).ToArrayAsync(ct);

    public async Task<GroomingSchedule> List(GroomingActor actor, DateOnly? date, int page, CancellationToken ct, bool transfers = false)
    {
        var query = Visible(actor).AsNoTracking();
        var calendar = date is not null;
        var day = date ?? Today;
        var from = GroomingRules.Utc(day.ToDateTime(TimeOnly.MinValue));
        var to = from.AddDays(1);
        if (transfers)
            query = query.Where(a => actor.Role == "ADMIN" && a.BookingAddonItemId == null &&
                a.Payments.Any(p => p.Status == GroomingPaymentStatus.Pending));
        else if (calendar)
        {
            var includeOverdue = day == Today;
            query = query.Where(a => a.StartsAtUtc >= from && a.StartsAtUtc < to ||
                a.CheckedInAtUtc < from && a.HandedOverAtUtc == null && includeOverdue);
        }
        else if (actor.Role == "ADMIN")
            query = query.Where(a => a.Status == GroomingStatus.Pending || a.RequestedStartUtc != null);
        page = Math.Clamp(page, 1, 1000);
        var ordered = calendar || actor.Role == "ADMIN"
            ? query.OrderBy(a => a.StartsAtUtc) : query.OrderByDescending(a => a.StartsAtUtc);
        var rows = await ordered.ThenBy(a => a.Id).Skip((page - 1) * 25).Take(26).ToArrayAsync(ct);
        var shifts = calendar && actor.Role is "ADMIN" or "STAFF"
            ? await db.Set<GroomingShift>().AsNoTracking().Where(s => s.StartsAtUtc < to && from < s.EndsAtUtc &&
                (actor.Role == "ADMIN" || s.StaffUserId == actor.UserId)).OrderBy(s => s.StartsAtUtc).ToArrayAsync(ct)
            : [];
        var ids = rows.Select(a => a.StaffUserId).OfType<Guid>().Concat(shifts.Select(s => s.StaffUserId)).Distinct().ToArray();
        return new(day, calendar, rows.Take(25).ToArray(),
            await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct),
            page, rows.Length == 26, shifts, transfers);
    }

    public async Task<GroomingDetail?> Detail(GroomingActor actor, Guid id, CancellationToken ct)
    {
        var row = await Visible(actor).AsSplitQuery().AsNoTracking()
            .Include(a => a.Lines).Include(a => a.Payments).Include(a => a.Adjustments).Include(a => a.Photos)
            .Include(a => a.Events.Where(e => actor.Role != "CUSTOMER" || e.VisibleToCustomer)
                .OrderByDescending(e => e.OccurredAtUtc).Take(75))
            .SingleOrDefaultAsync(a => a.Id == id, ct);
        if (row is null) return null;
        var name = row.StaffUserId is Guid userId
            ? await db.Users.Where(u => u.Id == userId).Select(u => u.FullName).SingleOrDefaultAsync(ct)
            : null;
        var hotelBooking = row.BookingPetItemId is Guid itemId
            ? await db.BookingPetItems.Where(i => i.Id == itemId).Select(i => (Guid?)i.BookingId).SingleOrDefaultAsync(ct)
            : null;
        var health = actor.Role is "ADMIN" or "STAFF"
            ? await db.PetHealthProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.PetId == row.PetId, ct) : null;
        var assignable = actor.Role == "ADMIN" ? await catalog.ActiveStaffOptions(ct) : [];
        var choices = actor.Role == "CUSTOMER" || row.BookingAddonItemId is not null ? [] : await catalog.PublicOffers(ct);
        var (balance, hold, reconciliation) = await SettlementBalance(row, ct);
        return new(row, name, hotelBooking, health, assignable, choices, balance.Received, balance.Pending)
        { IncludesOnlineReceipts = db.GroomingOnlineReceiptsEnabled, HasOnlineSettlementHold = hold, HasOnlineReconciliation = reconciliation };
    }

    public Task<GroomingResult> Submit(Guid userId, Guid key, Guid petId, string coat, Guid[] services,
        DateTime localStart, string? note, string fingerprint, CancellationToken ct) => catalog.Write(async () =>
    {
        if (key == Guid.Empty || note?.Length > 600 || localStart.Year is < 2000 or > 2100)
            return GroomingResult.Invalid("Kiểm tra giờ hẹn và ghi chú, tối đa 600 ký tự.");

        var customerId = await db.CustomerProfiles.Where(c => c.UserId == userId)
            .Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
        if (customerId is null) return GroomingResult.Missing();
        var previous = await Rows.Where(a => a.CustomerId == customerId && a.RequestKey == key)
            .Select(a => (Guid?)a.Id).SingleOrDefaultAsync(ct);
        if (previous is Guid existing) return GroomingResult.Saved(existing);

        var quote = await Quote(userId, petId, coat, services, ct, DateOnly.FromDateTime(localStart), TimeOnly.FromDateTime(localStart));
        if (quote is null || Fingerprint(quote) != fingerprint)
            return GroomingResult.Conflict("Dịch vụ hoặc báo giá vừa thay đổi. Hãy xem lại báo giá.");
        var slots = await Slots(DateOnly.FromDateTime(localStart), petId, quote.Lines, null, ct);
        if (!slots.Any(s => s.LocalStart == localStart))
            return GroomingResult.Conflict("Giờ này vừa hết chỗ. Chọn một giờ khác.");

        var row = NewAppointment(quote, customerId.Value, key, coat, localStart);
        row.CustomerNote = GroomingRules.Clean(note);
        foreach (var line in row.Lines)
        {
            line.AcceptedByUserId = userId;
            line.AcceptedAtUtc = Now;
        }
        Rows.Add(row);
        await Record(row, userId, GroomingEventKind.Requested, "MyPet đã nhận yêu cầu đặt lịch.", ct);
        return GroomingResult.Saved(row.Id);
    }, ct);

    private GroomingAppointment NewAppointment(GroomingQuote quote, Guid owner, Guid key, string coat, DateTime localStart)
    {
        var start = GroomingRules.Utc(localStart);
        return new()
        {
            Id = Guid.NewGuid(), RequestKey = key, CustomerId = owner, PetId = quote.Pet.Id,
            PetName = quote.Pet.Name, Species = quote.Pet.Species, QuotedWeightKg = quote.Pet.WeightKg, Coat = coat,
            StartsAtUtc = start, ReservedUntilUtc = start.AddMinutes(quote.ReservedMinutes),
            CreatedAtUtc = Now, OriginalQuote = quote.Price, Lines = quote.Lines.ToList()
        };
    }

    private Task<GroomingResult> Write(GroomingActor actor, Guid id, Func<GroomingAppointment, Task<GroomingResult>> action,
        CancellationToken ct) => catalog.Write(async () =>
    {
        var row = await Visible(actor).AsTracking().AsSplitQuery().Include(a => a.Lines).Include(a => a.Payments).Include(a => a.Adjustments)
            .SingleOrDefaultAsync(a => a.Id == id, ct);
        return row is null ? GroomingResult.Missing() : await action(row);
    }, ct);

    private async Task Record(GroomingAppointment row, Guid actorId, GroomingEventKind kind, string? message,
        CancellationToken ct, bool visible = true, bool notify = false)
    {
        var entry = new GroomingEvent { Id = Guid.NewGuid(), ActorUserId = actorId, Kind = kind,
            AppointmentId = row.Id, OccurredAtUtc = Now, Note = message, VisibleToCustomer = visible };
        db.Add(entry);
        if (!notify) return;
        var userId = await db.CustomerProfiles.Where(c => c.Id == row.CustomerId).Select(c => c.UserId).SingleAsync(ct);
        db.InAppNotifications.Add(new()
        {
            RecipientUserId = userId, NotificationType = "GROOMING_UPDATE", Title = "Lịch hẹn Spa & Grooming",
            MessageBody = message ?? "Mở lịch hẹn của bé để xem cập nhật.", TargetEntityType = "GROOMING",
            TargetEntityId = row.Id.ToString("D"), DeduplicationKey = $"groom:{entry.Id:N}", CreatedAtUtc = Now
        });
    }

    private static GroomingLine[] Agreed(GroomingAppointment row) => row.Lines.Where(l =>
        l.Status is GroomingLineStatus.Agreed or GroomingLineStatus.Completed).ToArray();
}
