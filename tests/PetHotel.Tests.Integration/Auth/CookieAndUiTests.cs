using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Tests.Integration.Auth;

public sealed class CookieAndUiTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RollingCookieIsExplicitAndHardCapped(bool remember)
    {
        await using var host = new AuthHost(); using var client = host.Browser();
        await client.Login(remember);
        var options = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(SessionSecurity.Scheme);
        foreach (var (minutes, renew) in new[] { (230, false), (240, false), (270, true), (540, true), (720, false), (721, false) })
        {
            host.Clock.Offset = TimeSpan.FromMinutes(minutes);
            using var response = await client.Send(HttpMethod.Get, "/test-auth/protected");
            Assert.Equal(minutes >= 720 ? HttpStatusCode.Redirect : HttpStatusCode.OK, response.StatusCode);
            var headers = Browser.AuthHeaders(response);
            Assert.Equal(renew ? 1 : 0, headers.Count(x => !x.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase)));
            if (minutes >= 720) { Assert.DoesNotContain("Đăng xuất", await response.Content.ReadAsStringAsync()); continue; }
            var ticket = options.TicketDataFormat.Unprotect(client.AuthCookie!)!;
            Assert.Equal(host.Clock.Start.ToUnixTimeSeconds().ToString(), ticket.Principal.FindFirst(SessionSecurity.Origin)?.Value);
            Assert.True(ticket.Properties.ExpiresUtc <= host.Clock.Start.AddHours(12));
            if (renew) { Assert.Equal(remember, headers[0].Contains("expires=", StringComparison.OrdinalIgnoreCase)); Assert.Contains("httponly", headers[0], StringComparison.OrdinalIgnoreCase); Assert.Contains("secure", headers[0], StringComparison.OrdinalIgnoreCase); Assert.Contains("samesite=lax", headers[0], StringComparison.OrdinalIgnoreCase); }
        }
    }
    [Theory]
    [InlineData("CUSTOMER")]
    [InlineData("ADMIN")]
    [InlineData("STAFF")]
    public async Task OutageLogoutIsTerminalAndRequiresSameUserCsrf(string role)
    {
        await using var host = new AuthHost(); host.Accounts.User = host.Accounts.User with { Role = role };
        using var client = host.Browser(); await client.Login(); var token = await client.Csrf("/");
        host.Clock.Offset = TimeSpan.FromHours(4.5); host.Accounts.Down = true;
        using var page = await client.Send(HttpMethod.Get, "/test-auth/protected"); Assert.Equal(HttpStatusCode.ServiceUnavailable, page.StatusCode); Assert.Empty(Browser.AuthHeaders(page));
        foreach (var data in new[] { new Dictionary<string, string>(), new() { ["__RequestVerificationToken"] = "invalid" } })
        { using var denied = await client.Send(HttpMethod.Post, "/Account/Logout", data); Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode); Assert.Empty(Browser.AuthHeaders(denied)); }
        using var success = await client.Send(HttpMethod.Post, "/Account/Logout", new() { ["__RequestVerificationToken"] = token });
        Assert.Equal(HttpStatusCode.Redirect, success.StatusCode); Assert.Equal("/Account/Login", success.Headers.Location?.OriginalString);
        Assert.Null(client.AuthCookie); Assert.Equal(0, host.Accounts.LogoutCount);
    }
    [Theory]
    [InlineData("CUSTOMER", false)]
    [InlineData("STAFF", false)]
    [InlineData("ADMIN", false)]
    [InlineData("CUSTOMER", true)]
    public async Task LogoutOnlyAcceptsPostAndClearsOnAuditFailure(string role, bool fail)
    {
        await using var host = new AuthHost(); host.Accounts.User = host.Accounts.User with { Role = role }; using var client = host.Browser(); await client.Login(); var token = await client.Csrf("/");
        host.Clock.Offset = TimeSpan.FromHours(4.5);
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Head, HttpMethod.Put })
        {
            using var denied = await client.Send(method, "/Account/Logout"); Assert.Equal(HttpStatusCode.MethodNotAllowed, denied.StatusCode); Assert.Empty(Browser.AuthHeaders(denied));
        }
        using (var invalid = await client.Send(HttpMethod.Post, "/Account/Logout", new()))
        { Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode); Assert.Empty(Browser.AuthHeaders(invalid)); }
        host.Accounts.AuditFails = fail;
        using var success = await client.Send(HttpMethod.Post, "/Account/Logout", new() { ["__RequestVerificationToken"] = token });
        Assert.Equal(HttpStatusCode.Redirect, success.StatusCode); Assert.Null(client.AuthCookie); Assert.Equal(1, host.Accounts.LogoutCount);
    }
    [Theory]
    [InlineData("https://host.invalid/")]
    [InlineData("//host.invalid")]
    [InlineData("/\\host.invalid")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/Home/Privacy")]
    public async Task LoginRedirectsOnlyToLocalUrl(string target)
    {
        await using var host = new AuthHost(); using var client = host.Browser();
        using var r = await client.Post("Login", new() { ["Email"] = "e@example.invalid", ["Password"] = "Example123", ["ReturnUrl"] = target });
        Assert.Equal(target == "/Home/Privacy" ? target : "/Home/Customer", r.Headers.Location?.OriginalString); Assert.Single(Browser.AuthHeaders(r));
    }
    [Fact]
    public async Task ViewsRenderWithoutExternalAuthAndResetDoesNotCache()
    {
        await using var host = new AuthHost(); using var client = host.Browser();
        foreach (var path in new[] { "Register", "Login", "ForgotPassword", "ResetPassword" })
        {
            using var r = await client.Send(HttpMethod.Get, "/Account/" + path); Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            var html = await r.Content.ReadAsStringAsync(); Assert.Contains("__RequestVerificationToken", html); Assert.DoesNotContain("Google", html); Assert.True(r.Headers.CacheControl?.NoStore);
            if (path == "ResetPassword") Assert.Equal("no-referrer", r.Headers.GetValues("Referrer-Policy").Single());
        }
        var schemes = await host.Services.GetRequiredService<IAuthenticationSchemeProvider>().GetAllSchemesAsync();
        Assert.DoesNotContain(schemes, x => x.Name.Contains("Google", StringComparison.OrdinalIgnoreCase));
        using var start = await client.Send(HttpMethod.Post, "/Account/Google/Start", new()
        {
            ["__RequestVerificationToken"] = await client.Csrf("/Account/Login")
        });
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal("/Account/Google/Unavailable", start.Headers.Location?.OriginalString);
        Assert.Null(client.AuthCookie);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallbackClockAdvanceCannotExtendTicketOrPersistentCookie(bool persistent)
    {
        var skew = false; TestClock? clock = null;
        await using var host = new AuthHost(s => s.PostConfigure<CookieAuthenticationOptions>(SessionSecurity.Scheme, o =>
            o.Events.OnSigningIn = _ => { if (skew) clock!.Offset += TimeSpan.FromSeconds(5); return Task.CompletedTask; }));
        clock = host.Clock; using var client = host.Browser(); await client.Login(persistent);
        clock.Offset = TimeSpan.FromHours(4.5); using var midpoint = await client.Send(HttpMethod.Get, "/");
        clock.Offset = TimeSpan.FromHours(9); skew = true; using var response = await client.Send(HttpMethod.Get, "/");
        var header = Microsoft.Net.Http.Headers.SetCookieHeaderValue.Parse(Assert.Single(Browser.AuthHeaders(response)));
        var options = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(SessionSecurity.Scheme);
        var ticket = options.TicketDataFormat.Unprotect(client.AuthCookie!)!;
        var cap = clock.Start.AddHours(12);
        Assert.Equal(cap, ticket.Properties.ExpiresUtc); Assert.Equal(persistent ? cap : (DateTimeOffset?)null, header.Expires);
        Assert.Null(header.MaxAge); Assert.Equal(TimeSpan.FromHours(9) + TimeSpan.FromSeconds(5), clock.Offset);
        // Mint a valid encrypted ticket with a longer expiry to exercise the independent T0 check.
        ticket.Properties.ExpiresUtc = cap.AddHours(2); client.Cookies[SessionSecurity.Scheme] = options.TicketDataFormat.Protect(ticket);
        clock.Offset = TimeSpan.FromHours(12);
        using var denied = await client.Send(HttpMethod.Post, "/Account/Logout", new());
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode); Assert.Null(client.AuthCookie);
    }

    [Fact]
    public async Task OutageRejectsCrossUserCsrfAndTamperedTicket()
    {
        await using var host = new AuthHost(); using var client = host.Browser(); await client.Login();
        var oldToken = await client.Csrf("/"); client.Cookies.Remove(SessionSecurity.Scheme);
        host.Accounts.User = host.Accounts.User with { Id = Guid.NewGuid() }; await client.Login(); host.Accounts.Down = true;
        using var rejected = await client.Send(HttpMethod.Post, "/Account/Logout", new() { ["__RequestVerificationToken"] = oldToken });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode); Assert.Empty(Browser.AuthHeaders(rejected));
        client.Cookies[SessionSecurity.Scheme] = "tampered";
        using var invalid = await client.Send(HttpMethod.Post, "/Account/Logout", new() { ["__RequestVerificationToken"] = oldToken });
        Assert.NotEqual("/Account/Login", invalid.Headers.Location?.OriginalString);
        Assert.Equal(0, host.Accounts.LogoutCount);
    }

    [Fact]
    public async Task IpBudgetIgnoresForwardedHeadersAndBoundsBodyBeforeAdmission()
    {
        await using var host = new AuthHost(); using var http = host.CreateClient(new() { AllowAutoRedirect = false });
        using (var large = new HttpRequestMessage(HttpMethod.Post, "/Account/Login") { Content = new StringContent(new string('x', 16385)) })
        using (var result = await http.SendAsync(large)) Assert.Equal((HttpStatusCode)413, result.StatusCode);
        for (var i = 0; i < 31; i++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/Account/Login") { Content = new FormUrlEncodedContent(new Dictionary<string, string>()) };
            req.Headers.TryAddWithoutValidation("X-Forwarded-For", "192.0.2." + i);
            using var res = await http.SendAsync(req); Assert.Equal(i < 30 ? HttpStatusCode.BadRequest : HttpStatusCode.TooManyRequests, res.StatusCode);
            if (i == 30) Assert.True(res.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        }
    }

    [Fact]
    public async Task BoundedRegistryAndConcurrencyRejectExcess()
    {
        await using var host = new AuthHost(); var a = host.Services.GetRequiredService<Admission>();
        foreach (var (action, limit) in new[] { ("IP", 30), ("Login", 10), ("Register", 3), ("ResetPassword", 5), ("ForgotPassword", 3) })
        {
            for (int i = 0; i < limit; i++) Assert.Equal(0, a.Admit(action, "key")); Assert.True(a.Admit(action, "key") > 0);
        }
        for (int i = 5; i < 4096; i++) Assert.Equal(0, a.Admit("Login", i.ToString()));
        Assert.Equal(60, a.Admit("Login", "overflow")); host.Clock.Offset = TimeSpan.FromMinutes(119); Assert.Equal(60, a.Admit("Login", "overflow"));
        host.Clock.Offset = TimeSpan.FromHours(2); Assert.Equal(0, a.Admit("Login", "overflow"));
        var leases = Enumerable.Range(0, 8).Select(_ => a.Cpu()).ToArray();
        try { Assert.All(leases, l => Assert.True(l.IsAcquired)); using var ninth = a.Cpu(); Assert.False(ninth.IsAcquired); } finally { foreach (var lease in leases) lease.Dispose(); }
    }
}
