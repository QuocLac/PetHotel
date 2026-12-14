using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Areas.Customer.Controllers;
using StaffIntake = PetHotel.Web.Areas.Staff.Controllers.IntakeController;

namespace PetHotel.Tests.Integration.Pets;

public sealed class M2CareWebTests
{
    private static readonly Guid PetId = Guid.Parse("7eb91415-1677-4c67-aa61-000000000001");
    private static readonly Guid BookingId = Guid.Parse("7eb91415-1677-4c67-aa61-000000000002");
    private static readonly Guid ItemId = Guid.Parse("7eb91415-1677-4c67-aa61-000000000003");
    private static readonly string CustomerUrl = $"/Customer/Pets/{PetId}/Care";
    private static readonly string StaffUrl = $"/Staff/Bookings/{BookingId}/Intake/{ItemId}";

    [Fact]
    public async Task CareUsesRealMvcRolesAntiforgeryAndFormBinding()
    {
        await using var host = Host("CUSTOMER");
        using var browser = host.Browser();
        using var anonymous = await browser.Send(HttpMethod.Get, CustomerUrl);
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);

        await browser.Login();
        using var page = await browser.Send(HttpMethod.Get, CustomerUrl);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("no-store", page.Headers.CacheControl!.ToString());
        var html = WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
        Assert.Contains("Sổ chăm sóc của", html);
        Assert.Contains("Lịch ăn và khẩu phần", html);
        Assert.Contains("Mây Trắng", html);
        using var unauthorizedStaffRoute = await browser.Send(HttpMethod.Get, StaffUrl);
        Assert.Equal(HttpStatusCode.Redirect, unauthorizedStaffRoute.StatusCode);
        Assert.Contains("AccessDenied", unauthorizedStaffRoute.Headers.Location!.ToString());

        using var missingToken = await browser.Send(HttpMethod.Post, CustomerUrl + "/Profile", new() { ["Version"] = "18" });
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        using var posted = await browser.Send(HttpMethod.Post, CustomerUrl + "/Profile", new()
        {
            ["Version"] = "18", ["FeedingScheduleNote"] = "Nửa cốc", ["__RequestVerificationToken"] = await browser.Csrf(CustomerUrl)
        });
        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        Assert.Equal("Nửa cốc|18", await posted.Content.ReadAsStringAsync());
    }

    [M2BrowserFact]
    public async Task ChromiumRendersIntakeAndSubmitsLocalizedForm()
    {
        await using var host = Host("STAFF");
        host.UseKestrel(0);
        using var client = host.CreateClient();
        var baseUri = new UriBuilder(client.BaseAddress!) { Host = "127.0.0.1" }.Uri;
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "PetHotel.slnx")))
            root = Path.GetDirectoryName(root);
        Assert.NotNull(root);

        var e2e = Path.Combine(root, "tests", "e2e");
        var browserArtifacts = Directory.CreateTempSubdirectory("MyPet-M2-Browser-");
        try
        {
            var start = new ProcessStartInfo("node")
            {
                WorkingDirectory = e2e, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            };
            start.ArgumentList.Add(Path.Combine(e2e, "node_modules", "playwright", "cli.js"));
            start.ArgumentList.Add("test");
            start.ArgumentList.Add("--config=playwright.m2.config.ts");
            start.Environment["M2_BROWSER_BASE"] = baseUri.GetLeftPart(UriPartial.Authority);
            start.Environment["M2_BROWSER_INTAKE"] = StaffUrl;
            start.Environment["M2_BROWSER_OUTPUT"] = browserArtifacts.FullName;
            using var process = Process.Start(start);
            Assert.NotNull(process);
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(75));
            try { await process.WaitForExitAsync(timeout.Token); }
            finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            Assert.True(process.ExitCode == 0, await stdout + Environment.NewLine + await stderr);
        }
        finally { browserArtifacts.Delete(recursive: true); }
    }

    private static AuthHost Host(string role)
    {
        var host = new AuthHost(s => s.Configure<MvcOptions>(o => o.Filters.Add(new FixtureViews())));
        host.Accounts.User = host.Accounts.User with { Role = role };
        return host;
    }

    internal sealed class M2BrowserFactAttribute : FactAttribute
    {
        public M2BrowserFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("PETHOTEL_M2_BROWSER") != "1")
                Skip = "Install tests/e2e dependencies and opt into the loopback browser fixture.";
        }
    }

    private sealed class FixtureViews : IAsyncActionFilter
    {
        private static readonly Pet Pet = new() { Id = PetId, Name = "Mây Trắng", PetCode = "PET-M2-QA", Species = "DOG", IsActive = true };
        private static readonly PetCareView Care = new(Pet, null, [], [], new HashSet<Guid>(), ["RABIES", "DHPP", "BORDETELLA"]);

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            switch (context.Controller)
            {
                case PetCareController customerController when context.HttpContext.Request.Path.Value == CustomerUrl:
                    context.Result = customerController.View("Index", Care);
                    return;
                case PetCareController when context.ActionArguments.TryGetValue("input", out var posted) && posted is CareProfileInput profile:
                    context.Result = new ContentResult { Content = $"{profile.FeedingScheduleNote}|{profile.Version}" };
                    return;
                case StaffIntake staffController when context.HttpContext.Request.Method == "GET":
                    var booking = new Booking { Id = BookingId, BookingCode = "M2-QA", CheckInDate = new DateOnly(2026, 11, 21),
                        CheckOutDate = new DateOnly(2026, 11, 23), BookingStatus = "CONFIRMED" };
                    context.Result = staffController.View("Index", new AdmissionView(ItemId, booking, Care, "R201",
                        [new("RABIES", "MISSING"), new("DHPP", "UNVERIFIED"), new("BORDETELLA", "NO_EXPIRY")],
                        null, [], null, "browser-fixture", null, null));
                    return;
                case StaffIntake when context.ActionArguments.TryGetValue("form", out var submitted) && submitted is StaffIntake.IntakeForm form:
                    var input = form.Input();
                    context.Result = new JsonResult(new { input.WeightKg, input.IdentityConfirmed, input.HealthDecision,
                        Belonging = input.Belongings.FirstOrDefault(b => !string.IsNullOrWhiteSpace(b.Name))?.Name });
                    return;
                default:
                    await next();
                    return;
            }
        }
    }
}
