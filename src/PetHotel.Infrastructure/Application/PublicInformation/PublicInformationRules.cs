using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.PublicInformation;

public static partial class PublicInformationRules
{
    public static bool Matches(HotelProfileSetting row, ApprovedHotelProfile? p) => p is not null
        && row.HotelName == p.HotelName && row.AddressText == p.AddressText && row.OpeningHoursText == p.OpeningHoursText
        && row.StandardCheckInTime == p.StandardCheckInTime && row.StandardCheckOutTime == p.StandardCheckOutTime
        && row.HotlinePhone == p.HotlinePhone && row.SupportEmail == p.SupportEmail && row.ZaloContactUrl == p.ZaloContactUrl
        && row.GoogleMapsDirectionsUrl == p.GoogleMapsDirectionsUrl && row.Latitude == p.Latitude && row.Longitude == p.Longitude;

    public static bool Matches(PolicyFaqEntry row, ApprovedPublicPolicy p) => row.EntryCode == p.EntryCode
        && row.VersionTag == p.VersionTag && row.TitleOrQuestion == p.TitleOrQuestion && row.ApprovedBodyOrAnswer == p.ApprovedBodyOrAnswer
        && row.ContentType == p.ContentType && row.Category == p.Category;
    public static bool ValidPolicyCode(string? code) => code is { Length: > 0 and <= 50 } && PolicyCode().IsMatch(code);
    public static bool ValidVersion(string? version) => version is { Length: > 0 and <= 32 } && Version().IsMatch(version);

    public static string? Href(string kind, string? value, bool verified)
    {
        if (!verified || string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl)) return null;
        if (kind == "PHONE_CALL") return Phone().IsMatch(value) ? "tel:" + value : null;
        if (kind == "EMAIL") return value.Length <= 254 && !value.Any(c => char.IsWhiteSpace(c) || c is '?' or '&' or '#' or '%') && new EmailAddressAttribute().IsValid(value)
            ? "mailto:" + value : null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme != "https" || !string.IsNullOrEmpty(url.UserInfo)
            || !url.IsDefaultPort || !string.IsNullOrEmpty(url.Fragment)) return null;
        if (kind == "ZALO") return url.Host == "zalo.me" && url.AbsolutePath is not "/" ? url.AbsoluteUri : null;
        if (kind == "DIRECTIONS")
        {
            if (url.Host != "www.google.com" || url.AbsolutePath is not ("/maps/dir/" or "/maps/dir")) return null;
            var pairs = url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Split('=', 2)).ToArray();
            if (pairs.Any(x => x.Length != 2) || pairs.Select(x => x[0]).Distinct(StringComparer.Ordinal).Count() != pairs.Length) return null;
            var q = pairs.ToDictionary(x => x[0], x => Uri.UnescapeDataString(x[1].Replace('+', ' ')), StringComparer.Ordinal);
            return q.Values.All(x => x.Length <= 500 && !x.Any(char.IsControl)) && q.GetValueOrDefault("api") == "1" && !string.IsNullOrWhiteSpace(q.GetValueOrDefault("destination"))
                && q.Keys.All(x => x is "api" or "destination" or "destination_place_id" or "travelmode") ? url.AbsoluteUri : null;
        }
        return null;
    }

    public static HotelInformation? Present(HotelProfileSetting? row, PublicContentApproval approval, bool development)
    {
        if (row is null || string.IsNullOrWhiteSpace(approval.ApprovalRecord) || !Matches(row, approval.Profile)
            || approval.AssumedDevelopmentProfile && !development) return null;
        // Placeholder links are explicitly permitted for Human's Development-only UAT,
        // without being misreported as externally verified destinations or exposed in Production.
        string? Link(string kind, string? value) => Href(kind, value,
            approval.VerifiedDestinations.Contains(kind, StringComparer.Ordinal)
            || (development && approval.AssumedDevelopmentProfile && approval.DevelopmentDestinations.Contains(kind, StringComparer.Ordinal)));
        var phone = Link("PHONE_CALL", row.HotlinePhone); var email = Link("EMAIL", row.SupportEmail);
        return new(row.HotelName, row.AddressText, row.OpeningHoursText, row.StandardCheckInTime, row.StandardCheckOutTime,
            phone is null ? null : row.HotlinePhone, email is null ? null : row.SupportEmail, phone, email,
            Link("ZALO", row.ZaloContactUrl), Link("DIRECTIONS", row.GoogleMapsDirectionsUrl));
    }
    [GeneratedRegex("^[A-Z0-9_]+\\z", RegexOptions.CultureInvariant)] private static partial Regex PolicyCode();
    [GeneratedRegex("^[A-Za-z0-9.-]+\\z", RegexOptions.CultureInvariant)] private static partial Regex Version();
    [GeneratedRegex("^\\+?[0-9]{8,15}\\z", RegexOptions.CultureInvariant)] private static partial Regex Phone();
}
