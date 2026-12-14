using System.Net;
using System.Text.RegularExpressions;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Navigation;

namespace PetHotel.Tests.Integration.Workspaces;

// Public/controller/Razor component checks; no SQL or private-user search.
public sealed class PublicExplorerTests
{
    [Fact]
    public void GroomingDestinationsFollowRoleTasksAndHaveOneActiveLink()
    {
        var customer = WorkspaceNavigation.Links("CUSTOMER");
        var staff = WorkspaceNavigation.Links("STAFF");
        var admin = WorkspaceNavigation.Links("ADMIN");
        Assert.Equal("/Customer/Grooming/New", Assert.Single(customer, link =>
            WorkspaceNavigation.Active(link, "/Customer/Grooming/Quote")).Href);
        Assert.Equal("/Admin/Grooming/Settings", Assert.Single(admin, link =>
            WorkspaceNavigation.Active(link, "/Admin/Grooming/Settings")).Href);
        Assert.Equal("/Admin/Finance", Assert.Single(admin, link =>
            WorkspaceNavigation.Active(link, "/Admin/Grooming/Transfers")).Href);
        Assert.DoesNotContain(customer, link => link.Href.StartsWith("/Admin/Grooming", StringComparison.Ordinal));
        Assert.Contains(staff, link => link.Href == "/Staff/Grooming");
        Assert.Contains(WorkspaceNavigation.SearchDestinations("CUSTOMER"), module => module.Href == "/Customer/Grooming/New");
    }

