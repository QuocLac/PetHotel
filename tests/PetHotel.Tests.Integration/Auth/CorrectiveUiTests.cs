using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Tests.Integration.Auth;

public sealed class CorrectiveUiTests
{
    private static string Decode(string html) => WebUtility.HtmlDecode(html);
    private static string Input(string html, string id) =>
        Regex.Match(html, "<input\\b[^>]*\\bid=\"" + Regex.Escape(id) + "\"[^>]*>").Value;

    [Theory]
    [InlineData("Login", "Email", "Password")]
    [InlineData("Register", "Email", "FullName", "PhoneNumber", "Password", "ConfirmPassword", "AcceptPrivacyPolicy", "AcceptMarketing")]
    [InlineData("ForgotPassword", "Email")]
    [InlineData("ResetPassword", "Email", "Token", "Password", "ConfirmPassword")]
    public async Task FormsExposeLabelsErrorsAndDescriptionsWithoutTemplateNavigation(string action, params string[] fields)
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Account/" + action);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.False(html.Contains("data-auth-errors"), "A fresh GET must not display an empty error summary.");
        Assert.True(html.Contains("lang=\"vi\"") && html.Contains("class=\"skip-link\""), "Vietnamese language and keyboard skip link are required.");
        Assert.True(response.Headers.CacheControl?.NoStore, "Account pages must not be cached.");
        Assert.False(html.Contains(">Privacy<") || html.Contains(">Home<") || html.Contains("href=\"/Home/Privacy\""), "Template navigation must not appear in AUTH.");
        foreach (var field in fields)
        {
            var input = Input(html, field);
            Assert.True(input.Length > 0 && html.Contains("for=\"" + field + "\""), "An AUTH field is missing its input or associated label.");
            var ids = Regex.Match(input, "aria-describedby=\"([^\"]+)\"").Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.NotEmpty(ids);
            Assert.All(ids, id => Assert.True(html.Contains("id=\"" + id + "\""), "A field description points to a missing element."));
        }
        if (action is "Register" or "ResetPassword")
            Assert.True(Decode(html).Contains("8–128") && html.Contains("id=\"password-hint\""), "New-password requirements must be visible.");
        if (action == "Login")
            Assert.True(Decode(html).Contains("8 giờ") && Decode(html).Contains("12 giờ"), "The rolling and absolute cookie limits must be visible.");
        Assert.False(Regex.IsMatch(html, "<nav\\b[^>]*>[\\s\\S]*href=\"/Account/" + action + "\""), "Account navigation must not repeat the current action.");
    }

    [Fact]
    public async Task EmptyLoginShowsVietnameseErrorsAndAccessibleInvalidFields()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Post("Login", new() { ["Email"] = "", ["Password"] = "" });
        var html = Decode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(html.Contains("Vui lòng nhập email.") && html.Contains("Vui lòng nhập mật khẩu."), "Required validation must be in Vietnamese.");
        Assert.True(Input(html, "Email").Contains("aria-invalid=\"true\"") && Input(html, "Password").Contains("aria-invalid=\"true\""), "Invalid fields must expose their state.");
        Assert.True(html.Contains("href=\"#Email\"") && html.Contains("href=\"#Password\"") && html.Contains("data-auth-errors"), "The error summary must link to invalid fields.");
        Assert.Empty(Browser.AuthHeaders(response));
    }

    private static Dictionary<string, string> Registration() => new()
    {
        ["Email"] = "guest@example.invalid", ["FullName"] = "Khách kiểm thử",
        ["Password"] = "Example123", ["ConfirmPassword"] = "Example123",
        ["PrivacyPolicyVersion"] = "v1.0", ["MarketingPolicyVersion"] = "v1.0",
        ["AcceptPrivacyPolicy"] = "true", ["AcceptMarketing"] = "true"
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegisterRetainsConsentAndVersionErrorsWhileRequiringFreshConsent(bool missingVersion)
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        var form = Registration();
        form[missingVersion ? "PrivacyPolicyVersion" : "AcceptPrivacyPolicy"] = missingVersion ? "" : "false";
        using var response = await browser.Post("Register", form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = Decode(await response.Content.ReadAsStringAsync());
        var expected = missingVersion ? "Vui lòng tải lại trang để xác nhận chính sách bảo mật." : "Bạn cần xác nhận chính sách bảo mật.";
        Assert.True(html.Contains(expected), "Re-rendering current policies must retain the validation error.");
        Assert.True(Input(html, "PrivacyPolicyVersion").Contains("value=\"v1.0\""), "The current policy version must be rendered.");
        foreach (var id in new[] { "AcceptPrivacyPolicy", "AcceptMarketing" })
            Assert.False(Input(html, id).Contains("checked="), "Failed registration must require fresh consent.");
        Assert.Empty(Browser.AuthHeaders(response));
    }

    [Fact]
    public async Task RegistrationUsesVietnameseLengthAndConfirmationErrors()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        var form = Registration(); form["FullName"] = new string('x', 151);
        form["PhoneNumber"] = new string('1', 21); form["ConfirmPassword"] = "Different123";
        using var response = await browser.Post("Register", form);
        var html = Decode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        foreach (var message in new[] { "Họ và tên không được vượt quá 150 ký tự.", "Số điện thoại không được vượt quá 20 ký tự.", "Mật khẩu xác nhận không khớp." })
            Assert.True(html.Contains(message), "Length and password-confirmation errors must be localized.");
        Assert.True(Input(html, "Password").Contains("type=\"password\""), "Password inputs must remain masked.");
    }

    [Fact]
    public async Task AccessDeniedIs403AndAuthenticatedEntryPagesRedirect()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        var options = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(SessionSecurity.Scheme);
        Assert.Equal("/Account/AccessDenied", options.AccessDeniedPath.Value);
        using (var denied = await browser.Send(HttpMethod.Get, "/Account/AccessDenied"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            var html = Decode(await denied.Content.ReadAsStringAsync());
            Assert.True(html.Contains("Không có quyền truy cập") && html.Contains("Mã đối chiếu:"), "The local denial page must provide a safe support reference.");
            Assert.True(denied.Headers.CacheControl?.NoStore);
        }
        await browser.Login();
        foreach (var action in new[] { "Login", "Register" })
        {
            using var response = await browser.Send(HttpMethod.Get, "/Account/" + action);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/Home/Customer", response.Headers.Location?.OriginalString);
            Assert.Empty(Browser.AuthHeaders(response));
        }
    }

    [Fact]
    public async Task BothAdmissionLayersReturnUtf8RetryAfterWithoutAnAuthCookie()
    {
        await using (var host = new AuthHost())
        {
            using var browser = host.Browser();
            for (var i = 0; i < 31; i++)
            {
                using var response = await browser.Send(HttpMethod.Post, "/Account/Login", new());
                if (i < 30) Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                else await AssertLimited(response);
            }
        }
        await using (var host = new AuthHost())
        {
            using var browser = host.Browser();
            for (var i = 0; i < 4; i++)
            {
                using var response = await browser.Post("ForgotPassword", new() { ["Email"] = "guest@example.invalid" });
                if (i < 3) Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                else await AssertLimited(response);
            }
        }
    }

    private static async Task AssertLimited(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.True(await response.Content.ReadAsStringAsync() == Admission.Busy, "Admission denial must use the same truthful Vietnamese response.");
        Assert.Empty(Browser.AuthHeaders(response));
    }

    [Fact]
    public async Task ResetMasksSecretsAndForgotReceiptRemainsConditional()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using (var response = await browser.Post("ResetPassword", new()
        {
            ["Email"] = "guest@example.invalid", ["Token"] = "synthetic-reset-proof",
            ["Password"] = "Example123", ["ConfirmPassword"] = "Example123"
        }))
        {
            var html = Decode(await response.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
            Assert.False(html.Contains("synthetic-reset-proof") || html.Contains("value=\"Example123\""), "Failed reset must not echo token or passwords.");
            Assert.True(html.Contains("Yêu cầu đặt lại mật khẩu không hợp lệ hoặc đã hết hạn."), "Reset failure must remain generic.");
        }
        using var receipt = await browser.Post("ForgotPassword", new() { ["Email"] = "guest@example.invalid" });
        var body = Decode(await receipt.Content.ReadAsStringAsync());
        Assert.Contains("Nếu có thể đặt lại mật khẩu cho email bạn nhập, hướng dẫn sẽ được gửi đến hộp thư đó.", body);
        Assert.False(body.Contains("synthetic-reset-proof") || body.Contains("Email đã được gửi"), "Receipt must not expose tokens or assert delivery.");
    }
}
