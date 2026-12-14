using System.Net;
using System.Net.Mail;
using System.Text;

namespace PetHotel.Infrastructure.Integrations.Mailtrap;

public sealed class MailtrapSmtpTransport(MailtrapOptions options)
{
    public async Task Send(string recipient, string subject, string text, string html, string messageId, CancellationToken ct)
    {
        if (!options.Configured || !options.AllowsRecipient(recipient))
            throw new InvalidOperationException("Mailtrap transport or authorized test recipient is unavailable.");
        using var message = new MailMessage(options.FromAddress ?? "no-reply@mypet.example", recipient)
        {
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            Body = text,
            BodyEncoding = Encoding.UTF8
        };
        message.Headers.Add("Message-ID", $"<{messageId}@{(options.LiveConfigured ? "mypet.id.vn" : "mypet.example")}>");
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, "text/html"));
        using var client = new SmtpClient(options.Host!, options.Port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(options.Username, options.Password)
        };
        await client.SendMailAsync(message, ct);
    }
}
