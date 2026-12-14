namespace PetHotel.Infrastructure.Application.Analytics;

public readonly record struct RoomUse(Guid RoomId, Guid TypeId, DateTime Start, DateTime End);

public static class RoomUsage
{
    public static IEnumerable<RoomUse> Exclude(IEnumerable<RoomUse> open, IEnumerable<RoomUse> blocked)
    {
        var closures = blocked.OrderBy(c => c.Start).ToLookup(c => c.RoomId);
        foreach (var window in open)
        {
            var cursor = window.Start;
            foreach (var closure in closures[window.RoomId])
            {
                if (closure.End <= cursor) continue;
                if (closure.Start >= window.End) break;
                if (closure.Start > cursor) yield return window with { Start = cursor, End = closure.Start };
                cursor = closure.End;
            }
            if (cursor < window.End) yield return window with { Start = cursor };
        }
    }

    public static decimal IntersectionHours(IEnumerable<RoomUse> actual, IEnumerable<RoomUse> available,
        DateTime lower, DateTime upper)
    {
        var byResource = available.ToLookup(x => x.RoomId);
        var intersections = actual.SelectMany(s => byResource[s.RoomId].Select(a =>
            new RoomUse(s.RoomId, s.TypeId, s.Start > a.Start ? s.Start : a.Start, s.End < a.End ? s.End : a.End))
            .Where(s => s.End > s.Start));
        return Hours(intersections, lower, upper);
    }

    public static decimal Hours(IEnumerable<RoomUse> uses, DateTime lower, DateTime upper)
    {
        var ticks = 0L;
        foreach (var room in uses.GroupBy(x => x.RoomId))
        {
            var coveredUntil = lower;
            foreach (var use in room.OrderBy(x => x.Start))
            {
                var start = use.Start > coveredUntil ? use.Start : coveredUntil;
                var end = use.End < upper ? use.End : upper;
                if (end <= start) continue;
                ticks += (end - start).Ticks;
                coveredUntil = end;
            }
        }
        return ticks / (decimal)TimeSpan.TicksPerHour;
    }
}
