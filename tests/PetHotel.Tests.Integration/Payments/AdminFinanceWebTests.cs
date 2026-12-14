using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Tests.Integration.Payments;

public sealed class AdminFinanceWebTests
{
    [Fact]
    public void FiltersAreBoundedAndLinksPreserveScope()
    {
        var f = FinanceFilter.Normalize(new("  khách  ", "spa", "unknown", "refund",
            new DateOnly(2026, 11, 29), new DateOnly(2026, 11, 1), 999));
        Assert.Equal("khách", f.Search);
        Assert.Equal("spa", f.Service);
        Assert.Null(f.Method);
        Assert.Equal(new DateOnly(2026, 11, 1), f.From);
        Assert.Equal(100, f.Page);
        var link = FinanceDisplay.Link(f, "attention", 2);
        Assert.Contains("service=spa", link);
        Assert.Contains("work=attention", link);
        Assert.Contains("from=2026-11-01", link);
        Assert.Contains("page=2", link);
        Assert.DoesNotContain("unknown", link);
    }

    [Fact]
    public async Task AdminSeesUnifiedTableAndFiltersWithoutProviderSpecificNavigation()
    {
        var stub = new Reader();
        await using var host = new AuthHost(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IAdminFinanceReader>(stub));
            services.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
        });
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Admin/Finance?service=spa&work=refund&page=2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Quản lý thanh toán", html);
        Assert.Contains("Cần xử lý", html);
        Assert.Contains("Hoàn tiền", html);
        Assert.Contains("Khách kiểm thử", html);
        Assert.Contains($"/Admin/OnlinePayments/{stub.Id:D}", html);
        Assert.Equal("spa", stub.Filter?.Service);
        Assert.Equal("refund", stub.Filter?.Work);
        Assert.Equal(2, stub.Filter?.Page);
    }

    [Theory]
    [InlineData("CUSTOMER")]
    [InlineData("STAFF")]
    public async Task OtherRolesCannotReadFinance(string role)
    {
        var stub = new Reader();
        await using var host = new AuthHost(s => s.Replace(ServiceDescriptor.Singleton<IAdminFinanceReader>(stub)));
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Admin/Finance");
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(stub.Filter);
    }

    private sealed class Reader : IAdminFinanceReader
    {
        public Guid Id { get; } = Guid.NewGuid();
        public FinanceFilter? Filter { get; private set; }
        public Task<FinancePage?> Read(PaymentActor actor, FinanceFilter filter, CancellationToken ct)
        {
            Filter = filter;
            return Task.FromResult<FinancePage?>(new(filter,
                [new FinanceRow { Id = Guid.NewGuid(), OnlinePaymentId = Id, OrderId = Guid.NewGuid(),
                    Customer = "Khách kiểm thử", OrderLabel = "Milo", Code = "RF-TEST", Service = "spa", Method = "online",
                    IsRefund = true, Amount = 50_000, Status = "NEEDS_REVIEW", Work = "attention", CreatedAtUtc = DateTime.UtcNow }],
                1, 0, 1, 0, 26, 26, 25));
        }
    }
}
