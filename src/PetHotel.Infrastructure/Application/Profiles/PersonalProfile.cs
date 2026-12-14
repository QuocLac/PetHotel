using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PetHotel.Infrastructure.Application.Profiles;

public sealed record ProfileActor(Guid Id, string Stamp, string Role, string Ip = "", string Correlation = "");
public sealed record EmploymentInfo(string StaffCode, string? JobTitle, DateOnly? HiredDate, bool IsActiveDuty);
public sealed record OwnProfile(string FullName, string Email, string? PhoneNumber, string Role, string Status,
    DateTime CreatedAtUtc, DateTime? LastLoginAtUtc, bool HasAvatar, EmploymentInfo? Employment,
    string PersonalVersionDigest, string AvatarVersionDigest);
public sealed record PersonalProfileUpdate(string? FullName, string? PhoneNumber, string ExpectedVersionDigest);
public sealed record ProfileResult(int Status, string Message);
public interface IPersonalProfileService
{
    Task<OwnProfile?> Read(ProfileActor actor, CancellationToken ct = default);
    Task<ProfileResult> Update(ProfileActor actor, PersonalProfileUpdate input, CancellationToken ct = default);
}

public static class PersonalProfileRules
{
    public static bool Internal(string role) => role is "STAFF" or "ADMIN";
    public static string? Name(string? input)
    {
        if (input is null || input.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)) return null;
        try
        {
            var value = input.Normalize(NormalizationForm.FormC).Trim();
            return value.Length is >= 1 and <= 150 ? value : null;
        }
        catch (ArgumentException) { return null; }
    }
    public static bool Phone(string? input, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(input)) return true;
        var value = new string(input.Where(c => c is not (' ' or '-' or '(' or ')' or '.')).ToArray());
        var digits = value.StartsWith('+') ? value.AsSpan(1) : value.AsSpan();
        if (digits.Length is < 8 or > 15 || digits.IndexOfAnyExcept("0123456789") >= 0) return false;
        normalized = value;
        return true;
    }
    public static string Version(string? stamp, Guid? employmentId, DateTime? updated, string? staffCode) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{stamp}|{employmentId:D}|{updated?.Ticks}|{staffCode}")));
}
