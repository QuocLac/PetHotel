using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Web.Security.Auth;
using PetHotel.Infrastructure.Application.Admin;

namespace PetHotel.Web.Security.Admin;

/// <summary>
/// Direct non-ADMIN requests to /Admin are 403, not just hidden by navigation.
/// Records a separate denial event and fails closed when SQL/audit is unavailable.
/// The normal authorization middleware still challenges anonymous requests.
/// </summary>
public static class AdminAccessBoundary
{
    public static async Task Invoke(HttpContext context, RequestDelegate next)
    {
        if (!context.Request.Path.StartsWithSegments("/Admin"))
        {
            await next(context);
            return;
        }
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await context.ChallengeAsync(SessionSecurity.Scheme);
            return;
        }

        try
        {
            if (context.User.IsInRole("ADMIN"))
            {
                var actor = new AdminActor(Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId) ? currentId : Guid.Empty,
                    context.User.FindFirstValue(SessionSecurity.Stamp) ?? "", Admission.Address(context), context.TraceIdentifier);
                if (await context.RequestServices.GetRequiredService<IAdminService>().IsAdmin(actor, context.RequestAborted))
                {
                    try { await next(context); if(context.Response.StatusCode is 500 or 503)await UnavailablePage(context); return; }
                    catch (AdminDeniedException) { /* Revoked between boundary and query: record denial below. */ }
                }
            }
            var db = context.RequestServices.GetRequiredService<AppDbContext>();
            var fingerprint = context.RequestServices.GetRequiredService<AuthFingerprint>();
            var clock = context.RequestServices.GetRequiredService<TimeProvider>();
            var actorId = Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? id : (Guid?)null;
            var correlation = context.TraceIdentifier;
            db.AuditLogs.Add(new AuditLog
            {
                OccurredAtUtc = clock.GetUtcNow().UtcDateTime,
                ActorUserId = actorId,
                ActorType = "USER",
                ActorRoleSnapshot = context.User.FindFirstValue(ClaimTypes.Role),
                ActionCode = "AUTHZ_ADMIN_ACCESS_DENIED",
                EntityType = "AdminRoute",
                EntityId = "/Admin",
                Summary = "Denied non-ADMIN request to administrative route.",
                CorrelationId = correlation.Length <= 64 ? correlation : correlation[..64],
                IpAddressHash = fingerprint.Hash(Admission.Address(context)),
                IpHashKeyVersion = fingerprint.Version
            });
            await db.SaveChangesAsync(context.RequestAborted);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
        catch (Exception ex) when (SessionSecurity.Unavailable(ex) || ex is DbUpdateException)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await UnavailablePage(context);
        }
    }
    private static async Task UnavailablePage(HttpContext context)
    {
        if(context.Response.HasStarted)return;
        if(context.Response.StatusCode==503)context.Response.Headers.RetryAfter="5";
        context.Response.ContentType="text/html; charset=utf-8";
        var retry = new[]
        {
            ("/Admin/Analytics", "Tải lại báo cáo"), ("/Admin/OperatingResults", "Tải lại kết quả kinh doanh"),
            ("/Admin/OperatingCosts", "Tải lại sổ chi phí"), ("/Admin/BusinessPricing", "Tải lại biểu giá và chương trình"),
            ("/Admin/Inventory", "Tải lại cấu hình phòng"), ("/Admin/Pricing", "Tải lại biểu giá")
        };
        var (target, label) = retry.FirstOrDefault(x => context.Request.Path.StartsWithSegments(x.Item1));
        target ??= "/Admin/Users";
        label ??= "Tải lại danh sách tài khoản";
        await context.Response.WriteAsync("""
            <!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>MyPet — Tạm thời chưa thể xử lý</title><link rel="stylesheet" href="/fonts/mypet/mypet-fonts.css"><link rel="stylesheet" href="/css/admin.css"></head><body><main class="adm-page adm-service-error"><h1>Tạm thời chưa thể xử lý yêu cầu</h1><p role="alert">Kết nối hoặc giao dịch chưa hoàn tất. Vui lòng tải lại dữ liệu trước khi thử thao tác lại.</p><a href="/Admin/Users">Tải lại danh sách tài khoản</a><p>Không gửi lại biểu mẫu cũ khi chưa kiểm tra kết quả.</p></main></body></html>
            """.Replace("href=\"/Admin/Users\">Tải lại danh sách tài khoản",$"href=\"{target}\">{label}",StringComparison.Ordinal));
    }
}
