using System.Text.Json;

namespace PetHotel.Infrastructure.Application.PublicInformation;

public sealed class PublicContentApproval
{
    public string Release { get; set; } = "";
    public string ApprovalRecord { get; set; } = "";
    public bool AssumedDevelopmentProfile { get; set; }
    public ApprovedHotelProfile? Profile { get; set; }
    public string[] VerifiedDestinations { get; set; } = [];
    // Explicit Human-approved placeholders, effective only in Development. Never claim external verification.
    public string[] DevelopmentDestinations { get; set; } = [];
    public string[] SupportedChannels { get; set; } = ["PHONE_CALL", "EMAIL"];
    public string PurposeCode { get; set; } = "G02_SUPPORT_PURPOSE";
    public List<ApprovedPublicPolicy> Policies { get; set; } = [];
    public static PublicContentApproval Load(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 65536) return new();
            return JsonSerializer.Deserialize<PublicContentApproval>(File.ReadAllText(path), Json) ?? new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
}

public sealed record ApprovedHotelProfile(string HotelName, string AddressText, string OpeningHoursText,
    TimeOnly StandardCheckInTime, TimeOnly StandardCheckOutTime, string HotlinePhone, string SupportEmail,
    string? ZaloContactUrl, string? GoogleMapsDirectionsUrl, decimal? Latitude, decimal? Longitude);
public sealed record ApprovedPublicPolicy(string EntryCode, string VersionTag, string ContentType, string Category,
    string TitleOrQuestion, string ApprovedBodyOrAnswer, int SortOrder);
public sealed record PublicPolicy(string Code, string Version, string Title, string Body, string Category,
    string ContentType, DateTime? ApprovedAt, bool Current)
{
    public string DisplayTitle
    {
        get
        {
            var versionLabel = $" (Phiên bản {Version})";
            return Title.EndsWith(versionLabel, StringComparison.OrdinalIgnoreCase)
                ? Title[..^versionLabel.Length] : Title;
        }
    }
}
public sealed record HotelInformation(string Name, string Address, string Hours, TimeOnly CheckIn, TimeOnly CheckOut,
    string? Phone, string? Email, string? PhoneHref, string? EmailHref, string? ZaloHref, string? DirectionsHref);
public sealed record PublicInformationSnapshot(HotelInformation? Hotel, IReadOnlyList<PublicPolicy> Policies,
    PublicPolicy? Purpose, IReadOnlyList<string> SupportedChannels)
{
    public bool IntakeEnabled => Purpose is not null;
}
public interface IPublicInformationReader
{
    Task<PublicInformationSnapshot> Read(CancellationToken ct = default);
    Task<PublicPolicy?> Policy(string code, string? version = null, CancellationToken ct = default);
}
