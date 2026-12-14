namespace PetHotel.Infrastructure.Application.Pets;

// Bounded, per-actor support lookup admission. No email/code/phone is retained in the key.
public sealed class PetLookupThrottle(TimeProvider time)
{
    private readonly Lock gate = new();
    private readonly Dictionary<Guid, (DateTimeOffset Start, int Count)> windows = [];
    public int RetryAfter(Guid actor)
    {
        if (actor == Guid.Empty) return 60;
        lock (gate)
        {
            var now = time.GetUtcNow();
            foreach (var expired in windows.Where(x => now - x.Value.Start >= TimeSpan.FromMinutes(1)).Select(x => x.Key).ToArray()) windows.Remove(expired);
            if (!windows.TryGetValue(actor, out var window))
            {
                if (windows.Count >= 1024) return 60;
                windows[actor] = (now, 1); return 0;
            }
            if (window.Count >= 30) return Math.Max(1, (int)Math.Ceiling((window.Start.AddMinutes(1) - now).TotalSeconds));
            windows[actor] = (window.Start, window.Count + 1); return 0;
        }
    }
}
