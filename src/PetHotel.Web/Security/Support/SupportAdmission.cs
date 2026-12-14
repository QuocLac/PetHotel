using PetHotel.Infrastructure.Application.Auth;

namespace PetHotel.Web.Security.Support;

// Support-only, bounded process-local admission. Identity comes from the connection,
// never an untrusted forwarding header. No contact values are retained.
public sealed class SupportAdmission(TimeProvider clock, AuthFingerprint fingerprint)
{
    private readonly object gate = new();
    private readonly Dictionary<string, (DateTimeOffset Until, int Count)> entries = new(StringComparer.Ordinal);
    public int Admit(string key, int limit = 10)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            foreach (var expired in entries.Where(x => x.Value.Until <= now).Select(x => x.Key).ToArray()) entries.Remove(expired);
            key = fingerprint.Hash(key);
            if (!entries.TryGetValue(key, out var entry))
            {
                if (entries.Count >= 4096) return 60;
                entry = (now.AddMinutes(1), 0);
            }
            if (entry.Count >= limit) return Math.Max(1, (int)Math.Ceiling((entry.Until - now).TotalSeconds));
            entries[key] = (entry.Until, entry.Count + 1); return 0;
        }
    }
}
