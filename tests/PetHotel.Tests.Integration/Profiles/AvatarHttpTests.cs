using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Security.Auth;
namespace PetHotel.Tests.Integration.Profiles;

internal sealed class AvatarStub : IAvatarService
{
    public bool HasImage { get; set; }
    public bool Denied { get; set; }
    public bool StorageUnavailable { get; set; }
    public int Writes { get; private set; }
    public Task<AvatarProfile?> Profile(AvatarActor a,CancellationToken ct=default)=>Task.FromResult<AvatarProfile?>(new("Người dùng <script>an toàn</script>",HasImage,new string('A',64)));
    public Task<byte[]?> Image(AvatarActor a,Guid target,CancellationToken ct=default)
    {
        if(Denied||target!=a.Id&&a.Role!="ADMIN")throw new AvatarDeniedException();
        if(StorageUnavailable)throw new IOException("Controlled private storage outage");
        return Task.FromResult<byte[]?>(HasImage?AvatarImageTests.Picture(SkiaSharp.SKEncodedImageFormat.Jpeg):null);
    }
    public Task<AvatarResult> Replace(AvatarActor a,string v,Stream s,string n,string t,CancellationToken ct=default){Writes++;return Task.FromResult(new AvatarResult(200,"Đã cập nhật ảnh đại diện."));}
    public Task<AvatarResult> Remove(AvatarActor a,string v,CancellationToken ct=default){Writes++;return Task.FromResult(new AvatarResult(200,"Đã xóa ảnh đại diện."));}
}

