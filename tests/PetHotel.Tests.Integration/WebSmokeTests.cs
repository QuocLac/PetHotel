using System.Net;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Persistence;

namespace PetHotel.Tests.Integration;

public sealed class WebSmokeTests
{
    [Fact]
    public async Task ProtectedTemplateRoutesRetainTheirResponsesAndBootstrapDependency()
    {
        await using var factory = new Auth.AuthHost();
        using var browser = factory.Browser();
        using var privacy = await browser.Send(HttpMethod.Get, "/Home/Privacy");
        Assert.Equal(HttpStatusCode.Redirect, privacy.StatusCode);
        Assert.Equal("/Policies/PRIVACY_POLICY", privacy.Headers.Location?.OriginalString);
        using var error = await browser.Send(HttpMethod.Get, "/Home/Error");
        Assert.Equal(HttpStatusCode.OK, error.StatusCode);
        var html = await error.Content.ReadAsStringAsync();
        Assert.Contains("/lib/bootstrap/dist/css/bootstrap.min.css", html);
        Assert.Contains("<h1", html);
    }

    [Fact]
    public async Task OptionalReviewStorageOutageDoesNotBreakHomeOrPretendThereAreNoReviews()
    {
        // Force a real EF connection failure rather than relying on machine-specific
        // configuration precedence, SQL listeners or network timing.
        var outage = new ReviewStorageOutage();
        await using var host = new Auth.AuthHost(services =>
            services.AddDbContext<AppDbContext>(options => options.AddInterceptors(outage)));
        using var browser = host.Browser();
        await browser.Login();
        using var home = await browser.Send(HttpMethod.Get, "/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        var html = WebUtility.HtmlDecode(await home.Content.ReadAsStringAsync());
        Assert.Contains("Đánh giá tạm thời chưa tải được", html);
        Assert.DoesNotContain("Chưa có đánh giá", html);
        Assert.Contains("__RequestVerificationToken", html);
        using var reviews = await browser.Send(HttpMethod.Get, "/Reviews");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, reviews.StatusCode);
        Assert.True(outage.Attempts > 0, "The outage must actually have been exercised.");
    }

    private sealed class ReviewStorageOutage : DbConnectionInterceptor
    {
        private int attempts;
        public int Attempts => Volatile.Read(ref attempts);

        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result)
        {
            Interlocked.Increment(ref attempts);
            throw new TimeoutException("QA: storage unavailable");
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref attempts);
            throw new TimeoutException("QA: storage unavailable");
        }
    }

    [Fact]
    public async Task HomeAndLivenessRespondAndDbContextHasScopedSqlServerRegistration()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:PetHotelDb"] = "Server=.;Database=PetHotel;Integrated Security=True",
                    ["Auth:IpHashKey"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                    ["Auth:IpHashKeyVersion"] = "test",
                    ["Http:RedirectToHttps"] = "false"
                }));
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Contains("MyPet", await home.Content.ReadAsStringAsync());
        Assert.DoesNotContain(">Welcome<", await home.Content.ReadAsStringAsync());
        Assert.Contains("PetHotel.Web.styles.css", await home.Content.ReadAsStringAsync());
        Assert.Contains("/css/mypet/tokens.css?v=", await home.Content.ReadAsStringAsync());
        Assert.DoesNotContain("href=\"/css/site.css", await home.Content.ReadAsStringAsync());
        var marketing = await home.Content.ReadAsStringAsync();
        Assert.Contains("data-brand-home", marketing);
        Assert.Contains("id=\"home-stay\"", marketing);
        Assert.Contains("id=\"home-spa\"", marketing);
        Assert.Contains("id=\"home-care\"", marketing);
        Assert.Contains("mp-editorial-card", marketing);
        Assert.DoesNotContain("id=\"brand-film\"", marketing);
        Assert.DoesNotContain("data-brand-video", marketing);
        Assert.DoesNotContain("brand-film.mp4", marketing);
        var publicCopy = WebUtility.HtmlDecode(marketing);
        Assert.DoesNotContain("brand-media-note", publicCopy);
        Assert.DoesNotContain("Hình ảnh minh họa", publicCopy);
        Assert.DoesNotContain("Phim minh họa", publicCopy);
        Assert.Contains("id=\"media-source-note\"", publicCopy);
        Assert.Contains("không phải hình ảnh ghi lại tại cơ sở MyPet", publicCopy);
        Assert.Contains("href=\"/Stay/Search\"", marketing);
        Assert.Contains("href=\"/Grooming\"", marketing);
        Assert.Contains("href=\"/Help\"", marketing);
        Assert.Contains("/js/mypet/brand-home.js?v=", marketing);
        Assert.Contains("/css/mypet/brand-home.css?v=", marketing);
        foreach (var asset in new[] { "/PetHotel.Web.styles.css", "/css/site.css", "/lib/bootstrap/dist/css/bootstrap.min.css", "/css/mypet/brand-home.css", "/js/mypet/brand-home.js", "/lib/mypet/ScrollTrigger.min.js" })
        {
            using var response = await client.GetAsync(asset);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        using var live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);

        using var scope = factory.Services.CreateScope();
        using var otherScope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Same(db, scope.ServiceProvider.GetRequiredService<AppDbContext>());
        Assert.NotSame(db, otherScope.ServiceProvider.GetRequiredService<AppDbContext>());
        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", db.Database.ProviderName);
    }
}
