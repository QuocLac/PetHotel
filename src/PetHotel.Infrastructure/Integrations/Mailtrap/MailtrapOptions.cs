using System.Net.Mail;

namespace PetHotel.Infrastructure.Integrations.Mailtrap;

public sealed class MailtrapOptions
{
    public string? Environment { get; init; }
    public string? Host { get; init; }
    public int Port { get; init; }
    public string? Security { get; init; }
    public string? Username { get; init; }
    public string? Password { get; init; }
    public string? FromAddress { get; init; }
    // Live delivery is intentionally opt-in and limited to authorized staging testers.
    public bool EnableLiveSending { get; init; }
    public string[] AllowedLiveRecipients { get; init; } = [];

    private bool CredentialsConfigured => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
    private bool UsesStartTls => Security is { } security &&
        (security.Equals("STARTTLS", StringComparison.OrdinalIgnoreCase) ||
            security.Equals("TLS", StringComparison.OrdinalIgnoreCase));

    public bool SandboxConfigured => !EnableLiveSending &&
        string.Equals(Environment, "sandbox", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Host, "sandbox.smtp.mailtrap.io", StringComparison.OrdinalIgnoreCase) &&
        Port is 25 or 587 or 2525 && UsesStartTls && CredentialsConfigured;

    public bool LiveConfigured => EnableLiveSending &&
        string.Equals(Environment, "live", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Host, "live.smtp.mailtrap.io", StringComparison.OrdinalIgnoreCase) &&
        Port is 587 or 2525 && UsesStartTls && CredentialsConfigured &&
        string.Equals(FromAddress, "noreply@mypet.id.vn", StringComparison.OrdinalIgnoreCase) &&
        AllowedLiveRecipients is { Length: > 0 and <= 10 } &&
        AllowedLiveRecipients.All(address => MailAddress.TryCreate(address, out var parsed) &&
            string.Equals(address, parsed.Address, StringComparison.OrdinalIgnoreCase));

    public bool Configured => SandboxConfigured || LiveConfigured;
    public string EnvironmentMode => LiveConfigured ? "LIVE" : "SANDBOX";
    public bool AllowsRecipient(string recipient) => SandboxConfigured ||
        LiveConfigured && AllowedLiveRecipients.Contains(recipient, StringComparer.OrdinalIgnoreCase);
}
