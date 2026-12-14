using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using PetHotel.Infrastructure.Application.Support;

namespace PetHotel.Web.Security.Support;

public sealed record SupportEnvelope(string Intent, string Context, string? Room, DateOnly? ArrivalDate = null, Guid? PublicTypeId = null);
public sealed class SupportFormProtection(IDataProtectionProvider protection, TimeProvider clock)
{
    private readonly IDataProtector forms = protection.CreateProtector("MyPet.G02.Support.Forms.v1");
    private readonly IDataProtector guests = protection.CreateProtector("MyPet.G02.Support.Guest.v1");
    private readonly IDataProtector receipts = protection.CreateProtector("MyPet.G02.Support.Receipt.v1");
    private const string GuestCookie = "MyPet.Support.Browser";
    private const string ReceiptCookie = "MyPet.Support.Receipt";
    private sealed record Browser(string Key, DateTimeOffset Expires);
    private sealed record ReceiptToken(SupportReceipt Receipt, DateTimeOffset Expires);
    private static CookieOptions Cookie(HttpContext context, TimeSpan life) => new()
    { HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Lax, Path = "/", MaxAge = life, IsEssential = true };
    public string? BrowserKey(HttpContext context, bool issue)
    {
        try
        {
            if (context.Request.Cookies.TryGetValue(GuestCookie, out var value))
            {
                var existing = JsonSerializer.Deserialize<Browser>(guests.Unprotect(value));
                if (existing is not null && existing.Expires > clock.GetUtcNow()) return existing.Key;
            }
        }
        catch (Exception e) when (e is CryptographicException or JsonException or ArgumentException) { }
        if (!issue) return null;
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        context.Response.Cookies.Append(GuestCookie, guests.Protect(JsonSerializer.Serialize(new Browser(key, clock.GetUtcNow().AddHours(24)))), Cookie(context, TimeSpan.FromHours(24)));
        return key;
    }
    public string Protect(string raw, string context = "DIRECT", string? room = null, DateOnly? arrivalDate = null, Guid? publicTypeId = null) => forms.Protect(JsonSerializer.Serialize(new SupportEnvelope(raw, context, room, arrivalDate, publicTypeId)));
    public SupportEnvelope? Read(string token)
    {
        if (token.Length > 8192) return null;
        try { return JsonSerializer.Deserialize<SupportEnvelope>(forms.Unprotect(token)); }
        catch (Exception e) when (e is CryptographicException or JsonException or ArgumentException) { return null; }
    }
    public void Receipt(HttpContext context, SupportReceipt receipt) => context.Response.Cookies.Append(ReceiptCookie,
        receipts.Protect(JsonSerializer.Serialize(new ReceiptToken(receipt, clock.GetUtcNow().AddHours(24)))), Cookie(context, TimeSpan.FromHours(24)));
    public SupportReceipt? Receipt(HttpContext context)
    {
        try
        {
            if (!context.Request.Cookies.TryGetValue(ReceiptCookie, out var value)) return null;
            var token = JsonSerializer.Deserialize<ReceiptToken>(receipts.Unprotect(value));
            return token is not null && token.Expires > clock.GetUtcNow() ? token.Receipt : null;
        }
        catch (Exception e) when (e is CryptographicException or JsonException or ArgumentException) { return null; }
    }
}
