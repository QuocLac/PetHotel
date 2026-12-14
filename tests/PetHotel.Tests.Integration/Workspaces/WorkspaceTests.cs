using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Persistence.Workspaces;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.Pets;
using PetHotel.Web.Navigation;

namespace PetHotel.Tests.Integration.Workspaces;

internal sealed class WorkspaceStub:IWorkspaceReader
{
    public Task<WorkspaceSnapshot> Read(WorkspaceActor actor,int days=30,int page=1,CancellationToken ct=default)=>Task.FromResult(new WorkspaceSnapshot{Role=actor.Role,Name="Nguyễn Ánh",Days=days==7?7:30,CapturedAt=DateTimeOffset.UtcNow,Metrics=[],Work=actor.Role=="STAFF"?[new(PetComponentService.PetId,"Mây","DOG","PET-COMPONENT-ONLY","SUPPORT",PetComponentService.WorkId,DateTime.UtcNow)]:[],TotalWork=actor.Role=="STAFF"?1:0});
}
public sealed class WorkspaceTests
{
    [Theory]
    [InlineData("ADMIN","INV-01","/Admin/Inventory")]
    [InlineData("STAFF","INV-01","/Staff/Rooms")]
    [InlineData("CUSTOMER","PUB-02","/Stay/Search")]
    [InlineData("ADMIN","PUB-03","/Admin/Pricing")]
    [InlineData("STAFF","PUB-03","/Pricing")]
    public async Task G01LegacyWorkspaceLinksRedirectAndRemainSearchable(string role,string feature,string target)
    {
        Assert.Contains(WorkspaceNavigation.SearchDestinations(role), destination => destination.Href == target);
        await using var h=new AuthHost();h.Accounts.User=h.Accounts.User with{Role=role};using var b=h.Browser();await b.Login();using var r=await b.Send(HttpMethod.Get,"/Workspace/Modules/"+feature);Assert.Equal(System.Net.HttpStatusCode.Redirect,r.StatusCode);Assert.Equal(target,r.Headers.Location!.OriginalString);Assert.Equal(38,PlannedModuleCatalog.FeatureIds.Distinct().Count());
    }
    [Theory]
    [InlineData("CUSTOMER","/Customer/Pets")]
    [InlineData("STAFF","/Staff/Pets/Assigned")]
    [InlineData("ADMIN","/Admin/Users")]
    public void RoleCatalogContainsOnlyImplementedRoleTools(string role,string expected)
    {
        var links=WorkspaceNavigation.Links(role);Assert.Contains(links,l=>l.Href==expected);
        Assert.DoesNotContain(links,l=>l.Href.StartsWith(role=="ADMIN"?"/Customer":role=="STAFF"?"/Admin":"/Staff"));
        Assert.DoesNotContain(links,l=>l.Href.Contains("Logout"));Assert.Empty(WorkspaceNavigation.Links("unknown"));
    }
    [Fact]
    public void ActiveNavigationUsesPathBoundariesAndOnePrimarySection()
    {
        Assert.Single(WorkspaceNavigation.Links("ADMIN"),l=>WorkspaceNavigation.Active(l,"/Admin/Users/CreateStaff"));
        Assert.Single(WorkspaceNavigation.Links("CUSTOMER"),l=>WorkspaceNavigation.Active(l,"/Customer/Pets/New"));
        Assert.Single(WorkspaceNavigation.Links("STAFF"),l=>WorkspaceNavigation.Active(l,"/Staff/Pets/Lookup"));
        Assert.DoesNotContain(WorkspaceNavigation.Links("ADMIN"),l=>WorkspaceNavigation.Active(l,"/Admin/UsersFake"));
    }
    [Theory]
    [InlineData("CUSTOMER", "/Customer/Bookings", "Đơn lưu trú của tôi")]
    [InlineData("STAFF", "/Staff/Bookings", "Ca lưu trú được giao")]
    [InlineData("ADMIN", "/Admin/Bookings", "Điều phối lưu trú")]
    public async Task SidebarShowsOneBookingEntryAndOnlyRealRoleTasks(string role, string bookingPath, string bookingLabel)
    {
        await using var host = new AuthHost();
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();
        await browser.Login();
        using var response = await browser.Send(HttpMethod.Get, "/Home/" + role);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var sidebar = System.Text.RegularExpressions.Regex.Match(html, "<aside[^>]*id=\"workspace-sidebar\"[\\s\\S]*?</aside>").Value;
        Assert.NotEmpty(sidebar);
        var hrefs = System.Text.RegularExpressions.Regex.Matches(sidebar, "<a\\b[^>]*\\bhref=\"([^\"]+)\"")
            .Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(hrefs.Length, hrefs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Single(hrefs, href => href == bookingPath);
        Assert.Contains(bookingLabel, sidebar);
        Assert.DoesNotContain("/Workspace/Modules/", sidebar);
        Assert.DoesNotContain("Thanh toán lưu trú", sidebar);
        Assert.DoesNotContain("Thanh toán trực tuyến", sidebar);
        Assert.DoesNotContain("/Admin/Payments", hrefs);
        Assert.Equal(role == "ADMIN", hrefs.Contains("/Admin/Finance"));
        Assert.Equal(role == "ADMIN", hrefs.Contains("/Admin/BookingChanges"));
        if (role == "STAFF")
        {
            Assert.Contains("/Staff/Work", hrefs);
            Assert.DoesNotContain("/Staff/Work?filter=incident", hrefs);
        }
        var searchable = WorkspaceNavigation.SearchDestinations(role);
        Assert.Equal(bookingLabel, Assert.Single(searchable, destination => destination.Href == bookingPath).Title);
    }

    [Theory]
    [InlineData("CUSTOMER", "/Customer/Bookings/New", "/Stay/Search")]
    [InlineData("CUSTOMER", "/Customer/Bookings/Quote", "/Stay/Search")]
    [InlineData("CUSTOMER", "/Customer/Bookings/Edit", "/Stay/Search")]
    [InlineData("CUSTOMER", "/Customer/Bookings/761fdf9d-3529-4db9-a599-ae37f8ee31f2", "/Customer/Bookings")]
    [InlineData("CUSTOMER", "/Customer/Bookings/761fdf9d-3529-4db9-a599-ae37f8ee31f2/Journey", "/Customer/Bookings")]
    [InlineData("ADMIN", "/Admin/Bookings/761fdf9d-3529-4db9-a599-ae37f8ee31f2", "/Admin/Bookings")]
    [InlineData("ADMIN", "/Admin/BookingChanges", "/Admin/BookingChanges")]
    [InlineData("ADMIN", "/Admin/Payments", "/Admin/Finance")]
    [InlineData("ADMIN", "/Admin/OnlinePayments", "/Admin/Finance")]
    [InlineData("STAFF", "/Staff/Bookings/761fdf9d-3529-4db9-a599-ae37f8ee31f2", "/Staff/Bookings")]
    public void BookingPageHighlightsOneNavigationDestination(string role, string path, string expected)
    {
        var links = WorkspaceNavigation.Sections(role).SelectMany(section => section.Links);
        Assert.Equal(expected, Assert.Single(links, link => WorkspaceNavigation.Active(link, path)).Href);
    }
    [Fact]
    public async Task SharedShellGroupsAccountActionsAndRemovesStrayNavigation()
    {
        await using var f=new AuthHost();f.Accounts.User=f.Accounts.User with{Role="STAFF"};using var b=f.Browser();await b.Login();
        using var response=await b.Send(HttpMethod.Get,"/Home/Staff");Assert.Equal(System.Net.HttpStatusCode.OK,response.StatusCode);
        var html=System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains("workspace-account-menu",html);Assert.Contains("workspace-sidebar",html);Assert.Contains("Hồ sơ thú cưng được giao",html);
        Assert.DoesNotContain("Hồ sơ trong ca chăm sóc",html);Assert.DoesNotContain("dock-logout",html);Assert.Contains("/Account/Logout",html);
        Assert.DoesNotContain("name=\"WorkId\" type=\"text\"",html);
        Assert.Contains("data-nav-level=\"1\"",html);Assert.Contains("data-nav-level=\"2\"",html);
        var primary=System.Text.RegularExpressions.Regex.Match(html,"<nav[^>]*data-nav-level=\"1\"[^>]*>[\\s\\S]*?</nav>").Value;
        Assert.DoesNotContain("Chức năng",primary);Assert.DoesNotContain("/Staff/Pets",primary);
        Assert.Contains("ws-sidebar-edge",html);
    }
}
[Collection("PET001 Development SQL")]
public sealed class WorkspaceSqlTests
{
    [PetDevelopmentFact]
    public async Task ActualSqlWorkspaceUsesAccountAssignmentAndFreshSession()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();
        WorkspaceActor Actor(PetHotel.Infrastructure.Application.Pets.PetActor p)=>new(p.UserId,p.Stamp,p.Role,p.Correlation);
        await using(var db=await f.Fresh())
        {
            var reader=new SqlWorkspaceReader(db,TimeProvider.System);
            var customer=await reader.Read(Actor(f.Customer));Assert.Equal(200,customer.Status);Assert.All(customer.Pets,p=>Assert.Equal(f.CustomerId,p.OwnerId));
            var admin=await reader.Read(Actor(f.Admin),7);Assert.Equal(200,admin.Status);Assert.Equal(7,admin.Trend.Count);Assert.Equal(4,admin.Metrics.Count);
            var staff=await reader.Read(Actor(f.Staff));Assert.Equal(200,staff.Status);Assert.NotEmpty(staff.Work);Assert.Contains(staff.Work,w=>w.PetId==f.Receipt.AssignedSupportPetId);Assert.All(staff.Work,w=>Assert.Contains(w.Kind,new[]{"STAY","BOOKING","SUPPORT"}));
            var foreign=await f.NewPet(f.Other);var refreshed=await reader.Read(Actor(f.Staff));Assert.DoesNotContain(refreshed.Work,w=>w.PetId==foreign.Id);
            Assert.Equal(403,(await reader.Read(Actor(f.Customer) with{Stamp="revoked"})).Status);
            Assert.Equal(403,(await reader.Read(Actor(f.Customer) with{Role="ADMIN"})).Status);
        }
        await f.ChangeOwnedWorkState(closeTicket:true);
        await using(var db=await f.Fresh())
        {
            var staff=await new SqlWorkspaceReader(db,TimeProvider.System).Read(Actor(f.Staff));Assert.DoesNotContain(staff.Work,w=>w.PetId==f.Receipt.AssignedSupportPetId);
            Assert.True(await db.AuditLogs.AnyAsync(a=>a.ActorUserId==f.Staff.UserId&&a.ActionCode=="PET_ASSIGNED_WORK_LIST_VIEWED"));
        }
    }
}
