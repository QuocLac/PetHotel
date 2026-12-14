using System.Net;
using System.Text.RegularExpressions;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Pets;

public sealed class PetHttpTests
{
    private static string Field(string html, string name)
    {
        var m = Regex.Match(html, "<input[^>]*name=\"" + Regex.Escape(name) + "\"[^>]*value=\"([^\"]*)\"");
        Assert.True(m.Success, "Expected named form input: " + name);
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }
    [Theory]
    [InlineData("/Customer/Pets")]
    [InlineData("/Customer/Pets/New")]
    [InlineData("/Customer/Contacts")]
    [InlineData("/Staff/Pets/Lookup")]
    [InlineData("/Admin/Pets")]
    public async Task AnonymousRoutesChallengeWithoutPetDisclosure(string path)
    {
        await using var f = new PetComponentFixture();
        using var b = f.Host.Browser(); using var r = await b.Send(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode); Assert.Contains("/Account/Login", r.Headers.Location!.OriginalString);
        Assert.DoesNotContain("PET-COMPONENT-ONLY", await r.Content.ReadAsStringAsync());
    }
    [Theory]
    [InlineData("CUSTOMER", "/Staff/Pets/Lookup")]
    [InlineData("STAFF", "/Customer/Pets")]
    [InlineData("ADMIN", "/Customer/Contacts")]
    [InlineData("STAFF", "/Admin/Pets")]
    [InlineData("CUSTOMER", "/Admin/Pets")]
    public async Task RoleBoundaryDeniesOtherWorkspaceWithoutPetDisclosure(string role, string path)
    {
        await using var f = new PetComponentFixture(role); using var b = f.Host.Browser(); await b.Login();
        using var r = await b.Send(HttpMethod.Get, path);
        Assert.True(r.StatusCode == HttpStatusCode.Forbidden || r.StatusCode == HttpStatusCode.Redirect && r.Headers.Location!.OriginalString.Contains("/Account/AccessDenied"),
            "Role boundary must deny rather than serve another workspace.");
        Assert.DoesNotContain("PET-COMPONENT-ONLY", await r.Content.ReadAsStringAsync()); Assert.Equal(0, f.Service.Writes);
        if (path.StartsWith("/Admin")) Assert.Equal(1, f.Audit.Denials);
    }
    [Fact]
    public async Task CustomerListAndJournalUseSharedShellAndForeignIdDoesNotLeakData()
    {
        await using var f = new PetComponentFixture(); using var b = f.Host.Browser(); await b.Login();
        using var list = await b.Send(HttpMethod.Get, "/Customer/Pets");
        var html = await list.Content.ReadAsStringAsync(); Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Contains("/css/mypet/pet-journal.css", html); Assert.Contains("/css/customer/pets.css", html);
        Assert.DoesNotContain("/css/staff/pets.css", html); Assert.Contains("ws-header", html); Assert.Contains("workspace-sidebar", html); Assert.Contains("hotel-environment", html);
        Assert.True(list.Headers.CacheControl!.NoStore);
        using var detail = await b.Send(HttpMethod.Get, "/Customer/Pets/" + PetComponentService.PetId);
        var journal = await detail.Content.ReadAsStringAsync(); Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Contains("data-pet-journal", journal); Assert.Contains("tel:0900000001", journal); Assert.DoesNotContain("AAAAAAAAAAE=", journal);
        using var foreign = await b.Send(HttpMethod.Get, "/Customer/Pets/" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode); Assert.DoesNotContain("0900000001", await foreign.Content.ReadAsStringAsync());
        using var forged = await b.Send(HttpMethod.Get, "/Customer/Pets?CustomerId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode); Assert.Equal(0, f.Service.Writes);
    }
    [Theory]
    [InlineData("CustomerId")]
    [InlineData("IsActive")]
    [InlineData("PetCode")]
    [InlineData("AvatarMediaAssetId")]
    [InlineData("RowVersion")]
    [InlineData("Role")]
    public async Task PetCreateRejectsEveryProtectedPostedField(string field)
    {
        await using var f = new PetComponentFixture(); using var b = f.Host.Browser(); await b.Login();
        using var page = await b.Send(HttpMethod.Get, "/Customer/Pets/New"); var html = await page.Content.ReadAsStringAsync();
        var values = ValidPet(html); values[field] = Guid.NewGuid().ToString();
        using var r = await b.Send(HttpMethod.Post, "/Customer/Pets", values);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode); Assert.Equal(0, f.Service.Writes);
    }
    [Fact]
    public async Task NativeCreateEditArchiveRestoreAndPreferenceUseBoundVersions()
    {
        await using var f = new PetComponentFixture(); using var b = f.Host.Browser(); await b.Login();
        using var page = await b.Send(HttpMethod.Get, "/Customer/Pets/New");
        var values = ValidPet(await page.Content.ReadAsStringAsync());
        using var create = await b.Send(HttpMethod.Post, "/Customer/Pets", values);
        var createBody = WebUtility.HtmlDecode(await create.Content.ReadAsStringAsync());
        var safeErrors = string.Join("; ", Regex.Matches(createBody, "<li>([^<]*)</li>").Select(m => m.Groups[1].Value));
        Assert.True((int)create.StatusCode == 303, "Native create status " + (int)create.StatusCode + ": " + safeErrors); Assert.Equal(1, f.Service.Writes);
        var url = "/Customer/Pets/" + PetComponentService.PetId;
        using var edit = await b.Send(HttpMethod.Get, url + "/Edit"); var e = await edit.Content.ReadAsStringAsync();
        var update = ValidPet(e); update["Name"] = "Mây đã sửa";
        using var saved = await b.Send(HttpMethod.Post, url + "/Edit", update);
        Assert.Equal(303, (int)saved.StatusCode); Assert.Equal("Mây đã sửa", f.Service.Input.Name);
        using var stale = await b.Send(HttpMethod.Post, url + "/Edit", update);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var staleHtml = WebUtility.HtmlDecode(await stale.Content.ReadAsStringAsync());
        Assert.Contains("Mây đã sửa", staleHtml); Assert.Contains("Hồ sơ đã thay đổi", staleHtml); Assert.Equal(2, f.Service.Writes);
        foreach (var state in new[] { "Archive", "Restore" })
        {
            using var current = await b.Send(HttpMethod.Get, url); var currentHtml = await current.Content.ReadAsStringAsync();
            using var r = await b.Send(HttpMethod.Post, url + "/" + state, new() { ["Version"] = Field(currentHtml, "Version"), ["__RequestVerificationToken"] = Field(currentHtml, "__RequestVerificationToken") });
            Assert.Equal(303, (int)r.StatusCode); Assert.Equal(state == "Archive", f.Service.Archived);
        }
        using var fresh = await b.Send(HttpMethod.Get, url); var h = await fresh.Content.ReadAsStringAsync();
        using var pref = await b.Send(HttpMethod.Post, url + "/PreferredContact", new() { ["ContactId"] = "", ["Version"] = Field(h, "Version"),
            ["OwnerVersion"] = Field(h, "OwnerVersion"), ["__RequestVerificationToken"] = Field(h, "__RequestVerificationToken") });
        Assert.Equal(303, (int)pref.StatusCode); Assert.Null(f.Service.Input.PreferredContactId);
    }

