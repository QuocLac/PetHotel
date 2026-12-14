using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.Pets;

namespace PetHotel.Tests.Integration.Workspaces;

// HTTP/Razor component checks. Persistence and SQL concurrency are covered by the
// separately opted-in Development SQL suite, not by this contact service double.
internal sealed class PagedContacts : IEmergencyContactService
{
    public List<ContactData> Items { get; private set; } = Enumerable.Range(1,31).Select(i =>
        new ContactData(Guid.Parse($"11111111-2222-4333-8444-{i:D12}"),$"Liên hệ {i}","Người thân","0900000001",null,null,i,true)).ToList();
    public IReadOnlyList<Guid>? LastOrder { get; private set; }
    public int Reads { get; private set; }
    public int Writes { get; private set; }
    private int revision=1;
    private string Version=>Convert.ToBase64String(BitConverter.GetBytes(revision));
    private static bool Can(PetActor actor,Guid? owner)=>actor.UserId==PetComponentService.UserId&&actor.Stamp=="pet-component-stamp"&&
        (actor.Role=="CUSTOMER"&&owner is null||actor.Role=="ADMIN"&&owner==PetComponentService.OwnerId&&PetRules.Reason(actor));
    public Task<PetResult<ContactList>> ListContacts(PetActor actor,Guid? ownerId=null,CancellationToken ct=default)
    {
        Reads++;
        return Task.FromResult(Can(actor,ownerId)?PetResult<ContactList>.Ok(new(PetComponentService.OwnerId,Version,Items.ToArray())):PetResult<ContactList>.Denied());
    }
    public Task<PetResult<ContactList>> Reorder(PetActor actor,IReadOnlyList<Guid> order,string version,Guid? ownerId=null,CancellationToken ct=default)
    {
        if(!Can(actor,ownerId))return Task.FromResult(PetResult<ContactList>.Denied());
        if(version!=Version)return Task.FromResult(PetResult<ContactList>.Conflict());
        LastOrder=order.ToArray();Writes++;revision++;
        Items=order.Select((id,i)=>Items.Single(c=>c.Id==id) with{PriorityOrder=i+1}).ToList();
        return Task.FromResult(PetResult<ContactList>.Ok(new(PetComponentService.OwnerId,Version,Items.ToArray())));
    }
    public Task<PetResult<ContactList>> CreateContact(PetActor a,ContactInput i,string v,Guid? ownerId=null,CancellationToken ct=default)=>throw new NotSupportedException();
    public Task<PetResult<ContactList>> UpdateContact(PetActor a,Guid id,ContactInput i,string v,Guid? ownerId=null,CancellationToken ct=default)=>throw new NotSupportedException();
    public Task<PetResult<ContactList>> ContactState(PetActor a,Guid id,bool active,Guid? replacementId,string v,Guid? ownerId=null,CancellationToken ct=default)=>throw new NotSupportedException();
    public Task<PetResult<PetData>> Preferred(PetActor a,Guid id,Guid? contactId,string petVersion,string ownerVersion,Guid? ownerId=null,CancellationToken ct=default)=>throw new NotSupportedException();
}

