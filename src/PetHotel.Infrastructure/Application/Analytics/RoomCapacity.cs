namespace PetHotel.Infrastructure.Application.Analytics;

public readonly record struct CapacityChange(long Id, Guid RoomId, DateTime AtUtc, bool InService);
public sealed record CapacityMeasurement(decimal OccupiedHours, decimal AvailableHours, bool Consistent);

public static class RoomCapacity
{
    // Unit: physical room-hour, not pet-slot-hour. Cleaning is routine turnover.
    // Actual maintenance, retirement and out-of-service time are excluded.
    public static CapacityMeasurement Measure(IEnumerable<CapacityChange> changes, IEnumerable<RoomUse> stays,
        DateTime lower, DateTime upper, IEnumerable<RoomUse>? closures = null)
    {
        if (upper <= lower) return new(0, 0, true);
        var available = new List<RoomUse>();
        foreach (var group in changes.GroupBy(x => x.RoomId))
        {
            var cursor = lower;
            var active = false;
            foreach (var change in group.OrderBy(x => x.AtUtc).ThenBy(x => x.Id))
            {
                if (change.AtUtc <= lower) { active = change.InService; continue; }
                if (change.AtUtc >= upper) break;
                if (active && change.AtUtc > cursor)
                    available.Add(new(group.Key, Guid.Empty, cursor, change.AtUtc));
                cursor = change.AtUtc;
                active = change.InService;
            }
            if (active && cursor < upper) available.Add(new(group.Key, Guid.Empty, cursor, upper));
        }
        var occupied = stays.ToArray();
        var used = RoomUsage.Hours(occupied, lower, upper);
        var open = closures is null ? available : RoomUsage.Exclude(available, closures).ToList();
        var supply = RoomUsage.Hours(open, lower, upper);
        var valid = RoomUsage.IntersectionHours(occupied, open, lower, upper);
        // Compare ticks within decimal division precision rather than rounded presentation values.
        return new(used, supply, used == valid && used <= supply);
    }
}
