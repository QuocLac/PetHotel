using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.Profiles;

namespace PetHotel.Tests.Integration.Admin;

internal sealed class CssCorrectionRead : PetHotel.Infrastructure.Application.Admin.IStaffCodeCorrectionService
{
    public Task<PetHotel.Infrastructure.Application.Admin.StaffCodeCorrectionPreview> PreviewAsync(Guid actorUserId, string cookieSecurityStamp, Guid targetUserId, CancellationToken cancellationToken = default)
        => Task.FromResult(new PetHotel.Infrastructure.Application.Admin.StaffCodeCorrectionPreview(PetHotel.Infrastructure.Application.Admin.StaffCodeCorrectionOutcome.NoChange, targetUserId, "Nhân viên kiểm thử CSS", "NV-CSS-001", "ACTIVE"));
    public Task<PetHotel.Infrastructure.Application.Admin.StaffCodeCorrectionOutcome> CorrectAsync(PetHotel.Infrastructure.Application.Admin.StaffCodeCorrectionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(PetHotel.Infrastructure.Application.Admin.StaffCodeCorrectionOutcome.InvalidCode);
}

public sealed class CssArchitectureTests
{
    private static readonly string[] Shared = ["tokens", "foundation", "components", "layout", "motion"];

    [Fact]
    public async Task StaffCodeCorrectionGetAndValidationUseUserStylesForSeparateController()
    {
        await using var host = new AuthHost(s =>
        {
            s.Replace(ServiceDescriptor.Singleton<PetHotel.Infrastructure.Application.Admin.IStaffCodeCorrectionService>(new CssCorrectionRead()));
            s.Replace(ServiceDescriptor.Singleton<PetHotel.Infrastructure.Application.Admin.IAdminService>(new AdminReadStub()));
        });
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var b = host.Browser(); await b.Login();
        var path = "/Admin/Users/889c58d7-bbba-4000-8000-000000000002/CorrectStaffCode";
        using var get = await b.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var html = await get.Content.ReadAsStringAsync();
        Assert.Contains("/css/admin/users.css?v=", html);
        Assert.DoesNotContain("/css/admin/audit.css", html); AssertSharedOnceInOrder(html);
        Assert.Contains("adm-correction-card", html);
        using var invalid = await b.Send(HttpMethod.Post, path, new() { ["__RequestVerificationToken"] = await b.Csrf(path), ["ExpectedStaffCode"] = "NV-CSS-001", ["NewStaffCode"] = "", ["Reason"] = "CSS validation test" });
        Assert.Equal(422, (int)invalid.StatusCode);
        Assert.Contains("/css/admin/users.css?v=", await invalid.Content.ReadAsStringAsync());
        using var noCsrf = await b.Send(HttpMethod.Post, path, new());
        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);
    }

    [Theory]
    [InlineData("ADMIN", "/Home/Admin", "Admin", "admin/admin")]
    [InlineData("STAFF", "/Home/Staff", "Staff", "staff/staff")]
    [InlineData("CUSTOMER", "/Home/Customer", "Customer", "customer/customer")]
    [InlineData("ADMIN", "/Admin/Users", "Admin", "admin/users")]
    [InlineData("ADMIN", "/Admin/AuditLogs", "Admin", "admin/audit")]
    public async Task ExplicitWorkspaceRoutesLoadOnlyTheirMvcAreaStyles(string role, string path, string area, string module)
    {
        await using var host = new AuthHost(s => s.Replace(ServiceDescriptor.Scoped<PetHotel.Infrastructure.Application.Admin.IAdminService>(_ => new AdminReadStub())));
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var b = host.Browser(); await b.Login();
        using var response = await b.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains($"data-area=\"{area}\"", html);
        Assert.Contains($"/css/{module}.css?v=", html);
        AssertSharedOnceInOrder(html);
        foreach (var other in new[] { "admin/admin", "staff/staff", "customer/customer" }.Where(x => !x.StartsWith(area.ToLowerInvariant() + "/")))
            Assert.DoesNotContain($"/css/{other}.css", html);
        if (path.Contains("Users")) Assert.DoesNotContain("/css/admin/audit.css", html);
        if (path.Contains("AuditLogs")) Assert.DoesNotContain("/css/admin/users.css", html);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Account/Login")]
    public async Task QueryStringCannotSelectAnotherAreaStylesheet(string path)
    {
        await using var host = new AuthHost(); using var b = host.Browser();
        using var response = await b.Send(HttpMethod.Get, path + "?area=Admin&controller=Users");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-area=\"\"", html);
        Assert.DoesNotContain("/css/admin/", html); Assert.DoesNotContain("/js/admin.js", html);
        Assert.Equal(path.Contains("Account"), html.Contains("/css/auth/auth.css?v="));
        AssertSharedOnceInOrder(html);
    }

