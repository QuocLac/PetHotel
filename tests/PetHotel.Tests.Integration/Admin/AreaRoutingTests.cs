using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Admin;

// Controller/Razor compatibility tests use existing component doubles.
// They do not stand in for the separately guarded SQL/browser role matrix.
public sealed class AreaRoutingTests
{
    [Theory]
    [InlineData("ADMIN", "Admin", "GET", "")]
    [InlineData("ADMIN", "Admin", "HEAD", "/legacy-id")]
    [InlineData("ADMIN", "Admin", "POST", "")]
    [InlineData("ADMIN", "Admin", "GET", "/legacy-id")]
    [InlineData("STAFF", "Staff", "GET", "")]
    [InlineData("STAFF", "Staff", "HEAD", "/legacy-id")]
    [InlineData("STAFF", "Staff", "POST", "")]
    [InlineData("STAFF", "Staff", "GET", "/legacy-id")]
    [InlineData("CUSTOMER", "Customer", "GET", "")]
    [InlineData("CUSTOMER", "Customer", "HEAD", "/legacy-id")]
    [InlineData("CUSTOMER", "Customer", "POST", "")]
    [InlineData("CUSTOMER", "Customer", "GET", "/legacy-id")]
    public async Task LegacyRoleHomeUrlsVerbsAndCacheRemainCompatible(string role, string action, string method, string suffix)
    {
        await using var host = new AuthHost();
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(new HttpMethod(method), "/Home/" + action + suffix);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore, "Role Home must remain non-cacheable.");
    }

    [Theory]
    [InlineData("ADMIN", "Admin")]
    [InlineData("STAFF", "Staff")]
    [InlineData("CUSTOMER", "Customer")]
    public async Task EveryPersonaLogoutTargetsGlobalAccountAndRetainsCsrf(string role, string action)
    {
        await using var host = new AuthHost();
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        using var page = await browser.Send(HttpMethod.Get, "/Home/" + action);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        var forms = Regex.Matches(html, "<form\\b[^>]*>[\\s\\S]*?</form>");
        var logout = Assert.Single(forms.Cast<Match>(), m => m.Value.Contains("class=\"ws-signout\"")).Value;
        Assert.True(Regex.IsMatch(logout, "\\baction=\"/Account/Logout\""), "Logout must explicitly leave any ambient Area.");
        Assert.True(logout.Contains("method=\"post\"") && logout.Contains("__RequestVerificationToken"), "Logout must retain POST and antiforgery.");
        using var missingToken = await browser.Send(HttpMethod.Post, "/Account/Logout", new());
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        var token = await browser.Csrf("/Home/" + action);
        using var result = await browser.Send(HttpMethod.Post, "/Account/Logout", new() { ["__RequestVerificationToken"] = token });
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Equal("/Account/Login", result.Headers.Location?.OriginalString);
        Assert.Equal(1, host.Accounts.LogoutCount);
        using var anonymous = await browser.Send(HttpMethod.Get, "/Home/" + action);
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
    }

    [Fact]
    public async Task ConventionalAreaAliasesDoNotIntroduceAdditionalRoutes()
    {
        var service = new AdminReadStub();
        await using var host = new AuthHost(s => s.Replace(ServiceDescriptor.Scoped<IAdminService>(_ => service)));
        host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser();
        await browser.Login();
        foreach (var path in new[] { "/Admin/Home/Admin", "/Customer/Home/Customer", "/Staff/Home/Staff", "/Admin/Users/Index" })
        {
            using var response = await browser.Send(HttpMethod.Get, path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public void PersonaActionsBelongToTheirNamedAreasWithoutDuplicateLegacyActions()
    {
        using var host = new AuthHost();
        var actions = host.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToArray();
        foreach (var area in new[] { "Admin", "Customer", "Staff" })
        {
            var action = Assert.Single(actions, a => a.ControllerName == "Home" && a.ActionName == area);
            Assert.True(action.RouteValues.TryGetValue("area", out var value) && value == area, "Each role Home must have real Area metadata.");
            Assert.Equal("Home/" + area + "/{id?}", action.AttributeRouteInfo?.Template?.TrimStart('/'));
        }
        Assert.All(actions.Where(a => a.ControllerName is "Users" or "AuditLogs" or "StaffCodeCorrection"),
            action => Assert.True(action.RouteValues.TryGetValue("area", out var value) && value == "Admin", "Admin actions must carry the Admin Area."));
        Assert.All(actions.Where(a => a.ControllerName == "Account" || a.ControllerName == "Home" && a.ActionName is "Index" or "Privacy" or "Error"),
            action => Assert.True(!action.RouteValues.TryGetValue("area", out var area) || string.IsNullOrEmpty(area), "Public/AUTH remain shared root endpoints."));
    }

    [Fact]
    public void ReverseRoutingKeepsLegacyPathsAndConsumesAreaValues()
    {
        using var host = new AuthHost();
        var links = host.Services.GetRequiredService<LinkGenerator>();
        foreach (var area in new[] { "Admin", "Customer", "Staff" })
        {
            Assert.Equal("/Home/" + area, links.GetPathByAction(area, "Home", new { area }));
            Assert.Equal("/Home/" + area + "/legacy-id", links.GetPathByAction(area, "Home", new { area, id = "legacy-id" }));
        }
        var id = Guid.Parse("724aa17c-ad1b-44aa-a541-cfb23b60256c");
        Assert.Equal("/Admin/Users", links.GetPathByAction("Index", "Users", new { area = "Admin" }));
        Assert.Equal("/Admin/Users/" + id, links.GetPathByAction("Detail", "Users", new { area = "Admin", id }));
        Assert.Equal("/Admin/Users/" + id + "/CorrectStaffCode", links.GetPathByAction("Edit", "StaffCodeCorrection", new { area = "Admin", id }));
        Assert.Equal("/Admin/AuditLogs", links.GetPathByAction("Index", "AuditLogs", new { area = "Admin" }));
        Assert.Equal("/Account/Logout", links.GetPathByAction("Logout", "Account", new { area = "" }));
    }
}
