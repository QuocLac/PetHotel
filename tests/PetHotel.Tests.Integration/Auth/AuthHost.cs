using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Tests.Integration.Auth;

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Start { get; } = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    public TimeSpan Offset { get; set; }
    public override DateTimeOffset GetUtcNow() => Start + Offset;
}
internal sealed class FakeAccounts : IAccountAccess
{
    public SessionUser User { get; set; } = new(Guid.NewGuid(), "Khách", "CUSTOMER", Guid.NewGuid().ToString("N"));
    public bool Down { get; set; }
    public bool Valid { get; set; } = true;
    public bool AuditFails { get; set; }
    public int LogoutCount { get; private set; }
    public bool NeedsEmailVerification { get; set; }
    public List<string> VerificationRequests { get; } = [];
    public Task<bool> Current(Guid id, string stamp, CancellationToken ct) => Down ? throw new TimeoutException() : Task.FromResult(Valid && id == User.Id && stamp == User.Stamp);
    public Task<SessionUser?> Login(string e, string p, string ip, CancellationToken ct) => Task.FromResult<SessionUser?>(User);
    public Task<AccountLoginResult> LoginWithStatus(string e, string p, string ip, CancellationToken ct) =>
        Task.FromResult(NeedsEmailVerification && User.Role == "CUSTOMER" ? new AccountLoginResult(null, true) : new AccountLoginResult(User));
    public Task RequestEmailConfirmation(string email, CancellationToken ct) { VerificationRequests.Add(email); return Task.CompletedTask; }
    public Task Logout(Guid id, string ip, CancellationToken ct) { LogoutCount++; return AuditFails ? throw new TimeoutException() : Task.CompletedTask; }
    public Task<List<PolicyText>> Policies(CancellationToken ct) => Task.FromResult(new List<PolicyText> { new("PRIVACY_POLICY", "v1.0", "Privacy", "Chính sách bảo mật"), new("MARKETING_CONSENT_TERMS", "v1.0", "Marketing", "Điều khoản tiếp thị") });
    public Task<string?> Register(Registration r, string ip, CancellationToken ct) => Task.FromResult<string?>(null);
    public Task Forgot(string e, string ip, CancellationToken ct) => Task.CompletedTask;
    public Task<bool> Reset(string e, string t, string p, string ip, CancellationToken ct) => Task.FromResult(false);
}
internal sealed class AuthHost(Action<IServiceCollection>? configure = null) : WebApplicationFactory<Program>
{
    public TestClock Clock { get; } = new();
    public FakeAccounts Accounts { get; } = new();
    public bool GoogleEnabled { get; init; }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Google:ClientId"] = GoogleEnabled ? "test-client" : " ",
            ["Authentication:Google:ClientSecret"] = GoogleEnabled ? "test-secret" : " ",
            ["Email:Mailtrap:Environment"] = "OFF",
            ["AI:Gemini:ApiKey"] = " "
        }));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseEnvironment("Development");
        b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:IpHashKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Auth:IpHashKeyVersion"] = "test",
            ["ConnectionStrings:PetHotelDb"] = "Server=127.0.0.1,1;Database=PetHotel;Integrated Security=True",
            ["Payments:VnPay:EnableCustomerSandboxCheckout"] = "false",
            ["Http:RedirectToHttps"] = "false"
        }));
        b.ConfigureServices(s =>
        {
            s.AddControllers().AddApplicationPart(typeof(ProtectedProbeController).Assembly);
            s.AddDataProtection().UseEphemeralDataProtectionProvider();
            s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            s.Replace(ServiceDescriptor.Singleton<IAccountAccess>(Accounts));
            s.Replace(ServiceDescriptor.Singleton(new SandboxPaymentPolicy(false, true)));
            s.Replace(ServiceDescriptor.Singleton<PetHotel.Infrastructure.Application.Workspaces.IWorkspaceReader>(new PetHotel.Tests.Integration.Workspaces.WorkspaceStub()));
            s.PostConfigure<CookieAuthenticationOptions>(SessionSecurity.Scheme, o => o.TimeProvider = Clock);
            // AuthHost uses an intentionally unreachable SQL endpoint; dashboard tests
            // supply their own reader, SQL integration continues to use the real reader.
            s.Replace(ServiceDescriptor.Singleton<PetHotel.Infrastructure.Application.Analytics.IDashboardReader>(
                new PetHotel.Tests.Integration.Analytics.DashboardHttpTests.Stub()));
            configure?.Invoke(s);
        });
    }
    public Browser Browser() => new(CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false }));
}
internal sealed class Browser(HttpClient client) : IDisposable
{
    public Dictionary<string, string> Cookies { get; } = new();
    public string? AuthCookie => Cookies.GetValueOrDefault(SessionSecurity.Scheme);
    public async Task<HttpResponseMessage> Send(HttpMethod method, string path, Dictionary<string, string>? form = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (Cookies.Count > 0) request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", Cookies.Select(x => x.Key + "=" + x.Value)));
        if (form != null) request.Content = new FormUrlEncodedContent(form);
        var response = await client.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var headers))
            foreach (var header in headers) { var pair = header.Split(';')[0].Split('=', 2); if (pair[1].Length == 0) Cookies.Remove(pair[0]); else Cookies[pair[0]] = pair[1]; }
        return response;
    }
    public async Task<string> Csrf(string path)
    {
        using var page = await Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var match = Regex.Match(await page.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "CSRF form field missing"); return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
    public async Task<HttpResponseMessage> Post(string action, Dictionary<string, string> values)
    { values["__RequestVerificationToken"] = await Csrf("/Account/" + action); return await Send(HttpMethod.Post, "/Account/" + action, values); }
    public async Task Login(bool remember = false)
    {
        using var response = await Post("Login", new() { ["Email"] = "guest@example.invalid", ["Password"] = "Example123", ["RememberSession"] = remember.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); Assert.True(AuthCookie != null);
    }
    public static string[] AuthHeaders(HttpResponseMessage r) => r.Headers.TryGetValues("Set-Cookie", out var h) ? h.Where(x => x.StartsWith(SessionSecurity.Scheme + "=")).ToArray() : [];
    public void Dispose() => client.Dispose();
}
