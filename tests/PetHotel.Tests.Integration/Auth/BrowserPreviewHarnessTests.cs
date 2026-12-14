using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace PetHotel.Tests.Integration.Auth;

public sealed class BrowserPreviewFactAttribute : FactAttribute
{
    public BrowserPreviewFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("AUTH_UI_PREVIEW") != "enabled")
            Skip = "Explicit opt-in: loopback browser preview with a fake account port, never a SQL acceptance test.";
    }
}

public sealed class BrowserPreviewHarnessTests
{
    [BrowserPreviewFact]
    public async Task ServeIsolatedAuthUiForBrowserVerification()
    {
        var output = Environment.GetEnvironmentVariable("AUTH_UI_PREVIEW_DIRECTORY");
        Assert.True(output is not null && Path.IsPathFullyQualified(output), "An external preview evidence directory is required.");
        Assert.True(Directory.Exists(output), "Create the external preview directory before opting in.");
        var endpointFile = Path.Combine(output!, "preview-endpoint.txt");
        var stopFile = Path.Combine(output!, "preview-stop.txt");
        var temporaryRoot = Path.GetFullPath(Path.GetTempPath());
        var keys = Path.Combine(temporaryRoot, "pethotel-auth-preview-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(keys);
        try
        {
            await using var host = new AuthHost(services => services.AddDataProtection()
                .SetApplicationName("PetHotel.Auth.BrowserPreview")
                .PersistKeysToFileSystem(new DirectoryInfo(keys)));
            var role = Environment.GetEnvironmentVariable("AUTH_UI_PREVIEW_ROLE") ?? "CUSTOMER";
            Assert.Contains(role, new[] { "CUSTOMER", "STAFF", "ADMIN" });
            host.Accounts.User = host.Accounts.User with { Role = role };
            host.UseKestrel(0);
            host.StartServer();
            await File.WriteAllTextAsync(endpointFile, host.ClientOptions.BaseAddress.AbsoluteUri);
            var deadline = DateTimeOffset.UtcNow.AddHours(1);
            while (!File.Exists(stopFile) && DateTimeOffset.UtcNow < deadline)
                await Task.Delay(250);
            Assert.True(File.Exists(stopFile), "Browser preview exceeded its bounded run window.");
        }
        finally
        {
            var target = Path.GetFullPath(keys);
            if (target.StartsWith(temporaryRoot, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(target).StartsWith("pethotel-auth-preview-", StringComparison.Ordinal)
                && new DirectoryInfo(target).LinkTarget is null)
                Directory.Delete(target, recursive: true);
        }
    }
}
