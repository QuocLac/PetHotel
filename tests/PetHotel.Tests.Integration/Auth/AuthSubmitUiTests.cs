using System.Net;

namespace PetHotel.Tests.Integration.Auth;

public sealed class AuthSubmitUiTests
{
    [Theory]
    [InlineData("Login", "Đăng nhập")]
    [InlineData("Register", "Tạo tài khoản")]
    [InlineData("ForgotPassword", "Yêu cầu đặt lại mật khẩu")]
    [InlineData("ResetPassword", "Đặt lại mật khẩu")]
    [InlineData("VerifyEmail", "Gửi lại email xác thực")]
    [InlineData("ConfirmEmail?id=11111111-1111-1111-1111-111111111111", "Xác thực email của tôi")]
    public async Task AccountFormRendersNativeSubmitAndDragEnhancement(string route, string label)
    {
        await using var host = new AuthHost();
        using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Account/" + route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("data-auth-form", html);
        Assert.Contains("class=\"mp-dual-cta\"", html);
        Assert.Contains("class=\"ph-button cta-native\" type=\"submit\">" + label, html);
        Assert.Contains("data-cta-shuttle", html);
        Assert.Contains("__RequestVerificationToken", html);
    }
}