    [Theory]
    [InlineData("CUSTOMER")][InlineData("STAFF")][InlineData("ADMIN")]
    public async Task ProfileUsesOneCommonStylesheetWithoutRolePageStyles(string role)
    {
        await using var host = new AuthHost(s => s.Replace(ServiceDescriptor.Singleton<IPersonalProfileService>(new PersonalProfileStub())));
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var b = host.Browser(); await b.Login();
        using var response = await b.Send(HttpMethod.Get, "/Account/Profile");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(); AssertSharedOnceInOrder(html);
        Assert.Contains("/css/mypet/profile.css?v=", html);
        foreach (var forbidden in new[] { "/css/profile.css", "/css/admin/", "/css/staff/", "/css/customer/", "/css/auth/" }) Assert.DoesNotContain(forbidden, html);
    }

    [Fact]
    public async Task TokensHaveOneOwnerAndRoleStylesDoNotRedefineSharedComponents()
    {
        await using var host = new AuthHost(); using var b = host.Browser();
        var tokenText = await Css(b, "mypet/tokens");
        var definitions = Regex.Matches(tokenText, @"(--mp-[\w-]+)\s*:").Select(m => m.Groups[1].Value).ToList();
        Assert.True(definitions.Count >= 40);
        Assert.Equal(definitions.Count, definitions.Distinct().Count());
        foreach (var path in new[] { "mypet/foundation", "mypet/components", "mypet/layout", "mypet/motion", "mypet/profile", "admin/admin", "admin/users", "admin/audit", "staff/staff", "customer/customer", "auth/auth" })
        {
            var css = await Css(b, path);
            Assert.DoesNotMatch(@"--mp-[\w-]+\s*:", css);
            if (path.StartsWith("admin/") || path.StartsWith("staff/") || path.StartsWith("customer/"))
                Assert.DoesNotMatch(@"(?:^|[},])\s*\.(?:ph-button|ph-input|mp-surface|concierge-dock|spatial-world-backdrop)(?:\s|[{:.,])", css);
        }
        Assert.Contains(".mp-profile-header", await Css(b, "mypet/components"));
        Assert.Contains(".adm-paging a", await Css(b, "mypet/components"));
        Assert.DoesNotContain(".adm-paging a", await Css(b, "admin/admin"));
        Assert.Contains(".adm-identity", await Css(b, "admin/admin"));
        Assert.Contains(".adm-audit-actions", await Css(b, "admin/users"));
        Assert.DoesNotContain(".adm-audit-actions", await Css(b, "admin/audit"));
        Assert.Contains(".profile-columns", await Css(b, "mypet/profile"));
        Assert.Contains("prefers-reduced-motion", await Css(b, "mypet/motion"));
    }

    [Fact]
    public async Task LegacyCssUrlsRemainSmallCompatibilityEntries()
    {
        await using var host = new AuthHost(); using var b = host.Browser();
        foreach (var path in new[] { "site", "admin", "profile" })
        {
            var css = await Css(b, path); Assert.Contains("@import", css); Assert.True(css.Length < 700);
            Assert.DoesNotMatch(@"--mp-[\w-]+\s*:", css);
        }
    }

    private static async Task<string> Css(Browser b, string path)
    {
        using var r = await b.Send(HttpMethod.Get, "/css/" + path + ".css");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); Assert.Equal("text/css", r.Content.Headers.ContentType?.MediaType);
        return await r.Content.ReadAsStringAsync();
    }
    private static void AssertSharedOnceInOrder(string html)
    {
        var previous = -1;
        foreach (var name in Shared)
        {
            var needle = "/css/mypet/" + name + ".css?v=";
            Assert.Single(Regex.Matches(html, Regex.Escape(needle)));
            var index = html.IndexOf(needle, StringComparison.Ordinal); Assert.True(index > previous); previous = index;
        }
        Assert.DoesNotContain("href=\"/css/site.css", html);
        Assert.Contains("PetHotel.Web.styles.css", html);
    }
}
