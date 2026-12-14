using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Tests.Integration.Auth;
namespace PetHotel.Tests.Integration.Inventory;

internal sealed class G01Host(InventoryDevelopmentFixture fixture):WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");builder.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{
            ["ConnectionStrings:PetHotelDb"]=fixture.Runtime,["Auth:IpHashKey"]=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),["Auth:IpHashKeyVersion"]="G01TEST",["Http:RedirectToHttps"]="false",["Uploads:RoomCatalogRoot"]=fixture.MediaRoot}));
        builder.ConfigureServices(s=>{s.AddDataProtection().UseEphemeralDataProtectionProvider();s.Replace(ServiceDescriptor.Singleton<TimeProvider>(fixture.Clock));s.Replace(ServiceDescriptor.Singleton<IInventoryCommitObserver>(fixture.Observer));});
    }
}
public sealed class G01BrowserFactAttribute:FactAttribute
{public G01BrowserFactAttribute(){if(Environment.GetEnvironmentVariable("G01_DEV_SQL_GO")!="GO-G01-DEEP-01"||string.IsNullOrEmpty(Environment.GetEnvironmentVariable("G01_BROWSER_OUTPUT")))Skip="Requires current real SQL GO plus an explicit fresh external browser output directory.";}}
[Collection("G01 Development SQL")]
public sealed class InventoryBrowserTests
{
    [G01DevelopmentFact]
    public async Task RealIdentityRoleAccessMatrixAndAuthAdmProfilePetRegression()
    {
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();var t=await f.NewType();await f.NewRoom(t);await using var host=new G01Host(f);
        foreach(var role in new[]{"ADMIN","STAFF","CUSTOMER"})
        {
            using var b=new Browser(host.CreateClient(new(){BaseAddress=new("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));
            using(var login=await b.Post("Login",new(){["Email"]=f.Emails[role],["Password"]=f.Password}))Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
            foreach(var path in new[]{"/Admin/Inventory","/Admin/Pricing","/Staff/Rooms"})
            {using var r=await b.Send(HttpMethod.Get,path);var allowed=role=="ADMIN"&&path.StartsWith("/Admin/",StringComparison.Ordinal)||role=="STAFF"&&path=="/Staff/Rooms";Assert.Equal(allowed?HttpStatusCode.OK:HttpStatusCode.Forbidden,r.StatusCode);}
            foreach(var path in new[]{"/Account/Profile","/Home/"+(role=="ADMIN"?"Admin":role=="STAFF"?"Staff":"Customer"),role=="ADMIN"?"/Admin/Users":role=="STAFF"?"/Staff/Pets/Assigned":"/Customer/Pets"})
            {using var r=await b.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,r.StatusCode);}
            using(var csrf=await b.Send(HttpMethod.Post,"/Admin/Inventory/Types/New",[]))Assert.NotEqual(HttpStatusCode.SeeOther,csrf.StatusCode);
            using(var logout=await b.Send(HttpMethod.Post,"/Account/Logout",new(){["__RequestVerificationToken"]=await b.Csrf("/Account/Profile")}))Assert.Equal(HttpStatusCode.Redirect,logout.StatusCode);
        }
        await using var db=f.Fresh();Assert.Equal(3,await db.Users.CountAsync(x=>f.OwnedUsers.Contains(x.Id)&&x.PasswordHash!=null));Assert.Equal(3,await db.UserRoles.CountAsync(x=>f.OwnedUsers.Contains(x.UserId)));
    }
    [G01BrowserFact]
    public async Task RealKestrelG01JourneyForPlaywrightMcpAndFreshSqlVerification()
    {
        var root=Path.GetFullPath(Environment.GetEnvironmentVariable("G01_BROWSER_OUTPUT")!);if(!root.StartsWith(@"D:\PetHotel\Dev\G01-20261109\",StringComparison.OrdinalIgnoreCase)||File.Exists(Path.Combine(root,"browser-complete.txt")))throw new InvalidOperationException("Fresh external browser run required.");
        Directory.CreateDirectory(Path.Combine(root,"private"));
        await using var f=new InventoryDevelopmentFixture();await f.Initialize();
        await using var host=new G01Host(f);host.UseKestrel(0);host.StartServer();
        var webRoot=host.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var photoSource=Path.Combine(webRoot,"images","design-demo","dog-suite.jpg");var secondSource=Path.Combine(webRoot,"images","design-demo","pet-lounge.jpg");
        // Existing, licensed, self-hosted Pexels images: always disclose ILLUSTRATION.
        var t=await f.NewType("SHOWCASE");var room=await f.NewRoom(t);await f.Inventory.RoomAction(f.Admin,room.Id,"Ready",await f.Intent("INV_ROOM_READY",room.Id),inspected:true);
        await using(var source=File.OpenRead(photoSource))await f.Media.Upload(f.Admin,t.Id,[new(source,"room-illustration.jpg","image/jpeg")],"ILLUSTRATION","Ảnh minh họa không gian nghỉ ngơi dành cho bé",true,await f.Intent("PUB_ROOM_PHOTO_UPLOADED",t.Id));
        await f.Pricing.Add(f.Admin,t.Id,new("Bậc mô phỏng",0,20.01m,400000,120000),InventoryRules.Today(f.Clock),null,await f.Intent("PRICE_RATE_CREATED",t.Id));
        await f.Inventory.TypeAction(f.Admin,t.Id,"Publish",await f.Intent("INV_TYPE_PUBLISHED",t.Id));
        await File.WriteAllTextAsync(Path.Combine(root,"private","session.json"),JsonSerializer.Serialize(new{Endpoint=host.ClientOptions.BaseAddress.AbsoluteUri,f.RunTag,f.Emails,f.Password,TypeId=t.Id,Slug=t.Value.Slug,RoomId=room.Id}));
        File.Copy(photoSource,Path.Combine(root,"private","upload.jpg"));File.Copy(secondSource,Path.Combine(root,"private","upload-second.jpg"));
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(35));while(!File.Exists(Path.Combine(root,"browser-complete.txt")))await Task.Delay(500,timeout.Token);
        Assert.Equal("PASS",(await File.ReadAllTextAsync(Path.Combine(root,"browser-complete.txt"),timeout.Token)).Trim());
        using var result=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"browser-result.json"),timeout.Token));var createdId=result.RootElement.GetProperty("CreatedTypeId").GetGuid();
        await using var db=f.Fresh();var created=await db.RoomTypes.AsNoTracking().SingleAsync(x=>x.Id==createdId&&x.Code.StartsWith(f.RunTag+"-"));Assert.True(created.IsPublished);Assert.True(await db.Rooms.AnyAsync(x=>x.RoomTypeId==createdId&&x.IsActive&&x.OperationalStatus=="AVAILABLE"));Assert.True(await db.RoomPricingTiers.AnyAsync(x=>x.RoomTypeId==createdId&&x.PricePerNightVnd==450000&&x.AdditionalPetPricePerNightVnd==150000&&x.IsActive));Assert.True(await db.RoomTypeMedias.AnyAsync(x=>x.RoomTypeId==createdId));
        await f.Receipt("BROWSER_FRESH_SQL",new{CreatedTypeId=createdId,Published=true,ReadyRoom=true,Base=450000,Shared=150000,RealRuntime="pethotel_app",OwnedHistoryRetained=true});
    }
}