    [Theory]
    [InlineData("/Admin/Finance", "/Admin/Finance")]
    [InlineData("/Admin/OnlinePayments", "/Admin/Finance")]
    [InlineData("/Admin/OnlinePayments/11111111-1111-1111-1111-111111111111", "/Admin/Finance")]
    [InlineData("/Admin/Payments", "/Admin/Finance")]
    [InlineData("/Admin/Grooming/Transfers", "/Admin/Finance")]
    [InlineData("/Admin/Grooming/Settings", "/Admin/Grooming/Settings")]
    public void FinanceNavigationHasOneActiveDestination(string path, string expected)
    {
        var finance = Assert.Single(WorkspaceNavigation.Sections("ADMIN"), group => group.Key == "finance");
        Assert.Equal("/Admin/Finance", Assert.Single(finance.Links).Href);
        Assert.Equal("Quản lý thanh toán", finance.Links[0].Label);
        Assert.DoesNotContain(finance.Links, link => link.Label.Contains("VNPay", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(expected, Assert.Single(WorkspaceNavigation.Links("ADMIN"), link =>
            WorkspaceNavigation.Active(link, path)).Href);
        Assert.Single(WorkspaceNavigation.SearchDestinations("ADMIN"), link => link.Href == "/Admin/Finance");
        Assert.DoesNotContain(WorkspaceNavigation.SearchDestinations("CUSTOMER"), link =>
            link.Href.StartsWith("/Admin/Finance", StringComparison.Ordinal));
        Assert.DoesNotContain(WorkspaceNavigation.SearchDestinations("STAFF"), link =>
            link.Href.StartsWith("/Admin/Finance", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublicHomeRendersOneAccessibleMascotWithNonSubmittingControlsAndFallback()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Single(Regex.Matches(html, "<aside\\b[^>]*\\bdata-pet-mascot(?:\\s|=|>)[^>]*>"));
        var root = Regex.Match(html, "<aside\\b[^>]*\\bdata-pet-mascot(?:\\s|=|>)[^>]*>").Value;
        Assert.Contains("data-mascot-renderer=\"fallback\"", root);
        Assert.Contains("data-mascot-motion=\"paused\"", root);
        var fallback = Assert.Single(Regex.Matches(html, "<img\\b[^>]*\\bdata-mascot-fallback[^>]*>").Cast<Match>()).Value;
        Assert.Matches("alt=\"[^\"]+\"", fallback);
        Assert.Contains("src=\"/images/mypet/may-mascot.svg\"", fallback);
        using var image = await browser.Send(HttpMethod.Get, "/images/mypet/may-mascot.svg");
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/svg+xml", image.Content.Headers.ContentType?.MediaType);
        var canvas = Regex.Match(html, "<canvas\\b[^>]*\\bdata-mascot-canvas[^>]*>").Value;
        Assert.Contains("aria-hidden=\"true\"", canvas);
        foreach (var control in new[] { "wave", "pause" })
        {
            var button = Assert.Single(Regex.Matches(html, "<button\\b[^>]*\\bdata-mascot-" + control + "(?:\\s|=|>)[^>]*>").Cast<Match>()).Value;
            Assert.Contains("type=\"button\"", button); Assert.Matches("aria-label=\"[^\"]+\"", button);
            if (control == "pause") Assert.Contains("aria-pressed=\"false\"", button);
        }
        var controls = Regex.Match(html, "<div\\b[^>]*\\bdata-mascot-controls[^>]*>").Value;
        Assert.Matches("\\bhidden(?:\\s|=|>)", controls);
    }

    [Fact]
    public async Task PublicHomeLoadsVersionedMascotAssetsOnceAndServesThemLocally()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var css = Assert.Single(Regex.Matches(html, "<link\\b[^>]*href=\"(/css/mypet/pet-mascot\\.css\\?v=[^\"]+)\"[^>]*>").Cast<Match>());
        var js = Assert.Single(Regex.Matches(html, "<script\\b[^>]*src=\"(/js/pet-mascot\\.js\\?v=[^\"]+)\"[^>]*>").Cast<Match>());
        Assert.Contains("type=\"module\"", js.Value);
        using var stylesheet = await browser.Send(HttpMethod.Get, WebUtility.HtmlDecode(css.Groups[1].Value));
        Assert.Equal(HttpStatusCode.OK, stylesheet.StatusCode); Assert.Equal("text/css", stylesheet.Content.Headers.ContentType?.MediaType);
        var styleText = await stylesheet.Content.ReadAsStringAsync();
        Assert.Contains("prefers-reduced-motion", styleText); Assert.Contains(".pet-mascot-fallback", styleText);
        using var module = await browser.Send(HttpMethod.Get, WebUtility.HtmlDecode(js.Groups[1].Value));
        Assert.Equal(HttpStatusCode.OK, module.StatusCode);
        Assert.Contains(module.Content.Headers.ContentType?.MediaType, new[] { "text/javascript", "application/javascript" });
        Assert.Contains("data-pet-mascot", await module.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    [InlineData("/Account/ForgotPassword")]
    [InlineData("/Explore")]
    public async Task OtherPublicAndAuthPagesDoNotLoadHomeMascot(string path)
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoHomeMascot(await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("CUSTOMER", "/Home/Customer")]
    [InlineData("STAFF", "/Home/Staff")]
    [InlineData("ADMIN", "/Home/Admin")]
    public async Task RoleWorkspacesDoNotLoadHomeMascotOrChangePrivateChallenge(string role, string path)
    {
        await using var host = new AuthHost(); host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        using var anonymous = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode); Assert.Contains("/Account/Login", anonymous.Headers.Location?.OriginalString);
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
        AssertNoHomeMascot(await response.Content.ReadAsStringAsync());
    }

    private static void AssertNoHomeMascot(string html)
    {
        Assert.DoesNotContain("data-pet-mascot", html);
        Assert.DoesNotContain("/js/pet-mascot.js", html);
        Assert.DoesNotContain("/css/mypet/pet-mascot.css", html);
    }

    [Fact]
    public void PublicCatalogIncludesGroomingAndKeepsPrivateWorkspacesOut()
    {
        var publicEntries = PlannedModuleCatalog.PublicDestinations;
        Assert.Equal(8, publicEntries.Count);
        Assert.Equal(new[] { "/", "/Account/Login", "/Account/Register", "/Stay/Search", "/Grooming", "/About", "/Pricing", "/Contact" }, publicEntries.Where(m => m.Available).Select(m => m.Href));
        Assert.DoesNotContain(publicEntries, m => !m.Available);
        Assert.DoesNotContain(publicEntries, m => m.Href.StartsWith("/Admin/", StringComparison.Ordinal) || m.Href.StartsWith("/Staff/", StringComparison.Ordinal));
        Assert.Equal(38, PlannedModuleCatalog.FeatureIds.Distinct().Count());
    }

    [Fact]
    public async Task AnonymousSearchUsesPublicLinksAndPreservesPrivateChallenge()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Explore");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("action=\"/Explore\"", html);
        Assert.Contains("href=\"/Account/Login\"", html); Assert.Contains("href=\"/Account/Register\"", html);
        Assert.Contains("href=\"/Stay/Search\"", html);
        Assert.Contains("href=\"/Grooming\"", html);
        Assert.DoesNotContain("href=\"/Admin/", html); Assert.DoesNotContain("href=\"/Staff/", html);
        Assert.DoesNotContain("data-module-id=\"ADM-01\"", html);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var privateSearch = await browser.Send(HttpMethod.Get, "/Workspace/Search");
        Assert.Equal(HttpStatusCode.Redirect, privateSearch.StatusCode);
        Assert.Contains("/Account/Login", privateSearch.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task PublicFunctionSearchIsAccentInsensitiveAndBounded()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        foreach (var query in new[] { "khong gian", "Không gian", "dat phong" })
        {
            using var found = await browser.Send(HttpMethod.Get, "/Explore?q=" + Uri.EscapeDataString(query));
            Assert.Equal(HttpStatusCode.OK, found.StatusCode);
            var html = WebUtility.HtmlDecode(await found.Content.ReadAsStringAsync());
            Assert.Matches("(?s)<a class=\"ws-module-card\" href=\"/Stay/Search\"[^>]*>.*?<h2>Đặt kỳ lưu trú</h2>", html);
        }
        using var latePage = await browser.Send(HttpMethod.Get, "/Explore?page=999");
        Assert.Equal(HttpStatusCode.OK, latePage.StatusCode);
        var lateHtml = WebUtility.HtmlDecode(await latePage.Content.ReadAsStringAsync());
        Assert.Equal(8, Regex.Matches(lateHtml, "class=\"ws-module-card\"").Count);
        Assert.Contains("Trang 1 / 1", lateHtml);
        using var tooLong = await browser.Send(HttpMethod.Get, "/Explore?q=" + Uri.EscapeDataString(new string(' ', 101)));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Theory]
    [InlineData("forged-role", "/Explore?role=ADMIN")]
    [InlineData("private-owner", "/Explore?CustomerId=other")]
    [InlineData("duplicate-query", "/Explore?q=one&q=two")]
    [InlineData("duplicate-page", "/Explore?page=1&page=2")]
    [InlineData("invalid-page", "/Explore?page=no")]
    [InlineData("zero-page", "/Explore?page=0")]
    [InlineData("excessive-page", "/Explore?page=1001")]
    [InlineData("control-character", "/Explore?q=%0C")]
    [InlineData("module-forged-role", "/Explore/Modules/PUB-02?role=ADMIN")]
    public async Task PublicExplorerRejectsUnexpectedInput(string caseId, string path)
    {
        Assert.NotEmpty(caseId);
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("PUB-01", "directory")]
    [InlineData("PUB-02", "lodging")]
    [InlineData("PUB-03", "finance")]
    [InlineData("PUB-04", "directory")]
    public async Task PublicModuleFramesAreAnonymousAndHaveNoBusinessForms(string featureId, string template)
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Explore/Modules/" + featureId);
        if(featureId is "PUB-01" or "PUB-02" or "PUB-03" or "PUB-04")
        {
            Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
            Assert.Equal(featureId switch { "PUB-01"=>"/About", "PUB-02"=>"/Rooms", "PUB-03"=>"/Pricing", _=>"/Contact" },response.Headers.Location!.OriginalString);
            return;
        }
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("data-template=\"" + template + "\"", html);
        Assert.Contains("Khung trang, chức năng chưa mở.", html);
        var content = Regex.Match(html, "<main\\b[^>]*>([\\s\\S]*?)</main>").Groups[1].Value;
        Assert.DoesNotContain("<form", content);
        Assert.DoesNotContain("href=\"/Admin/", content);
    }

    [Theory]
    [InlineData("ADM-01")]
    [InlineData("PET-01")]
    [InlineData("CARE-02")]
    [InlineData("UNKNOWN")]
    public async Task PublicModuleRouteNeverExposesPrivateOrUnknownFeatures(string featureId)
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Explore/Modules/" + featureId);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
