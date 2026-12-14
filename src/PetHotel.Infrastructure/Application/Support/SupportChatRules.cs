namespace PetHotel.Infrastructure.Application.Support;

public static class SupportChatRules
{
    public const int PageSize = 50;
    public const int MaxMessageLength = 2000;
    public static bool CanSend(string role, string status, bool assigned) =>
        role == "CUSTOMER" && SupportRules.Open(status) ||
        role == "STAFF" && assigned && status == "IN_PROGRESS";
    public static bool ValidBody(string? body) => SupportRules.Clean(body, true).Length is > 0 and <= MaxMessageLength;
    public static long Advance(long current, long incoming) => Math.Max(current, incoming);
}
public sealed record SupportChatMessage(long Id, string Role, bool Mine, string Body, DateTime CreatedAtUtc, bool HasImage = false);
public sealed record SupportChatPage(IReadOnlyList<SupportChatMessage> Messages, string Status, bool CanSend, bool HasOlder, long MyRead, long OtherRead)
{
    [System.Text.Json.Serialization.JsonIgnore] public Guid? PeerUserId { get; init; }
    public bool PeerActive { get; init; }
    public bool PeerTyping { get; init; }
    public IReadOnlyList<SupportChatReview> Reviews { get; init; } = [];
}
public sealed record SupportChatReview(string Kind, Guid SourceId, byte Rating, string Status, bool Withdrawn);
