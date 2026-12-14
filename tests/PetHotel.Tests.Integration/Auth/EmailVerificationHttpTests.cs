using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Auth;

namespace PetHotel.Tests.Integration.Auth;

public sealed class EmailVerificationHttpTests
{
    [Fact]
    public async Task RegistrationRequiresEmailConfirmationWhenPolicyEnabled()
    {
        await using var host = new AuthHost(s => s.Replace(ServiceDescriptor.Singleton(new EmailVerificationPolicy(true))));
        using var browser = host.Browser();
        using var result = await browser.Post("Register", new()
        {
            ["Email"] = "qa@example.invalid",
            ["FullName"] = "Khách kiểm thử",
            ["Password"] = "CustomerPass93",
            ["ConfirmPassword"] = "CustomerPass93",
            ["AcceptPrivacyPolicy"] = "true",
            ["PrivacyPolicyVersion"] = "v1.0",
            ["MarketingPolicyVersion"] = "v1.0"
        });
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Equal("/Account/VerifyEmail", result.Headers.Location?.OriginalString);
        Assert.Empty(Browser.AuthHeaders(result));
        using var page = await browser.Send(HttpMethod.Get, "/Account/VerifyEmail");
        var html = WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
        Assert.Contains("Kiểm tra email của bạn", html);
        Assert.Contains("qa@example.invalid", html);
        Assert.Contains("Gửi lại email xác thực", html);
    }

    [Fact]
    public async Task UnverifiedCustomerReceivesNoSessionUntilVerified()
    {
        await using var host = new AuthHost();
        host.Accounts.NeedsEmailVerification = true;
        using var browser = host.Browser();
        using var denied = await browser.Post("Login", new()
        {
            ["Email"] = "qa@example.invalid",
            ["Password"] = "CustomerPass93"
        });
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Equal("/Account/VerifyEmail", denied.Headers.Location?.OriginalString);
        Assert.Empty(Browser.AuthHeaders(denied));
        using var blocked = await browser.Send(HttpMethod.Get, "/test-auth/protected");
        Assert.Equal(HttpStatusCode.Redirect, blocked.StatusCode);
        host.Accounts.NeedsEmailVerification = false;
        await browser.Login();
        Assert.NotNull(browser.AuthCookie);
    }

    [Theory]
    [InlineData("STAFF")]
    [InlineData("ADMIN")]
    public async Task EmployeeLoginDoesNotRequireCustomerEmailConfirmation(string role)
    {
        await using var host = new AuthHost();
        host.Accounts.User = host.Accounts.User with { Role = role };
        host.Accounts.NeedsEmailVerification = true;
        using var browser = host.Browser();
        await browser.Login();
        Assert.NotNull(browser.AuthCookie);
    }

    [Fact]
    public async Task AnonymousResendRequiresCsrfAndLimitsRepeatedRequests()
    {
        await using var host = new AuthHost();
        using var browser = host.Browser();
        using var forged = await browser.Send(HttpMethod.Post, "/Account/VerifyEmail", new() { ["Email"] = "qa@example.invalid" });
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Empty(host.Accounts.VerificationRequests);
        for (var i = 0; i < 3; i++)
        {
            using var sent = await browser.Post("VerifyEmail", new() { ["Email"] = "qa@example.invalid" });
            Assert.Equal(HttpStatusCode.Redirect, sent.StatusCode);
            Assert.Empty(Browser.AuthHeaders(sent));
        }
        using var limited = await browser.Post("VerifyEmail", new() { ["Email"] = "qa@example.invalid" });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(3, host.Accounts.VerificationRequests.Count);
    }
}
