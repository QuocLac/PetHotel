using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Persistence;

namespace PetHotel.Web.Security.Hosting;

// Local cloudflared connector only. Never enable this profile for Development or Production.
internal static class PublicStaging
{
    internal const string Host = "mypet.id.vn";
    internal const string Origin = "https://mypet.id.vn";

    internal static void Configure(WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsStaging()) return;
        var cfg = builder.Configuration;
        if (!cfg.GetValue<bool>("PublicStaging:Enabled"))
            throw new InvalidOperationException("Explicit PublicStaging:Enabled is required.");
        if (cfg.GetValue<bool>("ForwardedHeaders_Enabled") ||
            string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_FORWARDEDHEADERS_ENABLED"), "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Environment.GetEnvironmentVariable("DOTNET_FORWARDEDHEADERS_ENABLED"), "true", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Automatic unrestricted forwarded headers must be disabled.");
        if (cfg.GetSection("Kestrel:Endpoints").GetChildren().Any())
            throw new InvalidOperationException("Staging must bind only to its configured loopback endpoint.");

        // The local staging launcher runs from build output (dotnet run), not publish output.
        // Load the static-web-assets manifest only for this explicitly enabled Staging profile.
        builder.WebHost.UseStaticWebAssets();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 8081));
        cfg["AllowedHosts"] = Host + ";127.0.0.1;localhost";
        cfg["Email:PublicBaseUrl"] = Origin;
        // Never expose a real bank account on the public integration-test site.
        cfg["Payments:ManualTransfer:Verified"] = "false";
        cfg["Payments:VnPay:ReturnUrl"] = Origin + "/Payments/VnPay/Return";

        // Paths must be provisioned outside the application and must not be reused from Development.
        var roots = new[] { "DataProtection:KeysDirectory", "Uploads:AvatarRoot",
            "Uploads:PetMediaRoot", "Uploads:RoomCatalogRoot" };
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in roots)
        {
            var value = cfg[key];
            if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
                throw new InvalidOperationException("Configure a separate absolute Staging path: " + key);
            var path = Path.GetFullPath(value);
            var relative = Path.GetRelativePath(builder.Environment.ContentRootPath, path);
            var dir = new DirectoryInfo(path);
            if (!dir.Exists || dir.LinkTarget is not null || !paths.Add(path) ||
                !(relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    Path.IsPathFullyQualified(relative)))
                throw new InvalidOperationException("Staging paths must be distinct, pre-provisioned directories outside the application.");
        }

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardedForHeaderName = "CF-Connecting-IP";
            options.ForwardLimit = 1;
            options.RequireHeaderSymmetry = true;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            options.KnownProxies.Add(IPAddress.Loopback);
        });
    }

    internal static void Use(WebApplication app)
    {
        // Must precede HTTPS, authentication, rate limiting and route handling.
        app.UseForwardedHeaders();
        app.Use(async (context, next) =>
        {
            var host = context.Request.Host;
            var localHealth = (host.Host == "127.0.0.1" || host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) &&
                context.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip) &&
                (context.Request.Path == "/health/live" || context.Request.Path == "/health/ready");
            if (!localHealth)
            {
                if (!host.Host.Equals(Host, StringComparison.OrdinalIgnoreCase) || host.Port is not (null or 443))
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    return;
                }
                if (!context.Request.IsHttps)
                {
                    context.Response.Redirect(Origin + context.Request.PathBase + context.Request.Path +
                        context.Request.QueryString, permanent: false, preserveMethod: true);
                    return;
                }
                // This is an integration-test site, not a public production service.
                context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                context.Response.OnStarting(() =>
                {
                    if (!context.Response.Headers.ContainsKey("Cache-Control"))
                        context.Response.Headers.CacheControl = "no-store";
                    return Task.CompletedTask;
                });
            }
            await next(context);
        });
    }

    internal static async Task VerifyDatabase(WebApplication app)
    {
        // A public process must not start against a development database or a privileged login.
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.OpenConnectionAsync();
        try
        {
            if (!await StagingDatabaseIdentity.IsApproved(db))
                throw new InvalidOperationException("Staging runtime database identity or permissions are unsafe.");
            if ((await db.Database.GetPendingMigrationsAsync()).Any() ||
                !await db.BootstrapStates.AnyAsync(x => x.Id == 1 && x.Version == "OPS-01"))
                throw new InvalidOperationException("Staging schema is not ready. Human must apply migrations first.");
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }

    internal static void LogRelease(WebApplication app)
    {
        var version = typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("MyPet.Staging.Startup")
            .LogInformation("MyPet Staging application version {Version}", version ?? "unknown");
    }
}
