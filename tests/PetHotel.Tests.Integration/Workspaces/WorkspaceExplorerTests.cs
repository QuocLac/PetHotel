using System.Net;
using System.Text.RegularExpressions;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Navigation;

namespace PetHotel.Tests.Integration.Workspaces;

// Cookie/controller/Razor checks use AuthHost's named component double. They
// prove navigation framing, never SQL persistence or future-module authorization.
public sealed class WorkspaceExplorerTests
{
    [Fact]
    public void CatalogPreservesAllThirtyEightRoadmapIdsAndFutureState()
    {
        Assert.Equal(38, PlannedModuleCatalog.FeatureIds.Count);
        Assert.Equal(38, PlannedModuleCatalog.FeatureIds.Distinct().Count());
        Assert.DoesNotContain("DBA-001", PlannedModuleCatalog.FeatureIds);
        var admin = PlannedModuleCatalog.ForRole("ADMIN");
        Assert.Equal(38, admin.Count);
        Assert.Contains(admin, m => m.FeatureId == "PAY-02" && m.Available && m.Href == "/Admin/Finance");
        Assert.Equal(new[] { "CARE-02", "CARE-03", "CARE-04", "NOTI-02", "SEARCH-02" },
            admin.Where(m => m.Available && m.FeatureId is "CARE-02" or "CARE-03" or "CARE-04" or "NOTI-02" or "SEARCH-02")
                .Select(m => m.FeatureId).Order());
        Assert.Equal(new[] { "CARE-01", "PET-02", "PET-03" },
            admin.Where(m => m.Available && m.FeatureId is "CARE-01" or "PET-02" or "PET-03").Select(m => m.FeatureId).Order());
        Assert.Contains(admin, m => m.FeatureId == "BOOK-01" && m.Available && m.Href == "/Stay/Search");
        Assert.Contains(admin, m => m.FeatureId == "BOOK-02" && m.Available && m.Href == "/Admin/Bookings");
        Assert.Equal(new[]{"INV-01","PUB-02","PUB-03"},admin.Where(m=>m.Available&&m.FeatureId is "INV-01" or "PUB-02" or "PUB-03").Select(m=>m.FeatureId).Order());
        Assert.All(admin.Where(m => !m.Available), m => Assert.Equal("/Workspace/Modules/" + m.FeatureId, m.Href));
        Assert.Empty(PlannedModuleCatalog.ForRole("UNKNOWN"));
    }

