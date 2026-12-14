using System.Security.Cryptography;
using System.Text;

namespace PetHotel.Infrastructure.Application.Pets;

public static class PetRules
{
    public const int CodeAttempts = 3;
    public static DateOnly BusinessDay(DateTimeOffset utc) => DateOnly.FromDateTime(utc.ToOffset(TimeSpan.FromHours(7)).DateTime);
    public static string? Text(string? input, int max, bool required = false)
    {
        if (input?.Any(char.IsControl) == true) return null;
        var value = input?.Trim();
        return string.IsNullOrEmpty(value) ? (required ? null : "")
            : value.Length > max || value.Any(char.IsControl) ? null : value;
    }
    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static string NormalizedName(string name) => name.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    public static bool Phone(string? input, bool required, out string? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(input)) return !required;
        if (input.Length > 40 || input.Any(c => !(char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')' or '.'))) return false;
        var compact = new string(input.Where(c => c is not (' ' or '-' or '(' or ')' or '.')).ToArray());
        var digits = compact.StartsWith('+') ? compact[1..] : compact;
        if (digits.Length is < 8 or > 15 || digits.Any(c => !char.IsAsciiDigit(c))) return false;
        value = compact;
        return true;
    }
    public static IReadOnlyDictionary<string, string> Validate(PetInput input, DateOnly today)
    {
        var e = new Dictionary<string, string>();
        if (Text(input.Name, 100, true) is null || NormalizedName(input.Name ?? "").Length > 100) e["Name"] = "Nhập tên của bé từ 1 đến 100 ký tự.";
        if (input.Species is not ("DOG" or "CAT")) e["Species"] = "Chọn Chó hoặc Mèo.";
        if (input.Sex is not ("MALE" or "FEMALE" or "UNKNOWN")) e["Sex"] = "Chọn giới tính hợp lệ.";
        if (input.WeightKg is not (> 0 and <= 150) || decimal.Round(input.WeightKg ?? 0, 2) != input.WeightKg) e["WeightKg"] = "Cân nặng phải lớn hơn 0, tối đa 150 kg và có tối đa hai chữ số thập phân.";
        if (input.BirthDate > today) e["BirthDate"] = "Ngày sinh không được sau ngày hôm nay.";
        if (input.EstimatedAgeMonths < 0) e["EstimatedAgeMonths"] = "Tuổi ước tính không được âm.";
        if (input.BirthDate.HasValue && input.EstimatedAgeMonths.HasValue) e["EstimatedAgeMonths"] = "Chỉ nhập ngày sinh hoặc tuổi ước tính.";
        foreach (var (key, value, max) in new[] { ("Breed", input.Breed, 100), ("CoatColor", input.CoatColor, 80), ("MicrochipNumber", input.MicrochipNumber, 50) })
            if (Text(value, max) is null) e[key] = $"Thông tin không được quá {max} ký tự hoặc chứa ký tự điều khiển.";
        return e;
    }
    public static IReadOnlyDictionary<string, string> Validate(ContactInput input)
    {
        var e = new Dictionary<string, string>();
        if (Text(input.FullName, 150, true) is null) e["FullName"] = "Nhập họ tên từ 1 đến 150 ký tự.";
        if (Text(input.Relationship, 80, true) is null) e["Relationship"] = "Nhập mối quan hệ từ 1 đến 80 ký tự.";
        if (!Phone(input.PhoneNumber, true, out _)) e["PhoneNumber"] = "Số điện thoại gồm 8–15 chữ số, có thể bắt đầu bằng +.";
        if (!Phone(input.AlternatePhone, false, out _)) e["AlternatePhone"] = "Số dự phòng gồm 8–15 chữ số, có thể bắt đầu bằng +.";
        // Multiline notes are valid text; other control characters are not.
        if (input.Notes is { Length: > 500 } || input.Notes?.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) == true) e["Notes"] = "Ghi chú tối đa 500 ký tự.";
        return e;
    }
    public static string Version(byte[] bytes) => Convert.ToBase64String(bytes);
    public static bool SameVersion(string? value, byte[] bytes)
    {
        if (bytes.Length != 8 || string.IsNullOrWhiteSpace(value)) return false;
        Span<byte> decoded = stackalloc byte[8];
        return Convert.TryFromBase64String(value, decoded, out var n) && n == 8 && CryptographicOperations.FixedTimeEquals(decoded, bytes);
    }
    public static bool SameStamp(string? a, string? b) => a is not null && b is not null
        && CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
    public static bool Reason(PetActor actor) => Text(actor.Reason, 500, true) is not null;
    public static bool Code(string? code) => code is { Length: > 0 and <= 32 } && code.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
    public static bool ExactCode(string? code) => code is { Length: > 0 and <= 32 } && code == code.Trim()
        && !code.Any(char.IsControl) && !code.Contains('%') && !code.Contains('*');
    public static string Readiness(bool active, Guid? preference, bool valid) => !active ? "ARCHIVED" : preference is null ? "MISSING_CONTACT" : valid ? "CONTACT_READY" : "INVALID_CONTACT";
}
