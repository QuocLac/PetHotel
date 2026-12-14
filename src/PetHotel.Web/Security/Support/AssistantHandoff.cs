using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.DataProtection;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Security.Support;

// Only the actual server-generated turn is transferable, never browser-supplied answer text.
// No transcript is persisted before the customer deliberately shares it with support.
public sealed class AssistantHandoff(IDataProtectionProvider protection, TimeProvider clock)
{
    private readonly IDataProtector protector = protection.CreateProtector("MyPet.Support.AssistantHandoff.v1");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public sealed record Turn(Guid Id, Guid UserId, string Stamp, string Body, DateTimeOffset Expires);
    public string? Issue(ClaimsPrincipal user, string question, string answer)
    {
        if (!user.IsInRole("CUSTOMER") || !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            user.FindFirstValue(SessionSecurity.Stamp) is not { Length: > 0 } stamp) return null;
        var body = SupportRules.Clean("Khách hỏi Mây: " + question + "\n\nMây trả lời: " + answer, true);
        if (body.Length == 0) return null;
        if (body.Length > 1500) body = body[..1499].TrimEnd() + "…";
        var turn = new Turn(Guid.NewGuid(), id, stamp, body, clock.GetUtcNow().AddHours(2));
        var token = protector.Protect(JsonSerializer.Serialize(turn, Json));
        return token.Length <= 6000 ? token : null;
    }
    public Turn? Read(SupportActor actor, string? token)
    {
        if (actor.Role != "CUSTOMER" || token is not { Length: > 0 and <= 6000 }) return null;
        try
        {
            var turn = JsonSerializer.Deserialize<Turn>(protector.Unprotect(token), Json);
            return turn is not null && turn.UserId == actor.UserId && turn.Stamp == actor.Stamp &&
                turn.Expires > clock.GetUtcNow() && SupportChatRules.ValidBody(turn.Body) ? turn : null;
        }
        catch (Exception e) when (e is CryptographicException or JsonException or FormatException) { return null; }
    }
}
