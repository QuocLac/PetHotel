using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Grooming;

internal sealed record GroomingReservation(Guid PetId, Guid? StaffUserId, DateTime StartsAtUtc,
    DateTime ReservedUntilUtc, DateTime? CheckedInAtUtc, DateTime? HandedOverAtUtc, GroomingStatus Status)
{
    internal bool ConflictsWithPet(Guid petId, DateTime start, DateTime end) =>
        PetId == petId && (Status == GroomingStatus.Confirmed
            ? GroomingRules.Overlaps(start, end, StartsAtUtc, ReservedUntilUtc)
            : HandedOverAtUtc is null && CheckedInAtUtc is DateTime intake && intake < end);

    internal bool ConflictsWithStaff(Guid staffId, DateTime start, DateTime end, DateTime now) =>
        StaffUserId == staffId && Status is (GroomingStatus.Confirmed or GroomingStatus.CheckedIn or GroomingStatus.InProgress) &&
        GroomingRules.Overlaps(start, end, StartsAtUtc,
            Status != GroomingStatus.Confirmed && ReservedUntilUtc <= now ? DateTime.MaxValue : ReservedUntilUtc);
}

internal static class GroomingScheduling
{
    internal static int ReservedMinutes(IEnumerable<GroomingLine> lines) =>
        lines.Sum(line => line.Minutes + line.BufferMinutes);

    internal static bool StaffAvailable(Guid staffId, DateTime start, DateTime end, DateTime now,
        IReadOnlyCollection<GroomingShift> shifts, IReadOnlyCollection<GroomingReservation> busy) =>
        shifts.Any(w => w.StaffUserId == staffId && !w.IsUnavailable && w.StartsAtUtc <= start && end <= w.EndsAtUtc) &&
        !shifts.Any(w => w.StaffUserId == staffId && w.IsUnavailable &&
            GroomingRules.Overlaps(start, end, w.StartsAtUtc, w.EndsAtUtc)) &&
        !busy.Any(a => a.ConflictsWithStaff(staffId, start, end, now));

    internal static GroomingSlot[] FindSlots(DateTime from, DateTime until, DateTime now,
        int duration, Guid petId, GroomingStaff[] staff, GroomingShift[] shifts, GroomingReservation[] busy)
    {
        var slots = new List<GroomingSlot>();
        for (var start = from; start.AddMinutes(duration) <= until; start = start.AddMinutes(GroomingRules.SlotMinutes))
        {
            if (start < now) continue;
            var end = start.AddMinutes(duration);
            if (busy.Any(a => a.ConflictsWithPet(petId, start, end))) continue;

            var available = staff.Where(s => StaffAvailable(s.UserId, start, end, now, shifts, busy)).ToArray();
            if (available.Length > 0) slots.Add(new(GroomingRules.InVietnam(start), available));
        }
        return slots.ToArray();
    }
}