public sealed class AvatarHttpTests
{
    private static AuthHost Host(AvatarStub stub)=>new(s=>{s.Replace(ServiceDescriptor.Singleton<IAvatarService>(stub));s.Replace(ServiceDescriptor.Singleton<IPersonalProfileService>(new PersonalProfileStub(){HasImage=stub.HasImage}));});
    [Theory][InlineData("CUSTOMER")][InlineData("STAFF")][InlineData("ADMIN")]
    public async Task EachRoleLoadsOwnProfileWithNativeMultipartFormAndAreaFreeLinks(string role)
    {
        var stub=new AvatarStub{HasImage=true};await using var host=Host(stub);host.Accounts.User=host.Accounts.User with{Role=role};using var b=host.Browser();await b.Login();
        using var response=await b.Send(HttpMethod.Get,"/Account/Profile");var html=await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Contains("enctype=\"multipart/form-data\"",html);Assert.Contains("action=\"/Account/Profile/Avatar\"",html);Assert.Contains("action=\"/Account/Profile/Avatar/Delete\"",html);
        Assert.Contains("action=\"/Account/Logout\"",html);Assert.Contains("/Account/Avatar",html);Assert.Contains("&lt;script&gt;",html);Assert.DoesNotContain("<script>an toàn",html);
        Assert.Contains("aria-describedby=\"avatar-help avatar-preview-status\"",html);Assert.Contains("/js/avatar.js",html);
    }
    [Theory][InlineData("/Account/Profile")][InlineData("/Account/Avatar")]
    public async Task AnonymousProfileAndPrivateImageChallenge(string path)
    {await using var host=Host(new());using var b=host.Browser();using var r=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.Redirect,r.StatusCode);Assert.Contains("/Account/Login",r.Headers.Location?.OriginalString);}
    [Fact] public async Task UploadAndDeleteRequireCsrfValidVersionAndPostVerb()
    {
        var stub=new AvatarStub();await using var host=Host(stub);using var b=host.Browser();await b.Login();
        foreach(var path in new[]{"/Account/Profile/Avatar","/Account/Profile/Avatar/Delete"})
        {using var csrf=await b.Send(HttpMethod.Post,path,new(){["Version"]=new string('A',64)});Assert.Equal(HttpStatusCode.BadRequest,csrf.StatusCode);using var get=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.MethodNotAllowed,get.StatusCode);}
        using var missing=await b.Send(HttpMethod.Post,"/Account/Profile/Avatar/Delete",new(){["__RequestVerificationToken"]=await b.Csrf("/Account/Profile")});Assert.Equal((HttpStatusCode)422,missing.StatusCode);Assert.Equal(0,stub.Writes);
        using var deleted=await b.Send(HttpMethod.Post,"/Account/Profile/Avatar/Delete",new(){["__RequestVerificationToken"]=await b.Csrf("/Account/Profile"),["Version"]=new string('A',64)});Assert.Equal(HttpStatusCode.Redirect,deleted.StatusCode);Assert.Equal(1,stub.Writes);
    }
    [Theory][InlineData("CUSTOMER",403)][InlineData("STAFF",403)][InlineData("ADMIN",200)]
    public async Task OtherUserImageIsAdminOnlyAndResponsesArePrivate(string role,int expected)
    {
        await using var host=Host(new(){HasImage=true});host.Accounts.User=host.Accounts.User with{Role=role};using var b=host.Browser();await b.Login();
        using var r=await b.Send(HttpMethod.Get,"/Account/Avatar/"+Guid.NewGuid());Assert.Equal(expected,(int)r.StatusCode);
        if(expected==200){Assert.Equal("image/jpeg",r.Content.Headers.ContentType?.MediaType);Assert.True(r.Headers.CacheControl?.NoStore);Assert.Equal("nosniff",r.Headers.GetValues("X-Content-Type-Options").Single());}
    }
    [Fact] public async Task NoAvatarUsesOriginalStaticFallbackWithoutPublicUploadMapping()
    {
        await using var host=Host(new());using var b=host.Browser();await b.Login();using var r=await b.Send(HttpMethod.Get,"/Account/Avatar");Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal("image/svg+xml",r.Content.Headers.ContentType?.MediaType);
        using var privatePath=await b.Send(HttpMethod.Get,"/App_Data/uploads/avatars/"+new string('a',32)+".jpg");Assert.Equal(HttpStatusCode.NotFound,privatePath.StatusCode);
    }
    [Fact] public async Task MultipartUploadAcceptsActualFileAndRejectsMissingOrOversizeFile()
    {
        var stub=new AvatarStub();await using var host=Host(stub);using var b=host.Browser();await b.Login();
        using var client=host.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false,HandleCookies=false});
        async Task<HttpResponseMessage> Upload(byte[] bytes)
        {
            var token=await b.Csrf("/Account/Profile");using var request=new HttpRequestMessage(HttpMethod.Post,"/Account/Profile/Avatar");
            request.Headers.Add("Cookie",string.Join("; ",b.Cookies.Select(x=>x.Key+"="+x.Value)));
            var form=new MultipartFormDataContent();form.Add(new StringContent(token),"__RequestVerificationToken");form.Add(new StringContent(new string('A',64)),"Version");var file=new ByteArrayContent(bytes);file.Headers.ContentType=new("image/png");form.Add(file,"Image","portrait.png");request.Content=form;
            return await client.SendAsync(request);
        }
        using var accepted=await Upload(AvatarImageTests.Picture());Assert.Equal(HttpStatusCode.Redirect,accepted.StatusCode);Assert.Equal(1,stub.Writes);
        using var empty=await Upload([]);Assert.Equal((HttpStatusCode)422,empty.StatusCode);Assert.Equal(1,stub.Writes);
        using var big=await Upload(new byte[AvatarRules.MaxBytes+1]);Assert.Contains((int)big.StatusCode,new[]{413,422});Assert.Equal(1,stub.Writes);
    }
    [Fact] public async Task PrivateImageStorageOutageFailsClosedWithoutLeakingPaths()
    {
        await using var host=Host(new(){StorageUnavailable=true});using var b=host.Browser();await b.Login();using var response=await b.Send(HttpMethod.Get,"/Account/Avatar");Assert.Equal(HttpStatusCode.ServiceUnavailable,response.StatusCode);Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }
}
