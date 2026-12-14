using System.Net;
using System.Text.RegularExpressions;

namespace PetHotel.Tests.Integration.Auth;

public sealed class RoleWorkspaceTests
{
    [Theory]
    [InlineData("Customer")]
    [InlineData("Staff")]
    [InlineData("Admin")]
    public async Task AnonymousWorkspaceChallengesWithoutRenderingPrivateShell(string workspace)
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Home/" + workspace);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("https://localhost/Account/Login?ReturnUrl=", response.Headers.Location?.OriginalString);
        Assert.DoesNotContain("persona-shell", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("CUSTOMER", "Customer", true)]
    [InlineData("CUSTOMER", "Staff", false)]
    [InlineData("CUSTOMER", "Admin", false)]
    [InlineData("STAFF", "Customer", false)]
    [InlineData("STAFF", "Staff", true)]
    [InlineData("STAFF", "Admin", false)]
    [InlineData("ADMIN", "Customer", false)]
    [InlineData("ADMIN", "Staff", false)]
    [InlineData("ADMIN", "Admin", true)]
    [InlineData("UNKNOWN", "Admin", false)]
    [InlineData("customer", "Customer", false)]
    public async Task OnlyExactServerRoleCanRenderWorkspace(string role, string workspace, bool allowed)
    {
        await using var host = new AuthHost(); host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser(); await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Home/" + workspace);
        if (allowed)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
            Assert.Contains("data-workspace-home", html); Assert.Contains("data-nav-level=\"2\"", html);
            Assert.Contains("Đăng xuất", html); Assert.DoesNotContain("data-fake", html);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Account/AccessDenied", response.Headers.Location?.OriginalString);
            Assert.DoesNotContain("data-workspace-home", await response.Content.ReadAsStringAsync());
            using var denied = await browser.Send(HttpMethod.Get, response.Headers.Location!.PathAndQuery);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            Assert.True(denied.Headers.CacheControl?.NoStore);
        }
    }

    [Theory]
    [InlineData("CUSTOMER", "/Home/Customer")]
    [InlineData("STAFF", "/Home/Staff")]
    [InlineData("ADMIN", "/Home/Admin")]
    [InlineData("UNKNOWN", "/Account/AccessDenied")]
    public async Task LoginAndAuthenticatedEntryUseRoleLanding(string role, string path)
    {
        await using var host = new AuthHost(); host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        using var login = await browser.Post("Login", new() { ["Email"] = "role@example.invalid", ["Password"] = "Example123" });
        Assert.Equal(path, login.Headers.Location?.OriginalString);
        foreach (var entry in new[] { "Login", "Register" })
        {
            using var response = await browser.Send(HttpMethod.Get, "/Account/" + entry);
            Assert.Equal(path, response.Headers.Location?.OriginalString);
        }
    }

    [Fact]
    public async Task ConsentVersionsStayBoundWhileMechanicsUseDisclosureAndPostBypassesEntry()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var register = await browser.Send(HttpMethod.Get, "/Account/Register");
        var html = WebUtility.HtmlDecode(await register.Content.ReadAsStringAsync());
        Assert.Matches("<input[^>]*type=\"hidden\"[^>]*id=\"PrivacyPolicyVersion\"[^>]*value=\"v1.0\"", html);
        Assert.DoesNotContain("v1.0", Regex.Replace(html, "<input[^>]+>", ""));
        using var login = await browser.Send(HttpMethod.Get, "/Account/Login");
        html = WebUtility.HtmlDecode(await login.Content.ReadAsStringAsync());
        Assert.Matches("<details[^>]*class=\"session-disclosure\"[\\s\\S]*8 giờ[\\s\\S]*12 giờ[\\s\\S]*</details>", html);
        using var post = await browser.Post("Login", new() { ["Email"] = "", ["Password"] = "" });
        Assert.Contains("data-entry=\"false\"", await post.Content.ReadAsStringAsync());
    }
}
