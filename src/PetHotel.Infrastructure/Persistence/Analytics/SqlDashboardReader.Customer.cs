using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader
{
    public async Task<CustomerDashboard?> Customer(WorkspaceActor actor, AnalyticsPeriod period, CancellationToken ct)
    {
        var name = await CheckActor(actor, "CUSTOMER", ct);
        if (name is null) return null;
        var owner = await db.CustomerProfiles.AsNoTracking().Where(c => c.UserId == actor.UserId)
            .Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
        if (owner is not Guid ownerId) return null;

        var snapshot = clock.GetUtcNow();
        var now = snapshot.UtcDateTime;
        var today = AnalyticsPeriod.HotelDate(snapshot);
        var pets = db.Pets.AsNoTracking().Where(p => p.CustomerId == ownerId);
        var bookings = db.Bookings.AsNoTracking().Where(b => b.CustomerId == ownerId);
        var petTotal = await pets.CountAsync(p => p.IsActive, ct);
        var profile = await pets.Where(p => p.IsActive).OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Take(4).Select(p => new DashboardPet(p.Id, p.Name, p.Species, p.AvatarMediaAssetId,
                db.EmergencyContacts.Any(c => c.Id == p.PreferredEmergencyContactId && c.CustomerId == ownerId && c.IsActive),
                db.PetVaccinations.Where(v => v.PetId == p.Id && v.VerificationStatus == "VERIFIED")
                    .OrderByDescending(v => v.AdministeredDate).ThenByDescending(v => v.Id).Select(v => v.ExpiresOnDate).FirstOrDefault(),
                db.PetVaccinations.Any(v => v.PetId == p.Id))).ToArrayAsync(ct);
        var stayQuery = (from b in bookings
            join item in db.BookingPetItems on b.Id equals item.BookingId
            join pet in pets on item.PetId equals pet.Id
            join stay in db.StayRecords on item.Id equals stay.BookingPetItemId
            join room in db.Rooms on stay.AssignedRoomId equals room.Id
            join roomType in db.RoomTypes on room.RoomTypeId equals roomType.Id
            where item.CustomerId == ownerId && stay.CheckedOutAtUtc == null
            orderby b.CheckOutDate, b.PlannedPickUpTime, stay.Id
            select new
            {
                b.Id, PetId = pet.Id, pet.Name, pet.AvatarMediaAssetId, stay.CheckedInAtUtc,
                b.CheckOutDate, b.PlannedPickUpTime, b.TimedDepartureLocal, Room = roomType.Name,
                Log = db.CareLogs.Where(l => l.StayRecordId == stay.Id && l.IsVisibleToCustomer)
                    .OrderByDescending(l => l.PerformedAtUtc).ThenByDescending(l => l.Id)
                    .Select(l => new { l.PerformedAtUtc, l.SummaryNote }).FirstOrDefault()
            });
        var stayTotal = await stayQuery.CountAsync(ct);
        var currentStays = await stayQuery.Take(5).ToArrayAsync(ct);
        var spaQuery = Grooming.Where(a => a.CustomerId == ownerId &&
            (a.Status == GroomingStatus.CheckedIn || a.Status == GroomingStatus.InProgress ||
             a.Status == GroomingStatus.ReadyForPickup || a.Status == GroomingStatus.Interrupted && a.HandedOverAtUtc == null));
        var spaTotal = await spaQuery.CountAsync(ct);
        var activeSpa = await spaQuery.Join(pets, a => a.PetId, p => p.Id, (a, p) => new { Appointment = a, p.Name, p.AvatarMediaAssetId })
            .OrderBy(a => a.Appointment.Status != GroomingStatus.ReadyForPickup).ThenBy(a => a.Appointment.ReservedUntilUtc).ThenBy(a => a.Appointment.Id).Take(5)
            .Select(x => new { x.Appointment.Id, x.Appointment.PetId, x.Name, x.AvatarMediaAssetId,
                x.Appointment.Status, x.Appointment.CheckedInAtUtc, x.Appointment.ReservedUntilUtc,
                x.Appointment.WorkEndedAtUtc }).ToArrayAsync(ct);
        var care = currentStays.Select(s => new ActiveCare(s.Id, s.PetId, s.Name, s.AvatarMediaAssetId, "stay",
            "Đang lưu trú", s.CheckedInAtUtc, PlannedTime(s.CheckOutDate, s.PlannedPickUpTime, s.TimedDepartureLocal),
            s.Room, s.Log?.SummaryNote, s.Log?.PerformedAtUtc)).Concat(activeSpa.Select(a =>
                new ActiveCare(a.Id, a.PetId, a.Name, a.AvatarMediaAssetId, "spa", a.Status switch
                {
                    GroomingStatus.ReadyForPickup => "Bé sẵn sàng về nhà",
                    GroomingStatus.InProgress => "Đang chăm sóc",
                    GroomingStatus.Interrupted => "Buổi chăm sóc đã dừng",
                    _ => "MyPet đã đón bé"
                }, a.CheckedInAtUtc, a.ReservedUntilUtc, null, null, a.WorkEndedAtUtc))).ToArray();

        var actions = new List<DashboardAction>();
        var needsDeposit = await bookings.Where(b => b.BookingStatus == "CONFIRMED" && b.PaymentStatus == "DEPOSIT_PENDING")
            .OrderBy(b => b.DepositDueAtUtc).ThenBy(b => b.Id).Take(5)
            .Select(b => new { b.Id, b.BookingCode, b.DepositDueAtUtc }).ToArrayAsync(ct);
        actions.AddRange(needsDeposit.Select(b => new DashboardAction("Xem khoản cọc cần thanh toán",
            b.BookingCode, $"/Customer/Bookings/{b.Id:D}", b.DepositDueAtUtc)));

        var upcoming = await bookings.Where(b => b.BookingStatus == "CONFIRMED" &&
                b.CheckInDate >= today)
            .OrderBy(b => b.CheckInDate).ThenBy(b => b.PlannedDropOffTime).ThenBy(b => b.Id).Take(5)
            .Select(b => new { b.Id, b.CheckInDate, b.PlannedDropOffTime, b.BookingCode }).ToArrayAsync(ct);
        var scheduled = upcoming.Select(b => new DashboardAction("Lịch lưu trú", b.BookingCode,
            $"/Customer/Bookings/{b.Id:D}", PlannedTime(b.CheckInDate, b.PlannedDropOffTime ?? TimeOnly.MinValue))).ToList();
        actions.AddRange(scheduled);
        actions.AddRange(care.Where(s => s.ExpectedAtUtc != null).OrderBy(s => s.ExpectedAtUtc).Take(5)
            .Select(s => new DashboardAction("Xem lịch đón bé", s.PetName,
                s.Service == "stay" ? $"/Customer/Bookings/{s.Id:D}" : $"/Customer/Grooming/{s.Id:D}", s.ExpectedAtUtc)));
        var upcomingSpa = await Grooming.Where(a => a.CustomerId == ownerId && a.Status == GroomingStatus.Confirmed &&
                a.StartsAtUtc >= now)
            .OrderBy(a => a.StartsAtUtc).ThenBy(a => a.Id).Take(4)
            .Select(a => new { a.Id, a.PetName, a.StartsAtUtc }).ToArrayAsync(ct);
        var scheduledSpa = upcomingSpa.Select(a => new DashboardAction("Lịch Spa", a.PetName,
            $"/Customer/Grooming/{a.Id:D}", a.StartsAtUtc)).ToArray();
        actions.AddRange(scheduledSpa);
        scheduled.AddRange(scheduledSpa);
        actions.AddRange(profile.Where(p => !p.HasVaccination || p.VaccineExpiry < today)
            .Select(p => new DashboardAction("Xem hồ sơ tiêm phòng", p.Name, $"/Customer/Pets/{p.Id:D}")));
        var review = await db.ReviewInvitations.AsNoTracking().Where(i => i.CustomerId == ownerId &&
            i.EligibleAtUtc <= now && i.DeadlineUtc > now && i.StoppedAtUtc == null &&
            (i.BookingId != null && !db.StayReviews.Any(r => r.BookingId == i.BookingId) ||
             i.AppointmentId != null && !db.GroomingReviews.Any(r => r.AppointmentId == i.AppointmentId)))
            .OrderBy(i => i.DeadlineUtc).Select(i => (DateTime?)i.DeadlineUtc).FirstOrDefaultAsync(ct);
        if (review != null) actions.Add(new("Đánh giá dịch vụ", "Chia sẻ trải nghiệm đã sử dụng", "/Customer/Reviews", review));

        var unread = await (from ticket in global::PetHotel.Infrastructure.Persistence.Support.SqlSupportService.Visible(db, actor.UserId, "CUSTOMER").AsNoTracking()
            where ticket.CustomerId == ownerId && db.SupportMessages.Any(m => m.SupportRequestId == ticket.Id &&
                m.SenderUserId != actor.UserId && m.Id > (db.SupportConversationReads
                    .Where(r => r.SupportRequestId == ticket.Id && r.UserId == actor.UserId)
                    .Select(r => (long?)r.LastReadMessageId).FirstOrDefault() ?? 0))
            orderby ticket.CreatedAtUtc descending
            select new { ticket.Id, ticket.TicketCode }).Take(4).ToArrayAsync(ct);
        actions.AddRange(unread.Select(s => new DashboardAction("Đọc phản hồi từ MyPet", s.TicketCode, $"/Customer/Support/{s.Id:D}")));
        var finances = await Finance(period, "all", ownerId, ct);
        var completed = await bookings.CountAsync(b => b.BookingStatus == "CHECKED_OUT", ct)
            + await Grooming.CountAsync(a => a.CustomerId == ownerId && a.BookingAddonItemId == null &&
                (a.Status == GroomingStatus.Completed || a.Status == GroomingStatus.Interrupted && a.HandedOverAtUtc != null), ct);
        var closedStays = RecognizedServices.Hotel(db, period.StartUtc, period.EndUtc, ownerId);
        var closedSpa = RecognizedServices.Spa(db, period.StartUtc, period.EndUtc, ownerId).Where(a => !a.IsAdjustment);
        var inPeriod = await closedStays.CountAsync(ct) + await closedSpa.CountAsync(ct);
        var recentStays = await closedStays.OrderByDescending(x => x.DateUtc).ThenBy(x => x.Id).Take(4)
            .Select(x => new { x.Id, x.Code, x.DateUtc }).ToArrayAsync(ct);
        var recentSpa = await closedSpa.OrderByDescending(x => x.DateUtc).ThenBy(x => x.Id).Take(4)
            .Select(x => new { x.Id, x.DateUtc }).ToArrayAsync(ct);
        var recent = recentStays.Select(b => new DashboardAction("Đã hoàn thành lưu trú", b.Code, $"/Customer/Bookings/{b.Id:D}", b.DateUtc))
            .Concat(recentSpa.Select(a => new DashboardAction("Đã bàn giao sau Spa", "Xem dịch vụ đã thực hiện",
                $"/Customer/Grooming/{a.Id:D}", a.DateUtc))).OrderByDescending(x => x.DueAtUtc).Take(4).ToArray();
        return new CustomerDashboard(name, period, today, profile,
            care.OrderBy(s => s.State != "Bé sẵn sàng về nhà").ThenBy(s => s.ExpectedAtUtc == null).ThenBy(s => s.ExpectedAtUtc).ThenBy(s => s.Id).Take(4).ToArray(),
            actions.OrderBy(a => a.DueAtUtc is DateTime due && due <= now ? 0 :
                a.Href.StartsWith("/Customer/Support/", StringComparison.Ordinal) ? 1 : a.DueAtUtc.HasValue ? 2 : 3)
                .ThenBy(a => a.DueAtUtc).ThenBy(a => a.Title).Take(5).ToArray(), finances)
        {
            PetTotal = petTotal, CareTotal = stayTotal + spaTotal, CompletedServices = completed, CompletedInPeriod = inPeriod,
            Upcoming = scheduled.OrderBy(a => a.DueAtUtc).Take(6).ToArray(), Recent = recent,
            Offers = await CustomerOffers(ownerId, now, ct),
            Notices = await Notices(actor, ct)
        };
    }

    private static DateTime? PlannedTime(DateOnly date, TimeOnly? time, DateTime? localOverride = null)
    {
        var local = localOverride ?? (time.HasValue ? date.ToDateTime(time.Value) : (DateTime?)null);
        return local.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(local.Value, DateTimeKind.Unspecified), AnalyticsPeriod.HotelOffset).UtcDateTime
            : null;
    }
}
