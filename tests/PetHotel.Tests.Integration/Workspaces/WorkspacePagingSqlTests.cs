using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Persistence.Workspaces;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.Pets;

namespace PetHotel.Tests.Integration.Workspaces;

[Collection("PET001 Development SQL")]
public sealed class WorkspacePagingSqlTests
{
    private static string Field(string html,string name)
    {
        var match=Regex.Match(html,"<input[^>]*name=\""+Regex.Escape(name)+"\"[^>]*value=\"([^\"]*)\"");
        Assert.True(match.Success,"Required form field missing.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
    private static Guid[] ContactIds(string html)=>Regex.Matches(html,"data-contact-id=\"([^\"]+)\"").Select(m=>Guid.Parse(m.Groups[1].Value)).ToArray();

    [PetDevelopmentFact]
    public async Task DevelopmentStaffWorkPagesAreBoundedStableCompleteAndAccountScoped()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();
        for(var i=0;i<25;i++)await f.NewPet();
        var foreign=await f.NewPet(f.Other);
        Guid[] expected;
        await using(var db=await f.Fresh())expected=await db.Pets.AsNoTracking().Where(p=>p.CustomerId==f.CustomerId&&p.IsActive).Select(p=>p.Id).ToArrayAsync();
        Assert.True(expected.Length>24);
        var actor=new WorkspaceActor(f.Staff.UserId,f.Staff.Stamp,f.Staff.Role,f.RunTag);
        await using(var db=await f.Fresh())
        {
            var reader=new SqlWorkspaceReader(db,TimeProvider.System);
            var first=await reader.Read(actor,page:1);var second=await reader.Read(actor,page:2);var repeated=await reader.Read(actor,page:1);
            Assert.Equal(200,first.Status);Assert.Equal(200,second.Status);Assert.Equal(200,repeated.Status);
            Assert.Equal(expected.Length,first.TotalWork);Assert.Equal(expected.Length,second.TotalWork);
            Assert.Equal(24,first.Work.Count);Assert.Equal(expected.Length-24,second.Work.Count);
            Assert.Empty(first.Work.Select(w=>w.PetId).Intersect(second.Work.Select(w=>w.PetId)));
            var all=first.Work.Concat(second.Work).Select(w=>w.PetId).ToArray();
            Assert.Equal(expected.Order(),all.Order());Assert.DoesNotContain(foreign.Id,all);
            Assert.Equal(first.Work.Select(w=>w.PetId),repeated.Work.Select(w=>w.PetId));
            var pastEnd=await reader.Read(actor,page:3);Assert.Equal(200,pastEnd.Status);Assert.Equal(2,pastEnd.Page);Assert.Equal(second.Work.Select(w=>w.PetId),pastEnd.Work.Select(w=>w.PetId));Assert.Equal(expected.Length,pastEnd.TotalWork);
            Assert.Equal(403,(await reader.Read(actor with{Stamp="revoked"},page:2)).Status);
        }
        await using var host=new PetDevelopmentHost(f.Runtime);
        using var browser=new Browser(host.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));
        using var login=await browser.Post("Login",new(){["Email"]=f.Emails["staff"],["Password"]=f.Password});Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
        using var invalid=await browser.Send(HttpMethod.Get,"/Staff/Pets/Assigned?page=0");Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        using var duplicate=await browser.Send(HttpMethod.Get,"/Staff/Pets/Assigned?page=1&page=2");Assert.Equal(HttpStatusCode.BadRequest,duplicate.StatusCode);
        using var forged=await browser.Send(HttpMethod.Get,$"/Staff/Pets/Assigned?page=2&CustomerId={f.OtherId}");Assert.Equal(HttpStatusCode.BadRequest,forged.StatusCode);
        using var actual=await browser.Send(HttpMethod.Get,"/Staff/Pets/Assigned?page=2");Assert.Equal(HttpStatusCode.OK,actual.StatusCode);
        var html=await actual.Content.ReadAsStringAsync();Assert.Equal(expected.Length-24,Regex.Matches(html,"data-pet-id=\"").Count);Assert.DoesNotContain(foreign.Id.ToString(),html);
    }

