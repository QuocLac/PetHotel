using PetHotel.Infrastructure.Integrations.Mailtrap;

namespace PetHotel.Tests.Unit.Integrations;

public sealed class MailtrapOptionsTests
{
    [Theory]
    [InlineData("Sandbox", "sandbox.smtp.mailtrap.io", "StartTls", true)]
    [InlineData("Production", "sandbox.smtp.mailtrap.io", "StartTls", false)]
    [InlineData("Sandbox", "live.smtp.mailtrap.io", "StartTls", false)]
    [InlineData("Sandbox", "sandbox.smtp.mailtrap.io", "None", false)]
    public void OnlySandboxTransportWithStartTlsCanBeEnabled(string mode, string host, string security, bool enabled)
    {
        var options = new MailtrapOptions
        {
            Environment = mode, Host = host, Security = security,
            Port = 587, Username = "fixture", Password = "fixture"
        };
        Assert.Equal(enabled, options.SandboxConfigured);
    }
    [Theory]
    [InlineData(false, "live.smtp.mailtrap.io", "noreply@mypet.id.vn", true, false)]
    [InlineData(true, "sandbox.smtp.mailtrap.io", "noreply@mypet.id.vn", true, false)]
    [InlineData(true, "live.smtp.mailtrap.io", "other@example.com", true, false)]
    [InlineData(true, "live.smtp.mailtrap.io", "noreply@mypet.id.vn", false, false)]
    [InlineData(true, "live.smtp.mailtrap.io", "noreply@mypet.id.vn", true, true)]
    public void LiveRequiresExplicitOptInAndAuthorizedRecipients(bool enabled, string host, string sender,
        bool hasRecipient, bool expected)
    {
        var options = new MailtrapOptions
        {
            Environment = "live", EnableLiveSending = enabled, Host = host,
            FromAddress = sender, Port = 587, Security = "STARTTLS",
            Username = "fixture", Password = "fixture",
            AllowedLiveRecipients = hasRecipient ? ["tester@example.com"] : []
        };
        Assert.Equal(expected, options.LiveConfigured);
        Assert.Equal(expected, options.AllowsRecipient("TESTER@example.com"));
        Assert.False(options.AllowsRecipient("other@example.com"));
        Assert.False(options.SandboxConfigured);
    }
}
