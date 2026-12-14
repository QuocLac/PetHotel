using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Web.Services.Reviews;
using PetHotel.Web.Models.Analytics;

namespace PetHotel.Tests.Integration.Analytics;

public sealed class DashboardHttpTests
{
    [Theory]
    [InlineData("CUSTOMER", "/Home/Customer", "Các bé đang được chăm sóc")]
    [InlineData("STAFF", "/Home/Staff", "Hỗ trợ được giao")]
    [InlineData("ADMIN", "/Home/Admin", "Tiền thực thu")]
    public async Task RoleGetsItsOwnDashboardAndOtherRolesAreCheckedBeforeReading(string role, string path, string label)
    {
        var dashboards = new Stub();
        await using var host = Host(dashboards);
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        using var guest = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.Redirect, guest.StatusCode);
        Assert.Equal(0, dashboards.Reads);
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(label, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(1, dashboards.Reads);
        var forbiddenPath = role == "STAFF" ? "/Home/Customer" : "/Home/Staff";
        using var forbidden = await browser.Send(HttpMethod.Get, forbiddenPath);
        Assert.True(forbidden.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect);
        Assert.Equal(1, dashboards.Reads);
    }

    [Theory]
    [InlineData("CUSTOMER")]
    [InlineData("STAFF")]
    public async Task BusinessPagesAndExportsRequireAnAdminRole(string role)
    {
        var denials = new DenialAudit();
        await using var host = Host(new Stub(), services =>
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(denials)));
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        foreach (var path in new[] { "/Admin/BusinessPricing", "/Admin/BusinessPricing/Promotions", "/Admin/OperatingCosts",
                     "/Admin/OperatingResults", "/Admin/OperatingResults/Export?days=7" })
        {
            using var response = await browser.Send(HttpMethod.Get, path);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
        Assert.Equal(5, denials.Count);
    }

    [Fact]
    public async Task AdminBusinessWriteRequiresAntiforgeryAndBusinessRoutesUseAdminArea()
    {
        await using var host = Host(new Stub());
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser();
        await browser.Login();
        foreach (var path in new[] { "/Admin/BusinessPricing/Draft", "/Admin/BusinessPricing/Promotions", "/Admin/OperatingCosts/Record" })
        {
            using var response = await browser.Send(HttpMethod.Post, path, new());
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        var actions = host.Services.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.IActionDescriptorCollectionProvider>();
        foreach (var type in new[] { "BusinessPricing", "OperatingCosts", "OperatingResults" })
        {
            var matches = actions.ActionDescriptors.Items.OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()
                .Where(x => x.ControllerName == type).ToArray();
            Assert.NotEmpty(matches);
            Assert.All(matches, action => Assert.Equal("Admin", action.RouteValues["area"]));
        }
    }

    private sealed class DenialAudit : SaveChangesInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var entry = Assert.Single(eventData.Context!.ChangeTracker.Entries<AuditLog>());
            Assert.Equal("AUTHZ_ADMIN_ACCESS_DENIED", entry.Entity.ActionCode);
            Count++;
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }

    [Fact]
    public async Task OverviewDoesNotRenderDeepReportsAndTabsKeepTheirOwnScope()
    {
        var stub = new Stub();
        await using var host = Host(stub);
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser();
        await browser.Login();
        using var home = await browser.Send(HttpMethod.Get, "/Home/Admin?days=30&service=spa");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        var html = WebUtility.HtmlDecode(await home.Content.ReadAsStringAsync());
        Assert.Contains("data-dashboard-overview", html);
        Assert.Contains("data-dashboard-chart", html);
        Assert.DoesNotContain("m7-heatmap", html);
        Assert.DoesNotContain("data-dashboard-report=", html);
        foreach (var item in new[] { ("finance", "m7-cash"), ("operations", "m7-operations"), ("quality", "m7-quality"), ("support", "m7-support") })
        {
            using var response = await browser.Send(HttpMethod.Get, "/Admin/Analytics?days=30&service=spa&report=" + item.Item1);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var page = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("data-dashboard-report=\"" + item.Item1 + "\"", page);
            Assert.Contains("id=\"" + item.Item2 + "\"", page);
            Assert.Contains("report=" + item.Item1, page);
            foreach (var other in new[] { "m7-cash", "m7-operations", "m7-quality", "m7-support" }.Where(x => x != item.Item2))
                Assert.DoesNotContain("id=\"" + other + "\"", page);
        }
        var reads = stub.Reads;
        using var invalid = await browser.Send(HttpMethod.Get, "/Admin/Analytics?report=invalid");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(reads, stub.Reads);
    }

    [Fact]
    public void PricingDraftScopeCannotSilentlyExpandAnEmptySelection()
    {
        var form = new PetHotel.Web.Areas.Admin.Models.Business.PriceProgramForm
        {
            Service = PetHotel.Infrastructure.Domain.PriceService.Stay, Scope = "selected"
        };
        Assert.False(form.ScopeValid);
        var id = Guid.NewGuid();
        form.Targets = [id];
        Assert.True(form.ScopeValid);
        form.Targets = [id, id];
        Assert.False(form.ScopeValid);
        form.Scope = "all";
        Assert.False(form.ScopeValid);
        form.Targets = [];
        Assert.True(form.ScopeValid);
        form.Service = PetHotel.Infrastructure.Domain.PriceService.All;
        form.Scope = "selected";
        form.Targets = [id];
        Assert.False(form.ScopeValid);
    }