    [Theory]
    [InlineData("/Customer/Bookings/New?roomTypeId=96d978cc-a4bf-49ae-ada2-0d8d846a2f0a&from=2026-12-01&to=2026-12-02")]
    [InlineData("/Customer/Grooming/New?serviceId=96d978cc-a4bf-49ae-ada2-0d8d846a2f0a")]
    public async Task CreatingPetResumesTheSameBooking(string booking)
    {
        await using var fixture = new PetComponentFixture();
        using var browser = fixture.Host.Browser();
        await browser.Login();
        using var page = await browser.Send(HttpMethod.Get, "/Customer/Pets/New?returnUrl=" + Uri.EscapeDataString(booking));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        var values = ValidPet(html);
        values["returnUrl"] = Field(html, "returnUrl");
        using var saved = await browser.Send(HttpMethod.Post, "/Customer/Pets", values);
        Assert.Equal(HttpStatusCode.SeeOther, saved.StatusCode);
        Assert.Equal(booking, saved.Headers.Location?.OriginalString);

        using var external = await browser.Send(HttpMethod.Get, "/Customer/Pets/New?returnUrl=https%3A%2F%2Fexample.invalid");
        Assert.Equal(HttpStatusCode.BadRequest, external.StatusCode);
    }
    [Fact]
    public async Task InvalidAndCsrfRequestsMakeNoServiceMutation()
    {
        await using var f = new PetComponentFixture(); using var b = f.Host.Browser(); await b.Login();
        using var page = await b.Send(HttpMethod.Get, "/Customer/Pets/New"); var html = await page.Content.ReadAsStringAsync();
        var values = ValidPet(html); values["WeightKg"] = "0"; values["Species"] = "BIRD";
        using var invalid = await b.Send(HttpMethod.Post, "/Customer/Pets", values);
        Assert.Equal((HttpStatusCode)422, invalid.StatusCode); var body = WebUtility.HtmlDecode(await invalid.Content.ReadAsStringAsync());
        Assert.Contains("Cân nặng", body); Assert.Contains("Chọn Chó hoặc Mèo", body); Assert.Contains("data-pet-errors", body);
        values = ValidPet(html); values.Remove("__RequestVerificationToken");
        using var csrf = await b.Send(HttpMethod.Post, "/Customer/Pets", values);
        Assert.Equal(HttpStatusCode.BadRequest, csrf.StatusCode); Assert.Equal(0, f.Service.Writes);
    }
    [Fact]
    public async Task ContactFormsUseNativeCrudAndRejectForeignTargetsAndOverposting()
    {
        await using var f = new PetComponentFixture(); using var b = f.Host.Browser(); await b.Login();
        using var page = await b.Send(HttpMethod.Get, "/Customer/Contacts/New"); var html = await page.Content.ReadAsStringAsync();
        var form = new Dictionary<string,string> { ["FullName"]="Nguyễn Bảo", ["Relationship"]="Người thân", ["PhoneNumber"]="+84 900 000 004",
            ["Version"]=Field(html,"Version"), ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken") };
        form["PriorityOrder"]="100";
        using var over = await b.Send(HttpMethod.Post,"/Customer/Contacts/New",form); Assert.Equal(HttpStatusCode.BadRequest,over.StatusCode); Assert.Equal(0,f.Service.Writes);
        form.Remove("PriorityOrder");
        using var created = await b.Send(HttpMethod.Post,"/Customer/Contacts/New",form); Assert.Equal(303,(int)created.StatusCode); Assert.Equal(1,f.Service.Writes);
        Assert.Contains(f.Service.Contacts.Items,c=>c.FullName=="Nguyễn Bảo"&&c.PhoneNumber=="+84900000004");
        using var foreign = await b.Send(HttpMethod.Get,"/Customer/Contacts/"+Guid.NewGuid()+"/Edit");
        Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode); Assert.DoesNotContain("0900000001",await foreign.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task RevokedAndExpiredSessionsCannotReachPetData()
    {
        await using var f = new PetComponentFixture(); using var b = f.Host.Browser(); await b.Login();
        f.Host.Accounts.Valid=false;
        using var revoked=await b.Send(HttpMethod.Get,"/Customer/Pets"); Assert.Equal(HttpStatusCode.Redirect,revoked.StatusCode);
        Assert.True(b.AuthCookie is null, "Revoked session cookie must be cleared without printing its value."); Assert.Equal(0,f.Service.Writes);
        f.Host.Accounts.Valid=true; await b.Login(); f.Host.Clock.Offset=TimeSpan.FromHours(13);
        using var expired=await b.Send(HttpMethod.Get,"/Customer/Pets"); Assert.Equal(HttpStatusCode.Redirect,expired.StatusCode);
        Assert.DoesNotContain("PET-COMPONENT-ONLY", await expired.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task StaffLookupRequiresContextAndCorrectionRejectsPetIdentityFields()
    {
        await using var f = new PetComponentFixture("STAFF"); using var b=f.Host.Browser(); await b.Login();
        var form=new Dictionary<string,string>{["PetCode"]="PET-COMPONENT-ONLY",["Reason"]="Hỗ trợ công việc",["WorkKind"]="SUPPORT",["WorkId"]=PetComponentService.WorkId.ToString(),["__RequestVerificationToken"]=await b.Csrf("/Staff/Pets/Lookup")};
        using var valid=await b.Send(HttpMethod.Post,"/Staff/Pets/Lookup",form); Assert.Equal(HttpStatusCode.OK,valid.StatusCode);
        var html=await valid.Content.ReadAsStringAsync(); Assert.Contains("tel:0900000001",html);
        var correction=new Dictionary<string,string>(form){["PhoneNumber"]="0900000008",["Version"]=Field(html,"Version"),["OwnerVersion"]=Field(html,"OwnerVersion"),["Name"]="Attempt"};
        using var over=await b.Send(HttpMethod.Post,"/Staff/Pets/"+PetComponentService.PetId+"/CorrectContactPhone",correction); Assert.Equal(HttpStatusCode.BadRequest,over.StatusCode); Assert.Equal(0,f.Service.Writes);
        form["WorkId"]=Guid.NewGuid().ToString();
        using var denied=await b.Send(HttpMethod.Post,"/Staff/Pets/Lookup",form); Assert.Equal(HttpStatusCode.NotFound,denied.StatusCode); Assert.DoesNotContain("0900000001",await denied.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task AdminReasonAndIdentifiedOwnerStayInPostAndWhitelistIsEnforced()
    {
        await using var f=new PetComponentFixture("ADMIN"); using var b=f.Host.Browser(); await b.Login();
        using var root=await b.Send(HttpMethod.Get,"/Admin/Pets"); Assert.Equal(HttpStatusCode.OK,root.StatusCode);
        using var search=await b.Send(HttpMethod.Post,"/Admin/Pets/Search",new(){["Query"]="Mây",["Reason"]="Hỗ trợ chủ",["__RequestVerificationToken"]=await b.Csrf("/Admin/Pets")});
        var html=await search.Content.ReadAsStringAsync(); Assert.Equal(HttpStatusCode.OK,search.StatusCode); Assert.DoesNotContain("?Reason",html);
        var target=new Dictionary<string,string>{["OwnerId"]=PetComponentService.OwnerId.ToString(),["Reason"]="Hỗ trợ chủ",["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken")};
        using var detail=await b.Send(HttpMethod.Post,"/Admin/Pets/"+PetComponentService.PetId+"/Detail",target); Assert.Equal(HttpStatusCode.OK,detail.StatusCode);
        target["OwnerId"]=Guid.NewGuid().ToString();
        using var foreign=await b.Send(HttpMethod.Post,"/Admin/Pets/"+PetComponentService.PetId+"/Detail",target); Assert.Equal(HttpStatusCode.NotFound,foreign.StatusCode);
        Assert.DoesNotContain("0900000001",await foreign.Content.ReadAsStringAsync()); Assert.Equal(0,f.Service.Writes);
    }
    [Fact]
    public async Task StalePreferenceKeepsOriginalTokensUntilExplicitReload()
    {
        await using var f=new PetComponentFixture();using var b=f.Host.Browser();await b.Login();
        var url="/Customer/Pets/"+PetComponentService.PetId;
        using var page=await b.Send(HttpMethod.Get,url);var original=await page.Content.ReadAsStringAsync();
        var form=new Dictionary<string,string>{["Version"]=Field(original,"Version"),["OwnerVersion"]=Field(original,"OwnerVersion"),["ContactId"]=PetComponentService.SecondContactId.ToString(),["__RequestVerificationToken"]=Field(original,"__RequestVerificationToken")};
        using var editor=await b.Send(HttpMethod.Get,url+"/Edit");var update=ValidPet(await editor.Content.ReadAsStringAsync());
        using var winner=await b.Send(HttpMethod.Post,url+"/Edit",update);Assert.Equal(303,(int)winner.StatusCode);
        using var conflict=await b.Send(HttpMethod.Post,url+"/PreferredContact",form);Assert.Equal(HttpStatusCode.Conflict,conflict.StatusCode);
        var error=await conflict.Content.ReadAsStringAsync();
        Assert.True(Field(error,"Version")==form["Version"],"Conflict must preserve opaque pet token without printing it.");
        Assert.True(Field(error,"OwnerVersion")==form["OwnerVersion"],"Conflict must preserve opaque owner token without printing it.");
        using var retry=await b.Send(HttpMethod.Post,url+"/PreferredContact",form);Assert.Equal(HttpStatusCode.Conflict,retry.StatusCode);
        Assert.Equal(1,f.Service.Writes);
        using var reloaded=await b.Send(HttpMethod.Get,url);var fresh=await reloaded.Content.ReadAsStringAsync();
        form["Version"]=Field(fresh,"Version");form["OwnerVersion"]=Field(fresh,"OwnerVersion");form["__RequestVerificationToken"]=Field(fresh,"__RequestVerificationToken");
        using var accepted=await b.Send(HttpMethod.Post,url+"/PreferredContact",form);Assert.Equal(303,(int)accepted.StatusCode);Assert.Equal(2,f.Service.Writes);
    }
    [Fact]
    public async Task NativeInvariantMetadataIsBoundedToPetNumberAndDateFields()
    {
        await using var f=new PetComponentFixture();using var b=f.Host.Browser();await b.Login();
        using var page=await b.Send(HttpMethod.Get,"/Customer/Pets/New");var form=ValidPet(await page.Content.ReadAsStringAsync());
        form["__Invariant"]="Role";
        using var rejected=await b.Send(HttpMethod.Post,"/Customer/Pets",form);Assert.Equal(HttpStatusCode.BadRequest,rejected.StatusCode);Assert.Equal(0,f.Service.Writes);
        form["__Invariant"]="WeightKg";
        using var accepted=await b.Send(HttpMethod.Post,"/Customer/Pets",form);Assert.Equal(303,(int)accepted.StatusCode);Assert.Equal(4.25m,f.Service.Input.WeightKg);
    }
    [Theory]
    [InlineData("Archive")]
    [InlineData("Restore")]
    [InlineData("PreferredContact")]
    public async Task CustomerStateAndPreferenceCannotMutateThroughGetOrMissingCsrf(string action)
    {
        await using var f=new PetComponentFixture();using var b=f.Host.Browser();await b.Login();
        var path="/Customer/Pets/"+PetComponentService.PetId+"/"+action;
        using var get=await b.Send(HttpMethod.Get,path);Assert.True(get.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,"GET must not select a mutation action.");
        using var post=await b.Send(HttpMethod.Post,path,new(){["Version"]="invalid"});Assert.Equal(HttpStatusCode.BadRequest,post.StatusCode);
        Assert.Equal(0,f.Service.Writes);
    }
    [Theory]
    [InlineData("State")]
    [InlineData("Reorder")]
    public async Task ContactStateAndOrderRequirePostWithCsrf(string action)
    {
        await using var f=new PetComponentFixture();using var b=f.Host.Browser();await b.Login();
        var path=action=="State"?"/Customer/Contacts/"+PetComponentService.ContactId+"/State":"/Customer/Contacts/Reorder";
        using var get=await b.Send(HttpMethod.Get,path);Assert.True(get.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed,"GET must not select a contact mutation action.");
        using var post=await b.Send(HttpMethod.Post,path,new(){["Version"]="invalid"});Assert.Equal(HttpStatusCode.BadRequest,post.StatusCode);Assert.Equal(0,f.Service.Writes);
    }
    private static Dictionary<string,string> ValidPet(string html) => new()
    {
        ["Name"]="Bé Mây", ["Species"]="DOG", ["Sex"]="UNKNOWN", ["WeightKg"]="4.25",
        ["Version"]=Field(html,"Version"), ["__RequestVerificationToken"]=Field(html,"__RequestVerificationToken")
    };
}
