using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;

namespace PetHotel.Infrastructure.Application.Auth;

public sealed record PolicyText(string Code, string Version, string Title, string Body);
public sealed record Registration(string Email, string FullName, string? Phone, string Password,
    bool Privacy, string PrivacyVersion, bool Marketing, string? MarketingVersion);
public sealed record SessionUser(Guid Id, string Name, string Role, string Stamp);
public sealed record EmailVerificationPolicy(bool Required);
public sealed record AccountLoginResult(SessionUser? User, bool EmailVerificationRequired = false);
public interface IAccountAccess
{
    Task<List<PolicyText>> Policies(CancellationToken ct);
    Task<string?> Register(Registration input, string ip, CancellationToken ct);
    Task<SessionUser?> Login(string email, string password, string ip, CancellationToken ct);
    async Task<AccountLoginResult> LoginWithStatus(string email, string password, string ip, CancellationToken ct)
        => new(await Login(email, password, ip, ct));
    Task RequestEmailConfirmation(string email, CancellationToken ct) => Task.CompletedTask;
    Task<bool> Current(Guid id, string stamp, CancellationToken ct);
    Task Forgot(string email, string ip, CancellationToken ct);
    Task<bool> Reset(string email, string token, string password, string ip, CancellationToken ct);
    Task Logout(Guid id, string ip, CancellationToken ct);
}
public interface IEmailSenderPort
{
    void Capture(Guid id, string email, string token);
}
public static class Credentials
{
    public static string? Email(string? input)
    {
        var value = input?.Trim();
        if (value is not { Length: > 0 and <= 254 } || !new EmailAddressAttribute().IsValid(value)
            || value.Any(char.IsWhiteSpace) || value.Any(char.IsControl)) return null;
        var canonical = value.ToUpperInvariant();
        return canonical.Length <= 254 ? canonical : null;
    }

    public static bool Strong(string? value) => value is { Length: >= 8 and <= 128 }
        && value.Any(char.IsAsciiLetterUpper) && value.Any(char.IsAsciiLetterLower) && value.Any(char.IsAsciiDigit);
}

public sealed class AuthFingerprint(byte[] key, string version)
{
    public string Version { get; } = version;
    public string Hash(string value) => Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(value)));
}
