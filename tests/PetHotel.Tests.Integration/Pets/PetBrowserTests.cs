using System.Text.Json;

namespace PetHotel.Tests.Integration.Pets;

public sealed class PetBrowserPreviewFactAttribute : FactAttribute
{
    public PetBrowserPreviewFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("PET001_BROWSER_PREVIEW") != "enabled")
            Skip = "Explicit native Kestrel/Razor component preview only; not SQL persistence or real Identity acceptance.";
    }
}
public sealed class PetBrowserTests
{
    [PetBrowserPreviewFact]
    public async Task NativeRazorComponentPreviewForPlaywrightMcp()
    {
        var output = Path.GetFullPath(Environment.GetEnvironmentVariable("PET001_BROWSER_OUTPUT") ?? throw new InvalidOperationException("External browser evidence directory required."));
        var taskRoot = Path.GetFullPath(@"D:\PetHotel\Dev\PET001-20261106");
        if (!output.StartsWith(taskRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Browser evidence must stay in external PET task workspace.");
        Directory.CreateDirectory(output);
        var fixtures = new List<PetComponentFixture>();
        var endpoints = new Dictionary<string,string>();
        try
        {
            foreach (var role in new[] { "CUSTOMER", "STAFF", "ADMIN" })
            {
                var f = new PetComponentFixture(role);
                fixtures.Add(f);
                f.Host.UseKestrel(0); f.Host.StartServer();
                endpoints.Add(role, f.Host.ClientOptions.BaseAddress.AbsoluteUri);
            }
            await File.WriteAllTextAsync(Path.Combine(output, "endpoints.json"), JsonSerializer.Serialize(new
            {
                mode = "COMPONENT_ONLY_NO_SQL", endpoints, petId = PetComponentService.PetId, ownerId = PetComponentService.OwnerId,
                contactId = PetComponentService.ContactId, workId = PetComponentService.WorkId
            }));
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(25));
            var receipt = Path.Combine(output, "browser-complete.txt");
            while (!File.Exists(receipt)) await Task.Delay(500, timeout.Token);
            Assert.Equal("PASS", (await File.ReadAllTextAsync(receipt, timeout.Token)).Trim());
        }
        finally { foreach (var f in fixtures) await f.DisposeAsync(); }
    }
}
