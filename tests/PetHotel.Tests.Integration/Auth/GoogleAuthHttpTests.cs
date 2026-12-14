using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Tests.Integration.Auth;

public sealed class GoogleAuthHttpTests
{
    [Fact]
    public async Task GoogleSignInOpensGoogleAndReturnsToLoginWithAnActionableNotice()
    {
        await using var host = new AuthHost { GoogleEnabled = true };
        using var browser = host.Browser();
        using var login = await browser.Send(HttpMethod.Get, "/Account/Login?returnUrl=%2FCustomer%2FBookings");
        var html = WebUtility.HtmlDecode(await login.Content.ReadAsStringAsync());
        Assert.Contains("Đăng nhập với Google", html);
        Assert.Contains("action=\"/Account/Google/Start\"", html);
        var googleForm = html[html.IndexOf("action=\"/Account/Google/Start\"", StringComparison.Ordinal)..].Split("</form>")[0];
        Assert.Contains("class=\"mp-google-logo\"", googleForm);
        Assert.DoesNotContain("#ph-arrow-right", googleForm);
        Assert.Contains("name=\"returnUrl\" value=\"/Customer/Bookings\"", html);

        using var challenge = await browser.Send(HttpMethod.Post, "/Account/Google/Start", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["returnUrl"] = "/Customer/Bookings"
        });
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal("accounts.google.com", challenge.Headers.Location?.Host);

        using var failure = await browser.Send(HttpMethod.Get, "/Account/Google/Unavailable?returnUrl=%2FCustomer%2FBookings");
        Assert.Equal(HttpStatusCode.Redirect, failure.StatusCode);
        var back = Assert.IsType<Uri>(failure.Headers.Location).OriginalString;
        Assert.StartsWith("/Account/Login?", back);
        using var recovery = await browser.Send(HttpMethod.Get, back);
        Assert.Contains("Chưa thể đăng nhập với Google", WebUtility.HtmlDecode(await recovery.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task OrdinaryGoogleChallengeDoesNotSerializeAnEmptyAccountLinkMarker()
    {
        await using var host = new AuthHost { GoogleEnabled = true };
        using var browser = host.Browser();
        using var challenge = await browser.Send(HttpMethod.Post, "/Account/Google/Start", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["returnUrl"] = "/Customer/Bookings"
        });
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var location = Assert.IsType<Uri>(challenge.Headers.Location);
        var state = QueryHelpers.ParseQuery(location.Query)["state"].ToString();
        Assert.False(string.IsNullOrEmpty(state));
        var options = host.Services.GetRequiredService<IOptionsMonitor<OAuthOptions>>().Get(GoogleAuthentication.Scheme);
        var properties = Assert.IsType<AuthenticationProperties>(options.StateDataFormat.Unprotect(state));
        Assert.False(properties.Items.ContainsKey("link"));
        Assert.Equal("/Customer/Bookings", properties.Items["next"]);
        Assert.Equal("/Account/Google/Finish", properties.RedirectUri);
    }

    [Fact]
    public async Task ExplicitAccountLinkChallengePreservesAuthenticatedCustomerId()
    {
        await using var host = new AuthHost { GoogleEnabled = true };
        using var browser = host.Browser();
        await browser.Login();
        using var challenge = await browser.Send(HttpMethod.Post, "/Account/Google/Start", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/ForgotPassword"),
            ["link"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var location = Assert.IsType<Uri>(challenge.Headers.Location);
        var state = QueryHelpers.ParseQuery(location.Query)["state"].ToString();
        var options = host.Services.GetRequiredService<IOptionsMonitor<OAuthOptions>>().Get(GoogleAuthentication.Scheme);
        var properties = Assert.IsType<AuthenticationProperties>(options.StateDataFormat.Unprotect(state));
        Assert.Equal(host.Accounts.User.Id.ToString("D"), properties.Items["link"]);
    }

    [Fact]
    public async Task MissingExternalProofIsDeniedBeforeAccountLookup()
    {
        await using var host = new AuthHost(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.PostConfigure<OAuthOptions>(GoogleAuthentication.Scheme, options =>
            {
                options.ClientId = "http-test-client";
                options.ClientSecret = "http-test-secret";
            });
        });

        using var browser = host.Browser();
        using var result = await browser.Send(HttpMethod.Get, "/Account/Google/Finish");
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.EndsWith("/Account/Google/Unavailable", result.Headers.Location?.OriginalString);

        using var forgedLink = await browser.Send(HttpMethod.Post, "/Account/Google/Start",
            new() { ["link"] = "true" });
        Assert.Equal(HttpStatusCode.BadRequest, forgedLink.StatusCode);
    }
}