public sealed class ContactPagingTests
{
    private static AuthHost Host(PagedContacts service,string role="CUSTOMER")
    {
        var host=new AuthHost(s=>{
            s.Replace(ServiceDescriptor.Singleton<IEmergencyContactService>(service));
            s.Replace(ServiceDescriptor.Singleton<PetHotel.Infrastructure.Application.Admin.IAdminService>(new PetHotel.Tests.Integration.Admin.AdminReadStub()));
        });
        host.Accounts.User=host.Accounts.User with{Id=PetComponentService.UserId,Stamp="pet-component-stamp",Role=role};
        return host;
    }
    private static Guid[] Ids(string html)=>Regex.Matches(html,"data-contact-id=\"([^\"]+)\"").Select(m=>Guid.Parse(m.Groups[1].Value)).ToArray();
    private static string Field(string html,string name)
    {
        var match=Regex.Match(html,"<input[^>]*name=\""+Regex.Escape(name)+"\"[^>]*value=\"([^\"]*)\"");
        Assert.True(match.Success,"Expected form field missing.");return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
    [Fact]
    public async Task CustomerContactPagesAreBoundedDistinctAndRetainWholeOwnerReplacementContext()
    {
        var service=new PagedContacts();await using var host=Host(service);using var browser=host.Browser();await browser.Login();
        var ids=new List<Guid>();
        for(var page=1;page<=3;page++)
        {
            using var response=await browser.Send(HttpMethod.Get,"/Customer/Contacts?page="+page);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            var html=await response.Content.ReadAsStringAsync();var current=Ids(html);Assert.Equal(page==3?7:12,current.Length);Assert.Empty(ids.Intersect(current));ids.AddRange(current);
            Assert.Contains($"value=\"{service.Items[^1].Id}\"",html); // Off-page replacements remain selectable.
            if(page==2){Assert.Contains("/Edit?page=2",html);Assert.Contains("/Customer/Contacts?page=1",html);Assert.Contains("/Customer/Contacts?page=3",html);}
        }
        Assert.Equal(service.Items.Select(c=>c.Id),ids);Assert.Equal(0,service.Writes);
    }
    [Theory]
    [InlineData("page=0")][InlineData("page=-1")][InlineData("page=1001")][InlineData("page=bad")]
    [InlineData("page=1&page=2")][InlineData("CustomerId=11111111-2222-4333-8444-000000000001")]
    public async Task ContactPagingRejectsInvalidDuplicateOrForgedOwnerQuery(string query)
    {
        var service=new PagedContacts();await using var host=Host(service);using var browser=host.Browser();await browser.Login();
        using var response=await browser.Send(HttpMethod.Get,"/Customer/Contacts?"+query);
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Equal(0,service.Reads);Assert.Equal(0,service.Writes);
    }
    [Fact]
    public async Task ContactPagingClampsAnOutgrownPageAndEditorKeepsReturnContext()
    {
        var service=new PagedContacts();await using var host=Host(service);using var browser=host.Browser();await browser.Login();
        using var outgrown=await browser.Send(HttpMethod.Get,"/Customer/Contacts?page=999");Assert.Equal(HttpStatusCode.OK,outgrown.StatusCode);
        var html=await outgrown.Content.ReadAsStringAsync();Assert.Equal(service.Items.Skip(24).Select(c=>c.Id),Ids(html));Assert.Contains("name=\"Page\" value=\"3\"",html);
        using var editor=await browser.Send(HttpMethod.Get,$"/Customer/Contacts/{service.Items[15].Id}/Edit?page=2");Assert.Equal(HttpStatusCode.OK,editor.StatusCode);
        var form=await editor.Content.ReadAsStringAsync();Assert.Equal("2",Field(form,"Page"));Assert.Contains("href=\"/Customer/Contacts?page=2\"",form);Assert.Equal(0,service.Writes);
    }
    [Fact]
    public async Task ContactReorderAcrossPageBoundaryUsesCompleteOrderAndReturnsToCurrentPage()
    {
        var service=new PagedContacts();var before=service.Items.Select(c=>c.Id).ToArray();await using var host=Host(service);using var browser=host.Browser();await browser.Login();
        using var page=await browser.Send(HttpMethod.Get,"/Customer/Contacts?page=2");var html=await page.Content.ReadAsStringAsync();
        using var response=await browser.Send(HttpMethod.Post,"/Customer/Contacts/Reorder",new(){["Page"]="2",["MoveId"]=before[12].ToString(),["Direction"]="up",["Version"]=Field(html,"Version"),["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken")});
        Assert.Equal(303,(int)response.StatusCode);Assert.Equal("/Customer/Contacts?page=2",response.Headers.Location?.OriginalString);
        (before[11],before[12])=(before[12],before[11]);Assert.Equal(before,service.LastOrder);Assert.Equal(1,service.Writes);
        using var reloaded=await browser.Send(HttpMethod.Get,"/Customer/Contacts?page=2");Assert.Equal(before.Skip(12).Take(12),Ids(await reloaded.Content.ReadAsStringAsync()));
    }
    [Fact]
    public async Task AdminContactPagingRequiresPostReasonOwnerAndAntiforgery()
    {
        var service=new PagedContacts();await using var host=Host(service,"ADMIN");using var browser=host.Browser();await browser.Login();
        var path=$"/Admin/Customers/{PetComponentService.OwnerId}/Contacts/View";
        using var get=await browser.Send(HttpMethod.Get,path);Assert.Contains(get.StatusCode,new[]{HttpStatusCode.NotFound,HttpStatusCode.MethodNotAllowed});
        using var noToken=await browser.Send(HttpMethod.Post,path,new(){["Page"]="2",["Reason"]="Kiểm tra liên hệ hỗ trợ"});Assert.Equal(HttpStatusCode.BadRequest,noToken.StatusCode);
        var token=await browser.Csrf("/Home/Admin");
        using var page=await browser.Send(HttpMethod.Post,path,new(){["Page"]="2",["Reason"]="Kiểm tra liên hệ hỗ trợ",["__RequestVerificationToken"]=token});
        Assert.Equal(HttpStatusCode.OK,page.StatusCode);var html=await page.Content.ReadAsStringAsync();Assert.Equal(service.Items.Skip(12).Take(12).Select(c=>c.Id),Ids(html));Assert.Contains("name=\"Page\" value=\"3\"",html);Assert.DoesNotContain("href=\"/Admin/Customers/",html);
        using var missingReason=await browser.Send(HttpMethod.Post,path,new(){["Page"]="2",["__RequestVerificationToken"]=token});Assert.Equal(HttpStatusCode.NotFound,missingReason.StatusCode);
        using var foreign=await browser.Send(HttpMethod.Post,$"/Admin/Customers/{Guid.NewGuid()}/Contacts/View",new(){["Page"]="2",["Reason"]="Kiểm tra liên hệ hỗ trợ",["__RequestVerificationToken"]=token});Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);
        using var invalid=await browser.Send(HttpMethod.Post,path,new(){["Page"]="1001",["Reason"]="Kiểm tra liên hệ hỗ trợ",["__RequestVerificationToken"]=token});Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);Assert.Equal(0,service.Writes);
    }
}
