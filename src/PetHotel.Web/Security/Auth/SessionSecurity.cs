using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Auth;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Integrations.Email;

namespace PetHotel.Web.Security.Auth;

public static class SessionSecurity
{
    public const string Scheme = "PetHotel.Auth", Origin = "ph_orig_auth_utc", Stamp = "ph_security_stamp";
    private static readonly object Outage = new();
    public static bool Unavailable(Exception e) => e is SqlException or DbUpdateException or TimeoutException or AuthUnavailableException
        || e.InnerException is not null && Unavailable(e.InnerException);

    public static void Configure(WebApplicationBuilder builder)
    {
        var s = builder.Services;
        var dp = s.AddDataProtection().SetApplicationName(builder.Environment.IsStaging() ? "PetHotel.Staging" : "PetHotel");
        var path = builder.Configuration["DataProtection:KeysDirectory"] ?? (Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true" ? "/var/lib/pethotel/dpkeys" : null);
        if (Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true" &&
            (path != "/var/lib/pethotel/dpkeys" || Environment.UserName == "root"))
            throw new InvalidOperationException("Configure a non-root AUTH key directory at /var/lib/pethotel/dpkeys.");
        if (!string.IsNullOrEmpty(path))
        {
            var dir = new DirectoryInfo(path);
            if (!dir.Exists || dir.LinkTarget != null || (OperatingSystem.IsLinux() && File.GetUnixFileMode(path) != (UnixFileMode)448))
                throw new InvalidOperationException("Auth key directory must be private, writable and pre-provisioned (0700 on Linux).");
            var probe = Path.Combine(dir.FullName, Guid.NewGuid().ToString("N"));
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            dp.PersistKeysToFileSystem(dir);
            if (builder.Environment.IsStaging() && OperatingSystem.IsWindows()) dp.ProtectKeysWithDpapi();
        }
        s.AddSingleton<AuthFingerprint>(sp =>
        {
            var cfg = sp.GetRequiredService<IConfiguration>();
            var version = cfg["Auth:IpHashKeyVersion"];
            if (version is not { Length: > 0 and <= 16 } || !Convert.TryFromBase64String(cfg["Auth:IpHashKey"] ?? "", new byte[128], out var n) || n < 32)
                throw new InvalidOperationException("Configure Auth:IpHashKey (base64, 32–128 bytes) and Auth:IpHashKeyVersion.");
            return new(Convert.FromBase64String(cfg["Auth:IpHashKey"]!), version);
        });
        s.AddSingleton(TimeProvider.System);
        s.AddSingleton<Admission>();
        s.AddSingleton(new DummyPassword(new PasswordHasher<ApplicationUser>()));
        // Public environments require verified customer email even when mail is unavailable.
        // Local Development without an email provider keeps its existing offline workflow.
        s.AddSingleton(new EmailVerificationPolicy(!builder.Environment.IsDevelopment()));
        s.AddScoped<SqlAccountAccess>();
        s.AddScoped<IAccountAccess>(sp => sp.GetRequiredService<SqlAccountAccess>());
        GoogleAuthentication.Configure(builder);
        var email = builder.Configuration.GetSection("Email:Mailtrap")
            .Get<PetHotel.Infrastructure.Integrations.Mailtrap.MailtrapOptions>() ?? new();
        if (email.EnableLiveSending && (!builder.Environment.IsStaging() || !email.LiveConfigured ||
            builder.Configuration.GetValue<DateTimeOffset?>("Email:Mailtrap:OperationalNotificationsFromUtc") is not { } enabledSince ||
            enabledSince > DateTimeOffset.UtcNow))
            throw new InvalidOperationException("Live Mailtrap requires the explicit staging sender, authorized test recipients and activation time.");
        s.AddSingleton(email);
        if (email.Configured)
        {
            s.AddSingleton<PetHotel.Web.Services.Email.ProtectedEmailQueue>();
            s.AddSingleton<IAuthEmailQueue>(sp => sp.GetRequiredService<PetHotel.Web.Services.Email.ProtectedEmailQueue>());
            s.AddSingleton<PetHotel.Infrastructure.Integrations.Mailtrap.MailtrapSmtpTransport>();
            s.AddScoped<PetHotel.Infrastructure.Persistence.Email.SqlEmailOutbox>();
            s.AddHostedService<PetHotel.Web.Services.Email.EmailDispatchWorker>();
        }
        s.AddSingleton<IEmailSenderPort, FallbackResetDelivery>();
        s.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
        s.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromMinutes(30));
        s.AddAuthentication(Scheme).AddCookie(Scheme, o =>
        {
            o.Cookie.Name = Scheme; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = builder.Environment.IsStaging() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest; o.Cookie.MaxAge = null;
            o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/AccessDenied";
            o.SlidingExpiration = false; o.ExpireTimeSpan = TimeSpan.FromHours(8);
            o.Events.OnValidatePrincipal = Validate;
        });
    }
    public static async Task Issue(HttpContext h, SessionUser user, bool persistent, DateTimeOffset now)
    {
        now = DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds());
        var identity = new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,user.Id.ToString()),new Claim(ClaimTypes.Name,user.Name),
            new Claim(ClaimTypes.Role,user.Role),new Claim(Stamp,user.Stamp),new Claim(Origin,now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))}, Scheme);
        await h.SignInAsync(Scheme, new ClaimsPrincipal(identity), new() { IssuedUtc = now, ExpiresUtc = now.AddHours(8), IsPersistent = persistent, AllowRefresh = false });
    }
    private static async Task Validate(CookieValidatePrincipalContext c)
    {
        c.ShouldRenew = false;
        var h = c.HttpContext; var p = c.Principal!;
        var now = h.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        if (!Guid.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !long.TryParse(p.FindFirstValue(Origin), out var start) || start < 0 || start > now.ToUnixTimeSeconds()
            || now.ToUnixTimeSeconds() - start >= 43200 || c.Properties.IssuedUtc is not { } issued || c.Properties.ExpiresUtc is not { } expires)
        { c.RejectPrincipal(); await h.SignOutAsync(Scheme); return; }
        bool valid;
        try { valid = await h.RequestServices.GetRequiredService<IAccountAccess>().Current(id, p.FindFirstValue(Stamp) ?? "", h.RequestAborted); }
        catch (Exception e) when (Unavailable(e)) { h.Items[Outage] = p; c.RejectPrincipal(); return; }
        if (!valid) { c.RejectPrincipal(); await h.SignOutAsync(Scheme); return; }
        if (h.Request.Path.StartsWithSegments("/Account/Logout") || HttpMethods.IsPost(h.Request.Method) &&
            Admission.Action(h) is "Login" or "Register" or "ForgotPassword" or "ResetPassword" or "Logout") return;
        if (now - issued > expires - now)
        {
            c.Properties.IssuedUtc = now;
            var cap = DateTimeOffset.FromUnixTimeSeconds(start).AddHours(12);
            c.Properties.ExpiresUtc = now.AddHours(8) < cap ? now.AddHours(8) : cap;
            await h.SignInAsync(Scheme, p, c.Properties);
        }
    }
    public static async Task OutageBoundary(HttpContext h, RequestDelegate next)
    {
        if (h.Items[Outage] is not ClaimsPrincipal snapshot) { await next(h); return; }
        if (!HttpMethods.IsPost(h.Request.Method) || !string.Equals(h.Request.Path.Value, "/Account/Logout", StringComparison.OrdinalIgnoreCase) || Admission.Action(h) != "Logout")
        { h.Response.StatusCode = 503; return; }
        try
        {
            h.User = snapshot;
            await h.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(h);
            await h.SignOutAsync(Scheme);
            h.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Account").LogWarning("AUTH_LOGOUT_AUDIT_SKIPPED_DB_OUTAGE");
            h.Response.Redirect("/Account/Login");
        }
        catch (AntiforgeryValidationException) { h.Response.StatusCode = 400; }
        finally { h.User = new(new ClaimsIdentity()); }
    }
}
