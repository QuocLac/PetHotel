using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Integrations.Mailtrap;
using PetHotel.Infrastructure.Persistence.Email;

namespace PetHotel.Web.Services.Email;

public sealed class ProtectedEmailQueue(IDataProtectionProvider keys, MailtrapOptions settings) : IAuthEmailQueue
{
    private IDataProtector Protector => keys.CreateProtector("PetHotel.Email.AuthToken.v1");
    public bool Enabled => settings.Configured;
    public string EnvironmentMode => settings.EnvironmentMode;
    public string Protect(string token) => Protector.Protect(token);
    internal string Unprotect(string protectedToken) => Protector.Unprotect(protectedToken);
}

public sealed class EmailDispatchWorker(IServiceScopeFactory scopes, ProtectedEmailQueue queue, MailtrapSmtpTransport transport,
    IConfiguration configuration, TimeProvider clock, ILogger<EmailDispatchWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabledSince = configuration.GetValue<DateTimeOffset?>("Email:Mailtrap:OperationalNotificationsFromUtc")?.UtcDateTime
            ?? new DateTime(2026, 11, 25, 14, 1, 22, DateTimeKind.Utc);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(8), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var outbox = scope.ServiceProvider.GetRequiredService<SqlEmailOutbox>();
                await outbox.QueueCommittedNotices(enabledSince, stoppingToken, queue.EnvironmentMode);
                for (var count = 0; count < 10; count++)
                {
                    var entry = await outbox.Claim(stoppingToken, queue.EnvironmentMode, enabledSince);
                    if (entry is null) break;
                    await Dispatch(outbox, entry, stoppingToken);
                }
            }
            catch (Exception ex) when (ex is DbUpdateException or Microsoft.Data.SqlClient.SqlException)
            {
                logger.LogWarning("MAILTRAP_OUTBOX_STORAGE_UNAVAILABLE");
            }
        }
    }

    private async Task Dispatch(SqlEmailOutbox outbox, EmailDispatchLog entry, CancellationToken stoppingToken)
    {
        if (!await outbox.CanSendReviewNotice(entry, stoppingToken))
        { await outbox.Suppress(entry, stoppingToken); return; }
        var sent = false;
        var retryable = false;
        try
        {
            var (text, html) = Render(entry);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(18));
            await transport.Send(entry.RecipientEmail, entry.Subject, text, html, entry.Id.ToString("N"), deadline.Token);
            sent = true;
            logger.LogInformation("Mailtrap accepted MyPet template {Template} in {Mode}", entry.TemplateCode, entry.EnvironmentMode);
        }
        catch (SmtpException ex)
        {
            retryable = ex.StatusCode is SmtpStatusCode.ServiceNotAvailable or SmtpStatusCode.MailboxBusy or
                SmtpStatusCode.InsufficientStorage or SmtpStatusCode.LocalErrorInProcessing;
            logger.LogWarning("Mailtrap SMTP error {Status} for {Template} in {Mode}",
                ex.StatusCode, entry.TemplateCode, entry.EnvironmentMode);
        }
        catch (Exception ex) when (ex is OperationCanceledException && !stoppingToken.IsCancellationRequested ||
            ex is FormatException or InvalidOperationException or System.Security.Cryptography.CryptographicException)
        {
            logger.LogWarning("Mailtrap dispatch interrupted by {ErrorType} for {Template} in {Mode}",
                ex.GetType().Name, entry.TemplateCode, entry.EnvironmentMode);
        }
        await outbox.Complete(entry, sent, retryable, stoppingToken);
    }

    private (string Text, string Html) Render(EmailDispatchLog entry)
    {
        var (path, action) = entry.TemplateCode switch
        {
            "AUTH_CONFIRM_EMAIL" => ($"/Account/ConfirmEmail?id={entry.RecipientUserId:D}#token={EncodeToken(entry)}", "Xác thực email"),
            "AUTH_PASSWORD_RESET" => ($"/Account/ResetPassword#email={Uri.EscapeDataString(entry.RecipientEmail)}&token={EncodeToken(entry)}", "Đặt lại mật khẩu"),
            _ when Guid.TryParse(entry.RelatedEntityId, out var supportId) && entry.RelatedEntityType == "SUPPORT_REQUEST" => ($"/Customer/Support/{supportId:D}", "Mở hội thoại hỗ trợ"),
            _ when Guid.TryParse(entry.RelatedEntityId, out var reviewId) && entry.RelatedEntityType is "REVIEW_STAY" or "REVIEW_SPA" => ($"/Customer/Reviews/{(entry.RelatedEntityType == "REVIEW_SPA" ? "spa" : "stay")}/{reviewId:D}", "Xem đánh giá dịch vụ"),
            _ when Guid.TryParse(entry.RelatedEntityId, out var id) && entry.RelatedEntityType == "GROOMING" => ($"/Customer/Grooming/{id:D}", "Xem lịch Spa"),
            _ when Guid.TryParse(entry.RelatedEntityId, out var id) && entry.RelatedEntityType == "BOOKING" => ($"/Customer/Bookings/{id:D}", "Xem kỳ lưu trú"),
            _ => ("/Customer/Notifications", "Xem thông báo")
        };
        var link = PublicOrigin() + path;
        var info = entry.TemplateCode.StartsWith("AUTH_", StringComparison.Ordinal)
            ? "Liên kết có thời hạn. Nếu bạn không gửi yêu cầu này, bạn có thể bỏ qua thư."
            : "Đăng nhập MyPet để xem chi tiết cập nhật của bạn.";
        var text = $"MyPet · {entry.Subject}{Environment.NewLine}{info}{Environment.NewLine}{action}{Environment.NewLine}{link}";
        var html = $"""
            <!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
            <body style="margin:0;background:#f5f1e9;color:#231f17;font-family:Arial,sans-serif">
            <main style="margin:auto;max-width:560px;padding:24px">
            <p style="color:#42604b;font-weight:bold">MyPet</p><h1>{WebUtility.HtmlEncode(entry.Subject)}</h1>
            <p>{WebUtility.HtmlEncode(info)}</p>
            <p><a style="display:inline-block;padding:13px 20px;border-radius:8px;background:#17443c;color:#fff;font-weight:bold;text-decoration:none" href="{WebUtility.HtmlEncode(link)}">{WebUtility.HtmlEncode(action)}</a></p>
            </main></body></html>
            """;
        return (text, html);
    }

    private string PublicOrigin()
    {
        var configured = configuration["Email:PublicBaseUrl"] ?? "https://localhost:7204";
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var origin) || origin.Scheme != Uri.UriSchemeHttps ||
            origin.UserInfo.Length > 0 || origin.AbsolutePath != "/" || origin.Query.Length > 0 || origin.Fragment.Length > 0)
            throw new InvalidOperationException("Configure a trusted HTTPS email origin.");
        return origin.GetLeftPart(UriPartial.Authority);
    }

    private string EncodeToken(EmailDispatchLog entry) =>
        Uri.EscapeDataString(queue.Unprotect(entry.ProtectedToken ?? throw new InvalidOperationException("No token.")));
}
