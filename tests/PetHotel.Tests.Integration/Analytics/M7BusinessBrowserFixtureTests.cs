using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Analytics;

public sealed class M7BusinessBrowserFixtureAttribute : FactAttribute
{
    public M7BusinessBrowserFixtureAttribute()
    {
        if (Environment.GetEnvironmentVariable("M7_REOPEN_BROWSER_FIXTURE") is null)
            Skip = "Set M7_REOPEN_BROWSER_FIXTURE to an absolute QA output directory for the browser fixture.";
    }
}

public sealed class M7BusinessBrowserFixtureTests
{
    [M7BusinessBrowserFixture]
    public async Task RenderRolePagesForTheOfflineBrowserCheck()
    {
        var output = Environment.GetEnvironmentVariable("M7_REOPEN_BROWSER_FIXTURE")!;
        Assert.True(Path.IsPathFullyQualified(output) && Directory.Exists(output));
        foreach (var (role, routes) in new[]
        {
            ("ADMIN", new[] { ("/Home/Admin", "admin.html"), ("/Admin/BusinessPricing", "pricing.html"),
                ("/Admin/OperatingResults", "results.html"), ("/Admin/OperatingCosts", "costs.html"),
                ("/Admin/OperatingResults/Trends", "trends.html") }),
            ("STAFF", new[] { ("/Home/Staff", "staff.html") }),
            ("CUSTOMER", new[] { ("/Home/Customer", "customer.html") })
        })
        {
            await using var host = new AuthHost(services =>
            {
                services.Replace(ServiceDescriptor.Scoped<IAdminService, AdminReadStub>());
                services.Configure<MvcOptions>(options => options.Filters.Add(new BusinessReadFixture()));
            });
            host.Accounts.User = host.Accounts.User with { Role = role };
            using var client = host.Browser();
            await client.Login();
            foreach (var (route, name) in routes)
            {
                using var response = await client.Send(HttpMethod.Get, route);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                await File.WriteAllTextAsync(Path.Combine(output, name), await response.Content.ReadAsStringAsync());
            }
        }
    }

    private sealed class BusinessReadFixture : IActionFilter
    {
        public void OnActionExecuted(ActionExecutedContext context) { }

        public void OnActionExecuting(ActionExecutingContext context)
        {
            var today = new DateOnly(2026, 11, 26);
            Assert.True(AnalyticsPeriod.TryCreate(today.AddDays(-6), today, today, out var period));
            var days = Enumerable.Range(0, period.Days).Select(i =>
                new OperatingDay(period.From.AddDays(i), 2 + i, 640_000 + 70_000 * i,
                    570_000 + 55_000 * i, 280_000 + 20_000 * i, 170_000, 0, false)).ToArray();
            var total = days.Sum(x => x.Cost);
            var current = new OperatingTotals(period, days, false, true,
                [new(PetHotel.Infrastructure.Domain.CostCategory.Staffing, total - 400_000),
                 new(PetHotel.Infrastructure.Domain.CostCategory.Utilities, 400_000)], 250_000);
            var previous = new OperatingTotals(period.Previous,
                days.Where((_, index) => index < 4).Select(d => d with { Date = d.Date.AddDays(-period.Days) }).ToArray(),
                true, true, [], 0);
            var route = context.ActionDescriptor.RouteValues["controller"];
            var action = context.ActionDescriptor.RouteValues["action"];
            object? data = (route, action) switch
            {
                ("BusinessPricing", "Index") => new BusinessPricingPage([], [], [], today, 1, false),
                ("OperatingResults", "Index") => new OperatingReport("all", current, previous),
                ("OperatingResults", "Trends") => new BusinessTrends(period, "all", [], [],
                    new(18, 9, 9, 3, 24, current.Revenue), [new(new(2026, 11, 1), 9, 0), new(new(2026, 10, 1), 9, 9)], true)
                {
                    UnitPrices = days.Select(d => new UnitPriceDay(d.Date, "stay", 400_000, d.Revenue / 2, 2)).ToArray()
                },
                ("OperatingCosts", "Index") => new PetHotel.Web.Areas.Admin.Models.Business.OperatingCostPage(
                    new(period, [], [], [], current.Cost, current.CashPaid, 1, false), today),
                _ => null
            };
            if (data is null) return;
            context.Result = new ViewResult
            {
                ViewName = action,
                ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), context.ModelState) { Model = data }
            };
        }
    }
}