    [PetDevelopmentFact]
    public async Task DevelopmentContactPagesAndCrossPageReorderPersistThroughRealIdentityAndSql()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();
        for(var i=0;i<25;i++)await f.NewContact();
        var foreign=await f.NewContact(f.Other);
        Guid[] before;
        await using(var db=await f.Fresh())before=await db.EmergencyContacts.AsNoTracking().Where(c=>c.CustomerId==f.CustomerId&&c.IsActive).OrderBy(c=>c.PriorityOrder).ThenBy(c=>c.CreatedAtUtc).ThenBy(c=>c.Id).Select(c=>c.Id).ToArrayAsync();
        Assert.Equal(25,before.Length);
        await using var host=new PetDevelopmentHost(f.Runtime);
        using var browser=new Browser(host.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));
        using var login=await browser.Post("Login",new(){["Email"]=f.Emails["customer"],["Password"]=f.Password});Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
        using var first=await browser.Send(HttpMethod.Get,"/Customer/Contacts?page=1");using var second=await browser.Send(HttpMethod.Get,"/Customer/Contacts?page=2");
        Assert.Equal(HttpStatusCode.OK,first.StatusCode);Assert.Equal(HttpStatusCode.OK,second.StatusCode);
        var firstHtml=await first.Content.ReadAsStringAsync();var secondHtml=await second.Content.ReadAsStringAsync();var firstIds=ContactIds(firstHtml);var secondIds=ContactIds(secondHtml);
        Assert.Equal(12,firstIds.Length);Assert.Equal(12,secondIds.Length);Assert.Empty(firstIds.Intersect(secondIds));Assert.Equal(before.Take(12),firstIds);Assert.Equal(before.Skip(12).Take(12),secondIds);
        Assert.DoesNotContain(foreign.Id.ToString(),firstHtml);Assert.DoesNotContain(foreign.Id.ToString(),secondHtml);
        using var forbidden=await browser.Send(HttpMethod.Get,$"/Customer/Contacts?page=2&CustomerId={f.OtherId}");Assert.Equal(HttpStatusCode.BadRequest,forbidden.StatusCode);
        using var foreignEditor=await browser.Send(HttpMethod.Get,$"/Customer/Contacts/{foreign.Id}/Edit?page=2");Assert.Equal(HttpStatusCode.NotFound,foreignEditor.StatusCode);
        using var moved=await browser.Send(HttpMethod.Post,"/Customer/Contacts/Reorder",new(){["Page"]="2",["MoveId"]=before[12].ToString(),["Direction"]="up",["Version"]=Field(secondHtml,"Version"),["__RequestVerificationToken"]=Field(secondHtml,"__RequestVerificationToken")});
        Assert.Equal(303,(int)moved.StatusCode);Assert.Equal("/Customer/Contacts?page=2",moved.Headers.Location?.OriginalString);
        (before[11],before[12])=(before[12],before[11]);
        await using(var fresh=await f.Fresh())
        {
            var saved=await fresh.EmergencyContacts.AsNoTracking().Where(c=>c.CustomerId==f.CustomerId&&c.IsActive).OrderBy(c=>c.PriorityOrder).ThenBy(c=>c.CreatedAtUtc).ThenBy(c=>c.Id).Select(c=>c.Id).ToArrayAsync();
            Assert.Equal(before,saved);Assert.Equal(f.OtherId,await fresh.EmergencyContacts.Where(c=>c.Id==foreign.Id).Select(c=>c.CustomerId).SingleAsync());
            Assert.True(await fresh.AuditLogs.AnyAsync(a=>a.ActorUserId==f.Customer.UserId&&a.ActionCode=="CONTACT_REORDERED"));
        }
        using var reloaded=await browser.Send(HttpMethod.Get,"/Customer/Contacts?page=2");Assert.Equal(HttpStatusCode.OK,reloaded.StatusCode);Assert.Equal(before.Skip(12).Take(12),ContactIds(await reloaded.Content.ReadAsStringAsync()));
    }
}