    [Fact]
    public void ChartBucketsPreserveTotalsAndIncludeEmptyPeriods()
    {
        var from = new DateOnly(2026, 1, 1);
        Assert.True(AnalyticsPeriod.TryCreate(from, from.AddDays(364), from.AddDays(364), out var period));
        var bars = DashboardVisuals.Cash(period, new FinancialDay[]
        {
            new(from, "stay", "CASH_AT_COUNTER", 200, 5),
            new(from, "spa", "CASH_AT_COUNTER", 300, 10),
            new(from.AddDays(364), "stay", "CASH_AT_COUNTER", 700, 20),
            new(from.AddDays(-1), "stay", "CASH_AT_COUNTER", 900, 0)
        });
        Assert.InRange(bars.Count, 1, 12);
        Assert.Equal(1200m, bars.Sum(x => x.First));
        Assert.Equal(35m, bars.Sum(x => x.Second));
        Assert.Contains(bars, x => x.First == 0 && x.Second == 0);
        var empty = DashboardVisuals.Support(period, []);
        Assert.All(empty, x => Assert.Equal(0m, x.First));
        Assert.False(new DashboardBarChart("Empty", "New", "Ended", empty).HasValues);
    }

    [Fact]
    public async Task BadDateAndServiceDoNotQueryAndCsvContainsOnlyExpectedFields()
    {
        var stub = new Stub();
        await using var host = Host(stub);
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser();
        await browser.Login();
        foreach (var query in new[] { "from=2025-01-01&to=2099-01-01", "days=600", "service=override",
                     "days=7&from=2025-03-01", "from=2025-03-01", "to=invalid" })
        {
            using var invalid = await browser.Send(HttpMethod.Get, "/Admin/Analytics?" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        Assert.Equal(0, stub.Reads);
        using var export = await browser.Send(HttpMethod.Get, "/Admin/Analytics/Export?days=7&service=spa");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Spa", await export.Content.ReadAsStringAsync());
        Assert.Equal("spa", stub.LastService);
        Assert.Equal("\"'  =SUM(A1)\"", AnalyticsDisplay.CsvCell("  =SUM(A1)"));
        Assert.Equal("\"a\"\"b\"", AnalyticsDisplay.CsvCell("a\"b"));
    }

    [Fact]
    public async Task RevokedAccountCannotReadAnalyticsEvenWithOldSession()
    {
        var stub = new Stub();
        await using var host = Host(stub);
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser();
        await browser.Login();
        host.Accounts.Valid = false;
        using var response = await browser.Send(HttpMethod.Get, "/Admin/Analytics");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(0, stub.Reads);
    }

    private static AuthHost Host(Stub dashboards, Action<IServiceCollection>? configure = null) =>
        new(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IDashboardReader>(dashboards));
            services.Replace(ServiceDescriptor.Scoped<IAdminService, AdminReadStub>());
            var reminder = services.SingleOrDefault(s => s.ImplementationType == typeof(ReviewInvitationWorker));
            if (reminder is not null) services.Remove(reminder);
            configure?.Invoke(services);
        });

    internal sealed class Stub : IDashboardReader
    {
        public int Reads { get; private set; }
        public string? LastService { get; private set; }

        public Task<CustomerDashboard?> Customer(WorkspaceActor actor, AnalyticsPeriod period, CancellationToken ct)
        {
            Reads++;
            Assert.Equal("CUSTOMER", actor.Role);
            return Task.FromResult<CustomerDashboard?>(new("Chủ nuôi", period, period.To, [], [], [], EmptyFinance));
        }

        public Task<StaffDashboard?> Staff(WorkspaceActor actor, CancellationToken ct)
        {
            Reads++;
            Assert.Equal("STAFF", actor.Role);
            return Task.FromResult<StaffDashboard?>(new("Nhân viên", new(2026, 11, 27), [], [], [], 0, 0));
        }

        public Task<AdminDashboard?> Admin(WorkspaceActor actor, AnalyticsPeriod period, string service, CancellationToken ct)
        {
            Reads++;
            LastService = service;
            Assert.Equal("ADMIN", actor.Role);
            var finance = EmptyFinance with { Received = 700, Refunded = 25,
                Daily = [new(period.From, service, "CASH_AT_COUNTER", 700, 25)] };
            return Task.FromResult<AdminDashboard?>(new(period, service, DateTimeOffset.UtcNow, finance, EmptyFinance,
                [], [], [], new(0, null, []), 0, 0, 0, null, null, new([], [], 0, 0, 0, 0),
                new(0, 0, 0, 0, 0, 0, 0, 0, null, null, null, null, []), 0, 0, 0, 0, 0));
        }

        public Task<CashLedgerPage?> Ledger(WorkspaceActor actor, AnalyticsPeriod period, string service, int page, CancellationToken ct)
        {
            Reads++;
            Assert.Equal("ADMIN", actor.Role);
            return Task.FromResult<CashLedgerPage?>(new(period.From, service, page, 1, 0, []));
        }

        private static readonly FinancialSummary EmptyFinance = new(0, 0, 0, 0, 0, 0, 0, 0, 0, []);
    }
}