    [Theory]
    [InlineData("CUSTOMER", "/Customer/Pets")]
    [InlineData("STAFF", "/Staff/Pets/Assigned")]
    [InlineData("ADMIN", "/Admin/Pets")]
    public void LivePetDestinationUsesCurrentRoleWorkspace(string role, string href)
    {
        Assert.Equal(href, Assert.Single(PlannedModuleCatalog.ForRole(role), m => m.FeatureId == "PET-01").Href);
        Assert.DoesNotContain(PlannedModuleCatalog.ForRole(role).Where(m => m.Available),
            m => role == "STAFF" && m.Href.StartsWith("/Admin/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("CUSTOMER")]
    [InlineData("STAFF")]
    public void NonAdminCatalogDoesNotOfferAdministrationOrProductionReconciliation(string role)
    {
        Assert.DoesNotContain(PlannedModuleCatalog.ForRole(role), m => m.FeatureId is "ADM-01" or "ADM-02" or "OPS-01" or "PAY-03");
        Assert.DoesNotContain(PlannedModuleCatalog.ForRole(role), m => m.Href.StartsWith("/Admin/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExplorerRequiresAnonymousChallengeAndRejectsRevokedSession()
    {
        await using var host = new AuthHost(); using var browser = host.Browser();
        using var anonymous = await browser.Send(HttpMethod.Get, "/Workspace/Search");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/Account/Login", anonymous.Headers.Location?.OriginalString);
        await browser.Login(); host.Accounts.Valid = false;
        using var revoked = await browser.Send(HttpMethod.Get, "/Workspace/Modules/PET-02");
        Assert.Equal(HttpStatusCode.Redirect, revoked.StatusCode);
        Assert.Contains("/Account/Login", revoked.Headers.Location?.OriginalString);
        Assert.DoesNotContain("Sức khỏe", await revoked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SearchIsAccentInsensitiveAndNeverExposesAnotherRoleTool()
    {
        await using var host = new AuthHost(); host.Accounts.User = host.Accounts.User with { Role = "STAFF" };
        using var browser = host.Browser(); await browser.Login();
        using var found = await browser.Send(HttpMethod.Get, "/Workspace/Search?q=thu%20cung");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var html = WebUtility.HtmlDecode(await found.Content.ReadAsStringAsync());
        Assert.Contains("Hồ sơ thú cưng", html);
        Assert.DoesNotContain(@"data-module-state=""planned""",html);
        Assert.DoesNotContain("data-module-id=\"ADM-01\"", html);
        Assert.DoesNotContain("href=\"/Admin/Users\"", html);
        Assert.True(found.Headers.CacheControl?.NoStore);
        using var isolated = await browser.Send(HttpMethod.Get, "/Workspace/Modules/ADM-01");
        Assert.Equal(HttpStatusCode.NotFound, isolated.StatusCode);
    }

    [Theory]
    [InlineData("unknown-query", "/Workspace/Search?CustomerId=other")]
    [InlineData("duplicate-query", "/Workspace/Search?q=pet&q=staff")]
    [InlineData("duplicate-page", "/Workspace/Search?page=1&page=2")]
    [InlineData("page-zero", "/Workspace/Search?page=0")]
    [InlineData("page-too-large", "/Workspace/Search?page=1001")]
    [InlineData("page-invalid", "/Workspace/Search?page=no")]
    [InlineData("control-character", "/Workspace/Search?q=%0C")]
    [InlineData("module-extra-query", "/Workspace/Modules/PET-02?role=ADMIN")]
    public async Task ExplorerRejectsUnexpectedInput(string caseId, string path)
    {
        Assert.NotEmpty(caseId);
        await using var host = new AuthHost(); using var browser = host.Browser(); await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CatalogPaginationIsBoundedStableAndPreservesSearch()
    {
        var total = WorkspaceNavigation.SearchDestinations("ADMIN").Count();
        Assert.True(total>12, "Fixture needs more than one live-results page.");
        await using var host=new AuthHost();host.Accounts.User=host.Accounts.User with{Role="ADMIN"};
        using var browser=host.Browser();await browser.Login();
        async Task<string> Page(int page)
        {
            using var response=await browser.Send(HttpMethod.Get, "/Workspace/Search?q=&page="+page);
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        }
        static string[] Cards(string html)=>Regex.Matches(html,
            @"class=""ws-module-card"" href=""([^""]+)""")
            .Select(m=>m.Groups[1].Value).ToArray();
        const int pageSize = 12;
        var pageCount = (total + pageSize - 1) / pageSize;
        var pages = new List<string>();
        for (var page = 1; page <= pageCount; page++)
        {
            var html = await Page(page);
            Assert.Equal(Math.Min(pageSize, total - (page - 1) * pageSize), Cards(html).Length);
            Assert.DoesNotContain(@"data-module-state=""planned""", html);
            pages.Add(html);
        }
        Assert.Equal(total, pages.SelectMany(Cards).Distinct().Count());
        Assert.Equal(Cards(pages[0]), Cards(await Page(1)));
        Assert.Contains("/Workspace/Search?q=&page=2", pages[0]);
        Assert.Contains("Trang trước", pages[1]);
        Assert.Equal(Cards(pages[^1]), Cards(await Page(999)));
        using var empty=await browser.Send(HttpMethod.Get,
            "/Workspace/Search?q=not-a-real-mypet-function&page=999");
        var emptyHtml=WebUtility.HtmlDecode(await empty.Content.ReadAsStringAsync());
        Assert.Contains("Chưa tìm thấy điều bạn cần",emptyHtml);
        Assert.Empty(Cards(emptyHtml));
    }

    [Theory]
    [InlineData("CUSTOMER", "/Stay/Search")]
    [InlineData("ADMIN", "/Stay/Search")]
    public async Task Book01NowRedirectsToRoleAppropriateLiveJourney(string role,string expected)
    {
        await using var host=new AuthHost();host.Accounts.User=host.Accounts.User with{Role=role};
        using var browser=host.Browser();await browser.Login();
        using var redirect=await browser.Send(HttpMethod.Get,"/Workspace/Modules/BOOK-01");
        Assert.Equal(HttpStatusCode.Redirect,redirect.StatusCode);
        Assert.Equal(expected,redirect.Headers.Location?.OriginalString);
        foreach (var query in new[] { "Đặt kỳ lưu trú", "BOOK-01", "Khám phá phòng phù hợp" })
        {
            using var lookup = await browser.Send(HttpMethod.Get, "/Workspace/Search?q=" + Uri.EscapeDataString(query));
            Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
            var html = WebUtility.HtmlDecode(await lookup.Content.ReadAsStringAsync());
            Assert.Single(Regex.Matches(html, @"class=""ws-module-card"" href=""/Stay/Search"" data-module-id=""BOOK-01"""));
            Assert.DoesNotContain(@"data-module-state=""planned""", html);
        }
    }

    [Theory]
    [InlineData("CUSTOMER", "PET-02", "/Customer/Pets")]
    [InlineData("CUSTOMER", "PET-03", "/Customer/Pets")]
    [InlineData("STAFF", "CARE-01", "/Staff/Bookings")]
    [InlineData("ADMIN", "CARE-01", "/Admin/Bookings")]
    [InlineData("CUSTOMER", "PAY-01", "/Customer/Bookings")]
    [InlineData("STAFF", "PAY-01", "/Staff/Bookings")]
    [InlineData("ADMIN", "PAY-01", "/Admin/Finance")]
    [InlineData("ADMIN", "PAY-03", "/Admin/Finance")]
    [InlineData("CUSTOMER", "BOOK-05", "/Customer/Bookings")]
    [InlineData("STAFF", "CARE-05", "/Staff/Bookings")]
    [InlineData("ADMIN", "BOOK-04", "/Admin/BookingChanges")]
    [InlineData("CUSTOMER", "CARE-02", "/Customer/Bookings")]
    [InlineData("CUSTOMER", "CARE-03", "/Customer/Bookings")]
    [InlineData("ADMIN", "CARE-04", "/Admin/Work?filter=incident")]
    [InlineData("STAFF", "SEARCH-02", "/Staff/Work")]
    [InlineData("CUSTOMER", "NOTI-02", "/Customer/Notifications")]
    public async Task FeaturesOpenTheExistingRoleScopedWorkList(string role, string featureId, string destination)
    {
        await using var host = new AuthHost();
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Workspace/Modules/" + featureId);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(destination, response.Headers.Location?.OriginalString);
        using var lookup = await browser.Send(HttpMethod.Get, "/Workspace/Search?q=" + featureId);
        var html = WebUtility.HtmlDecode(await lookup.Content.ReadAsStringAsync());
        Assert.Single(Regex.Matches(html, "class=\"ws-module-card\" href=\"" + Regex.Escape(destination) + "\""));
    }

    [Theory]
    [InlineData("CARE-05", "care")]
    [InlineData("INV-01", "directory")]

    public async Task PlannedScreensUsePetSpecificTemplatesWithoutBusinessForms(string featureId, string kind)
    {
        await using var host = new AuthHost(); host.Accounts.User = host.Accounts.User with { Role = "ADMIN" };
        using var browser = host.Browser(); await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Workspace/Modules/" + featureId);
        if(featureId=="INV-01")
        {
            Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
            Assert.Equal("/Admin/Inventory",response.Headers.Location!.OriginalString);
            return;
        }
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("data-template=\"" + kind + "\"", html);
        Assert.Contains("Khung trang, chức năng chưa mở.", html);
        var content = Regex.Match(html, "<main\\b[^>]*>([\\s\\S]*?)</main>").Groups[1].Value;
        Assert.NotEmpty(content); Assert.DoesNotContain("<form", content);
    }

    [Fact]
    public async Task LongSearchInputIsRejectedBeforeTrimming()
    {
        await using var host = new AuthHost(); using var browser = host.Browser(); await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Workspace/Search?q=" + Uri.EscapeDataString(new string(' ', 101)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PlannedPageIsExplicitReadOnlyAndLiveFeatureUsesRealRoute()
    {
        await using var host = new AuthHost(); using var browser = host.Browser(); await browser.Login();
        using var preview = await browser.Send(HttpMethod.Get, "/Workspace/Modules/PAY-02");
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var html = WebUtility.HtmlDecode(await preview.Content.ReadAsStringAsync());
        Assert.Contains("Khung giao diện dự kiến", html); Assert.Contains("Khung trang, chức năng chưa mở.", html);
        Assert.DoesNotContain("action=\"/Booking", html); Assert.DoesNotContain("data-fake", html);
        using var live = await browser.Send(HttpMethod.Get, "/Workspace/Modules/PET-01");
        Assert.Equal(HttpStatusCode.Redirect, live.StatusCode); Assert.Equal("/Customer/Pets", live.Headers.Location?.OriginalString);
        using var booking = await browser.Send(HttpMethod.Get, "/Workspace/Modules/BOOK-01");
        Assert.Equal(HttpStatusCode.Redirect, booking.StatusCode);
        Assert.Equal("/Stay/Search", booking.Headers.Location?.OriginalString);
        using var missing = await browser.Send(HttpMethod.Get, "/Workspace/Modules/NOT-A-FEATURE");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
