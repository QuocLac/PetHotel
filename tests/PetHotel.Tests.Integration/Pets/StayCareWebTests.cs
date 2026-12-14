using System.Net;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Pets;

public sealed class StayCareWebTests
{
    private static readonly Guid Booking = Guid.NewGuid(), Item = Guid.NewGuid(), Image = Guid.NewGuid();

    [Theory]
    [InlineData("Customer", "CUSTOMER", false)]
    [InlineData("Staff", "STAFF", true)]
    public async Task TimelineUsesTheRoleRouteAndRendersContextualControls(string area, string role, bool operatorPage)
    {
        await using var host = Host(role);
        using var browser = host.Browser();
        await browser.Login();
        var path = $"/{area}/Bookings/{Booking}/Care/{Item}";
        using var response = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Nhật ký chăm sóc", html);
        Assert.Contains("Ảnh của bé trong kỳ lưu trú", html);
        Assert.Contains($"\"{path}/Photo/{Image}?thumb=true\"", html);
        Assert.Equal(operatorPage, html.Contains("Ghi nhận sự cố", StringComparison.Ordinal));
        Assert.Equal(operatorPage, html.Contains("Ghi một lần chăm sóc", StringComparison.Ordinal));
        using var crossRole = await browser.Send(HttpMethod.Get,
            $"/{(operatorPage ? "Customer" : "Staff")}/Bookings/{Booking}/Care/{Item}");
        Assert.Equal(HttpStatusCode.NotFound, crossRole.StatusCode);
        using var missingToken = await browser.Send(HttpMethod.Post, path + "/Entry", new() { ["Type"] = "FEEDING" });
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
    }

    [Fact]
    public async Task AdminRequiresAReasonAndWorkAndNotificationLinksUseTheirOwnRoutes()
    {
        await using var host = Host("ADMIN");
        using var browser = host.Browser();
        await browser.Login();
        using var protectedPage = await browser.Send(HttpMethod.Get, $"/Admin/Bookings/{Booking}/Care/{Item}");
        Assert.Equal(HttpStatusCode.OK, protectedPage.StatusCode);
        Assert.Contains("Lý do truy cập hồ sơ", WebUtility.HtmlDecode(await protectedPage.Content.ReadAsStringAsync()));
        using var work = await browser.Send(HttpMethod.Get, "/Admin/Work?filter=urgent");
        Assert.Equal(HttpStatusCode.OK, work.StatusCode);
        var workHtml = WebUtility.HtmlDecode(await work.Content.ReadAsStringAsync());
        Assert.Contains("Sự cố nghiêm trọng", workHtml);
        Assert.Contains($"/Admin/Bookings/{Booking}/Care/{Item}", workHtml);
        using var inbox = await browser.Send(HttpMethod.Get, "/Admin/Notifications");
        Assert.Equal(HttpStatusCode.OK, inbox.StatusCode);
        Assert.Contains("Đánh dấu đã đọc", WebUtility.HtmlDecode(await inbox.Content.ReadAsStringAsync()));
        using var invalid = await browser.Send(HttpMethod.Get, "/Admin/Work?filter=unsupported");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [StayCareBrowserFact]
    public async Task ChromiumShowsCareAndWorkOnMobileAndOpensTheEntryFormByKeyboard()
    {
        await using var host = Host("STAFF");
        using var browser = host.Browser();
        await browser.Login();
        using var timeline = await browser.Send(HttpMethod.Get, $"/Staff/Bookings/{Booking}/Care/{Item}");
        using var work = await browser.Send(HttpMethod.Get, "/Staff/Work?filter=urgent");
        Assert.Equal(HttpStatusCode.OK, timeline.StatusCode);
        Assert.Equal(HttpStatusCode.OK, work.StatusCode);

        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "PetHotel.slnx"))) root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        var samples = Directory.CreateTempSubdirectory("PetHotelStayCare-");
        var careFile = Path.Combine(samples.FullName, "care.html");
        var workFile = Path.Combine(samples.FullName, "work.html");
        try
        {
            await File.WriteAllTextAsync(careFile, await timeline.Content.ReadAsStringAsync());
            await File.WriteAllTextAsync(workFile, await work.Content.ReadAsStringAsync());
            var start = new ProcessStartInfo("node")
            {
                WorkingDirectory = Path.Combine(root, "tests", "e2e"), UseShellExecute = false,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            start.ArgumentList.Add("stay-care-smoke.cjs");
            start.ArgumentList.Add(root);
            start.ArgumentList.Add(careFile);
            start.ArgumentList.Add(workFile);
            using var process = Process.Start(start);
            Assert.NotNull(process);
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
            try { await process.WaitForExitAsync(timeout.Token); }
            finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            Assert.True(process.ExitCode == 0, await stdout + Environment.NewLine + await stderr);
        }
        finally
        {
            File.Delete(careFile);
            File.Delete(workFile);
            samples.Delete();
        }
    }

    private sealed class StayCareBrowserFactAttribute : FactAttribute
    {
        public StayCareBrowserFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("PETHOTEL_STAY_CARE_BROWSER") != "1")
                Skip = "Set PETHOTEL_STAY_CARE_BROWSER=1 to run the mobile Chromium smoke test.";
        }
    }

    private static AuthHost Host(string role)
    {
        var host = new AuthHost(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
            services.Configure<MvcOptions>(o => o.Filters.Add(new Fixture()));
        });
        host.Accounts.User = host.Accounts.User with { Role = role };
        return host;
    }

    private sealed class Fixture : IActionFilter
    {
        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.Controller is not Controller controller || context.ActionDescriptor is not ControllerActionDescriptor action ||
                context.RouteData.Values["area"] is not string area || !context.HttpContext.User.IsInRole(area.ToUpperInvariant()))
                return;
            var time = new DateTime(2026, 11, 22, 2, 0, 0, DateTimeKind.Utc);
            if (action is { ControllerName: "StayCare", ActionName: "Index" } && area is "Customer" or "Staff")
            {
                var staff = area == "Staff";
                context.Result = controller.View("~/Views/Shared/StayCare/Timeline.cshtml",
                    new StayCarePage(Booking, Item, "BK-QA", "Milo", staff ? "Staff QA" : null, staff, staff,
                        [new(Guid.NewGuid(), "FEEDING", "Đã ghi nhận bữa ăn", null, null, null, time, true)], 1, 1,
                        [new(Image, "Chân dung Milo", time, true)], [], []));
            }
            if (action is { ControllerName: "StayOperations", ActionName: "Work" } && context.ActionArguments["filter"] is "urgent")
            {
                var day = DateOnly.FromDateTime(time);
                context.Result = controller.View("~/Views/Shared/StayCare/Work.cshtml",
                    new WorkQueuePage(null, "urgent", 1, 1, 1,
                        [new(Booking, Item, "BK-QA", "Milo", day, day.AddDays(2), "CHECKED_IN", true, true, false, false)]));
            }
            if (action is { ControllerName: "StayOperations", ActionName: "Notifications" })
                context.Result = controller.View("~/Views/Shared/StayCare/Notifications.cshtml", new NotificationPage(1, 1, 1, false,
                    [new(Guid.NewGuid(), "Sự cố cần điều phối", "Kiểm tra ca lưu trú", "HIGH", time, false, Booking, Item)]));
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}
