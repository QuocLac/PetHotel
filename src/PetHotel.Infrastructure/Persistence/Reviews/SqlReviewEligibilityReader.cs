using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Reviews;

/// <summary>
/// Reads authoritative service evidence for an authenticated customer. This is a read-only
/// projection; future submit/reminder commands must repeat the checks inside their write scope.
/// No public route is introduced by this checkpoint.
/// </summary>
public sealed class SqlReviewEligibilityReader(AppDbContext db, TimeProvider clock)
{
    public async Task<ReviewEligibility?> Stay(Guid customerUserId, Guid bookingId, CancellationToken ct)
    {
        var owner = await ActiveCustomer(customerUserId, ct);
        if (owner is not Guid customerId) return null;
        var booking = await db.Bookings.AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == bookingId && b.CustomerId == customerId, ct);
        if (booking is null) return null;
        var eligibleAt = await StayCompletion(booking, ct);
        var submitted = await db.StayReviews.AsNoTracking()
            .AnyAsync(r => r.BookingId == booking.Id && r.CustomerId == customerId, ct);
        return ReviewRules.Evaluate(eligibleAt, submitted, clock.GetUtcNow().UtcDateTime);
    }

    // Returns only completion evidence. Use Grooming for the consumed entitlement state.
    public async Task<DateTime?> GroomingCompletion(Guid customerUserId, Guid appointmentId, CancellationToken ct)
    {
        var owner = await ActiveCustomer(customerUserId, ct);
        if (owner is not Guid customerId) return null;
        var appointment = await db.Set<GroomingAppointment>().AsNoTracking()
            .Include(a => a.Lines).Include(a => a.Events).AsSplitQuery()
            .SingleOrDefaultAsync(a => a.Id == appointmentId && a.CustomerId == customerId, ct);
        if (appointment is null) return null;
        if (appointment.BookingPetItemId is null && appointment.BookingAddonItemId is null)
            return ReviewRules.GroomingEligibleAt(appointment, null, null);

        if (appointment.BookingPetItemId is not Guid itemId || appointment.BookingAddonItemId is not Guid addonId)
            return null;
        var parent = await (from item in db.BookingPetItems.AsNoTracking()
                            join addon in db.BookingAddonItems.AsNoTracking() on item.Id equals addon.BookingPetItemId
                            join booking in db.Bookings.AsNoTracking() on item.BookingId equals booking.Id
                            where item.Id == itemId && addon.Id == addonId &&
                                  item.PetId == appointment.PetId && item.CustomerId == customerId &&
                                  booking.CustomerId == customerId && item.StayItemStatus == "CHECKED_OUT"
                            select booking).SingleOrDefaultAsync(ct);
        if (parent is null) return null;
        return ReviewRules.GroomingEligibleAt(appointment, parent, await StayCompletion(parent, ct));
    }

    public async Task<ReviewEligibility?> Grooming(Guid customerUserId, Guid appointmentId, CancellationToken ct)
    {
        var owner = await ActiveCustomer(customerUserId, ct);
        if (owner is not Guid customerId || !await db.Set<GroomingAppointment>().AsNoTracking()
            .AnyAsync(a => a.Id == appointmentId && a.CustomerId == customerId, ct)) return null;
        var submitted = await db.GroomingReviews.AsNoTracking()
            .AnyAsync(r => r.AppointmentId == appointmentId && r.CustomerId == customerId, ct);
        return ReviewRules.Evaluate(await GroomingCompletion(customerUserId, appointmentId, ct),
            submitted, clock.GetUtcNow().UtcDateTime);
    }

    internal Task<Guid?> ActiveCustomer(Guid userId, CancellationToken ct) =>
        (from customer in db.CustomerProfiles.AsNoTracking()
         join user in db.Users.AsNoTracking() on customer.UserId equals user.Id
         where user.Id == userId && user.AccountStatus == "ACTIVE" && (user.LockoutEnd == null || user.LockoutEnd <= clock.GetUtcNow()) &&
               db.UserRoles.Count(m => m.UserId == user.Id) == 1 &&
               (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
                where membership.UserId == user.Id && role.NormalizedName == "CUSTOMER" select membership).Any()
         select (Guid?)customer.Id).SingleOrDefaultAsync(ct);

    private async Task<DateTime?> StayCompletion(Booking booking, CancellationToken ct)
    {
        if (booking.BookingStatus != "CHECKED_OUT" || booking.ActualCheckOutAtUtc is null) return null;
        var items = await db.BookingPetItems.AsNoTracking()
            .Where(i => i.BookingId == booking.Id).ToArrayAsync(ct);
        var ids = items.Select(i => i.Id).ToArray();
        var stays = await db.StayRecords.AsNoTracking()
            .Where(s => ids.Contains(s.BookingPetItemId)).ToArrayAsync(ct);
        var groomingCustodyOpen = await db.Set<GroomingAppointment>().AsNoTracking()
            .AnyAsync(a => a.BookingPetItemId.HasValue && ids.Contains(a.BookingPetItemId.Value) &&
                a.HandedOverAtUtc == null && (a.CheckedInAtUtc != null ||
                    a.Status == GroomingStatus.ReadyForPickup || a.Status == GroomingStatus.Interrupted), ct);
        return ReviewRules.StayEligibleAt(booking, items, stays, groomingCustodyOpen);
    }
}
