using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc.Controllers;
using PetHotel.Infrastructure.Application.Auth;

namespace PetHotel.Web.Security.Auth;

public sealed class Admission(AuthFingerprint fingerprint, TimeProvider clock) : IDisposable
{
    private sealed record Entry(FixedWindowRateLimiter Limiter, TimeSpan Window)
    {
        public DateTimeOffset LastUsed { get; set; }
    }
    private readonly Dictionary<string, Entry> entries = new();
    private readonly Lock gate = new();
    private readonly ConcurrencyLimiter cpu = new(new() { PermitLimit = 8, QueueLimit = 0 });
    private DateTimeOffset nextSweep;
    public RateLimitLease Cpu() => cpu.AttemptAcquire();
    public int Admit(string operation, string value)
    {
        var (limit, minutes) = operation switch
        {
            "IP" => (30, 1),
            "Login" => (10, 15),
            "ForgotPassword" => (3, 15),
            "VerifyEmail" => (3, 15),
            "Register" => (3, 60),
            "ResetPassword" => (5, 15),
            _ => throw new ArgumentException("Unknown admission policy.")
        };
        var key = fingerprint.Hash(operation + "|" + value);
        lock (gate)
        {
            var now = clock.GetUtcNow();
            if (now >= nextSweep)
            {
                foreach (var item in entries.Where(x => now - x.Value.LastUsed >= TimeSpan.FromHours(2)).ToArray())
                { item.Value.Limiter.Dispose(); entries.Remove(item.Key); }
                nextSweep = now.AddSeconds(1);
            }
            if (!entries.TryGetValue(key, out var entry))
            {
                if (entries.Count >= 4096) return 60;
                var window = TimeSpan.FromMinutes(minutes);
                entry = new(new FixedWindowRateLimiter(new() { PermitLimit = limit, Window = window, AutoReplenishment = false, QueueLimit = 0 }), window);
                entries.Add(key, entry);
            }
            entry.LastUsed = now;
            entry.Limiter.TryReplenish();
            using var lease = entry.Limiter.AttemptAcquire();
            if (lease.IsAcquired) return 0;
            return lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)) : (int)entry.Window.TotalSeconds;
        }
    }
    public static string? Action(HttpContext h) =>
        h.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is { ControllerName: "Account" } a ? a.ActionName : null;
    public static string Address(HttpContext h) => h.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unavailable";
    public const string Busy = "Có quá nhiều yêu cầu. Vui lòng thử lại sau.";
    public void Dispose() { lock (gate) { foreach (var entry in entries.Values) entry.Limiter.Dispose(); entries.Clear(); } cpu.Dispose(); }
}
