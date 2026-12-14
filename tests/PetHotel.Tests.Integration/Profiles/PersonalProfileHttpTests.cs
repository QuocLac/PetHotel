using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Profiles;

internal sealed class PersonalProfileStub : IPersonalProfileService
{
    internal int Writes; internal int ResultStatus=200; internal bool Denied, MissingEmployment, HasImage;
    internal PersonalProfileUpdate? Last;
    public Task<OwnProfile?> Read(ProfileActor a,CancellationToken ct=default)=>Task.FromResult<OwnProfile?>(Denied?null:new("Người dùng <script>an toàn</script>","owner@example.invalid","0901234567",a.Role,"ACTIVE",new(2026,11,1),null,HasImage,
        a.Role=="CUSTOMER"||MissingEmployment?null:new("NV-REAL","Chăm sóc thú cưng",new(2026,10,1),false),new string('B',64),new string('A',64)));
    public Task<ProfileResult> Update(ProfileActor a,PersonalProfileUpdate p,CancellationToken ct=default)
    {Last=p;if(ResultStatus==200)Writes++;return Task.FromResult(new ProfileResult(ResultStatus,ResultStatus==200?"Đã cập nhật thông tin cá nhân.":"Hồ sơ đã thay đổi. Hãy tải lại để kiểm tra."));}
}
public sealed class PersonalProfileHttpTests
{
    [Fact] public async Task FreshProfileDenialReturns403WithoutPrivatePage()
    {await using var h=Host(new(){Denied=true});using var b=h.Browser();await b.Login();using var r=await b.Send(HttpMethod.Get,"/Account/Profile");Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);Assert.Empty(await r.Content.ReadAsByteArrayAsync());}
    private static AuthHost Host(PersonalProfileStub stub)=>new(s=>{s.Replace(ServiceDescriptor.Singleton<IPersonalProfileService>(stub));s.Replace(ServiceDescriptor.Singleton<IAvatarService>(new AvatarStub()));});
    internal static async Task<Dictionary<string,string>> Form(Browser b)
    {
        using var r=await b.Send(HttpMethod.Get,"/Account/Profile");Assert.Equal(HttpStatusCode.OK,r.StatusCode);var html=await r.Content.ReadAsStringAsync();
        return new(){["FullName"]=" Nguyễn Ánh ",["PhoneNumber"]="+84 (90) 123-45.67",["Version"]=WebUtility.HtmlDecode(Regex.Match(html,"id=\"personal-version\" value=\"([^\"]+)\"").Groups[1].Value),["__RequestVerificationToken"]=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value)};
    }
    [Theory][InlineData("STAFF")][InlineData("ADMIN")]
    public async Task StaffOwnProfileContainsOnlyPermittedData(string role)
    {
        await using var h=Host(new());h.Accounts.User=h.Accounts.User with{Role=role};using var b=h.Browser();await b.Login();using var r=await b.Send(HttpMethod.Get,"/Account/Profile");var html=await r.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.True(r.Headers.CacheControl?.NoStore);Assert.Contains("NV-REAL",html);Assert.Contains("data-employment-readonly",html);Assert.Contains("&lt;script&gt;",html);Assert.Contains("name=\"FullName\"",html);Assert.DoesNotContain("name=\"StaffCode\"",html);Assert.DoesNotContain("PasswordHash",html);Assert.DoesNotContain("SecurityStamp",html);Assert.DoesNotContain("CreatedByUserId",html);
    }
    [Fact] public async Task AdminOwnProfileHandlesMissingEmployment()
    {await using var h=Host(new(){MissingEmployment=true});h.Accounts.User=h.Accounts.User with{Role="ADMIN"};using var b=h.Browser();await b.Login();using var r=await b.Send(HttpMethod.Get,"/Account/Profile");Assert.Contains("data-employment-empty",await r.Content.ReadAsStringAsync());}
    [Fact] public async Task InvalidHiddenVersionUsesFriendlyVietnameseFeedback()
    {var stub=new PersonalProfileStub();await using var h=Host(stub);h.Accounts.User=h.Accounts.User with{Role="STAFF"};using var b=h.Browser();await b.Login();var form=await Form(b);form["Version"]="";using var r=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",form);Assert.Equal(422,(int)r.StatusCode);var html=WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());Assert.Contains("Biểu mẫu không còn hợp lệ",html);Assert.DoesNotContain("Version field",html);Assert.Equal(0,stub.Writes);Assert.Contains("href=\"#personal-info\"",html);}
    [Theory][InlineData("UserId")][InlineData("StaffCode")][InlineData("JobTitle")][InlineData("HiredDate")][InlineData("IsActiveDuty")][InlineData("CreatedByUserId")][InlineData("Role")][InlineData("Status")][InlineData("SecurityStamp")][InlineData("ConcurrencyStamp")][InlineData("PasswordHash")][InlineData("PhoneNumberConfirmed")][InlineData("Email")][InlineData("NormalizedEmail")][InlineData("UserName")][InlineData("Personal.FullName")]
    public async Task IdentityAndSecurityOverpostingIsRejected(string field)
    {var stub=new PersonalProfileStub();await using var h=Host(stub);h.Accounts.User=h.Accounts.User with{Role="STAFF"};using var b=h.Browser();await b.Login();var form=await Form(b);form[field]="forbidden";using var r=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",form);Assert.Equal(HttpStatusCode.BadRequest,r.StatusCode);Assert.Equal(0,stub.Writes);Assert.Null(stub.Last);}
    [Fact] public async Task OtherEmployeeResourcesRemainDenied()
    {await using var h=Host(new());h.Accounts.User=h.Accounts.User with{Role="STAFF"};using var b=h.Browser();await b.Login();using var query=await b.Send(HttpMethod.Get,"/Account/Profile?UserId="+Guid.NewGuid());Assert.Equal(HttpStatusCode.BadRequest,query.StatusCode);using var route=await b.Send(HttpMethod.Get,"/Account/Profile/"+Guid.NewGuid());Assert.Equal(HttpStatusCode.NotFound,route.StatusCode);}
    [Fact] public async Task PersonalUpdateUsesCsrfProtectedActorVersionAndSeeOther()
    {var stub=new PersonalProfileStub();await using var h=Host(stub);h.Accounts.User=h.Accounts.User with{Role="STAFF"};using var b=h.Browser();await b.Login();using var csrf=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",new(){["FullName"]="Tên"});Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);using var get=await b.Send(HttpMethod.Get,"/Account/Profile/Personal");Assert.Equal(HttpStatusCode.MethodNotAllowed,get.StatusCode);using var r=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",await Form(b));Assert.Equal(HttpStatusCode.SeeOther,r.StatusCode);Assert.Equal("/Account/Profile",r.Headers.Location?.OriginalString);Assert.Equal(1,stub.Writes);Assert.Equal(new string('B',64),stub.Last!.ExpectedVersionDigest);}
    [Fact] public async Task ValidationFailurePreservesEveryPersistedField()
    {var stub=new PersonalProfileStub();await using var h=Host(stub);h.Accounts.User=h.Accounts.User with{Role="STAFF"};using var b=h.Browser();await b.Login();var form=await Form(b);form["FullName"]="";form["PhoneNumber"]="123";using var r=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",form);Assert.Equal(422,(int)r.StatusCode);var html=await r.Content.ReadAsStringAsync();Assert.Contains("value=\"123\"",html);Assert.Contains(form["Version"],html);Assert.Equal(0,stub.Writes);}
    [Theory][InlineData(409)][InlineData(503)]
    public async Task StalePersonalFormFailsWithoutOverwrite(int status)
    {var stub=new PersonalProfileStub(){ResultStatus=status};await using var h=Host(stub);h.Accounts.User=h.Accounts.User with{Role="ADMIN"};using var b=h.Browser();await b.Login();var form=await Form(b);using var r=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",form);var html=await r.Content.ReadAsStringAsync();Assert.Equal(status,(int)r.StatusCode);Assert.Contains(form["Version"],html);Assert.Contains("disabled=\"disabled\"",html);Assert.Contains("Tải lại hồ sơ",WebUtility.HtmlDecode(html));Assert.Equal(0,stub.Writes);}
    [Fact] public async Task ProtectedVersionCannotBeTransferredBetweenActors()
    {var stub=new PersonalProfileStub();await using var h=Host(stub);h.Accounts.User=h.Accounts.User with{Role="STAFF"};using var b=h.Browser();await b.Login();var form=await Form(b);h.Accounts.User=h.Accounts.User with{Id=Guid.NewGuid()};using var other=h.Browser();await other.Login();form["__RequestVerificationToken"]=await other.Csrf("/Account/Profile");using var r=await other.Send(HttpMethod.Post,"/Account/Profile/Personal",form);Assert.Equal(HttpStatusCode.Conflict,r.StatusCode);Assert.Equal(0,stub.Writes);}
    [Fact] public async Task CustomerSharedAccountDoesNotExpandPetScope()
    {var stub=new PersonalProfileStub();await using var h=Host(stub);using var b=h.Browser();await b.Login();using var page=await b.Send(HttpMethod.Get,"/Account/Profile");var html=await page.Content.ReadAsStringAsync();Assert.DoesNotContain("data-employment-readonly",html);Assert.DoesNotContain("name=\"FullName\"",html);using var r=await b.Send(HttpMethod.Post,"/Account/Profile/Personal",new(){["__RequestVerificationToken"]=await b.Csrf("/Account/Profile")});Assert.Equal(HttpStatusCode.Forbidden,r.StatusCode);Assert.Equal(0,stub.Writes);}
}
