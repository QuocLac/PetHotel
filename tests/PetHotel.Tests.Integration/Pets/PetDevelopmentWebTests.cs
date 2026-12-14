using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Tests.Integration.Auth;
using System.Net;

namespace PetHotel.Tests.Integration.Pets;

internal sealed class PetDevelopmentHost(string runtime, string? mediaRoot = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["ConnectionStrings:PetHotelDb"]=runtime,
            ["Auth:IpHashKey"]=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Auth:IpHashKeyVersion"]="PETDEV",
            ["Http:RedirectToHttps"]="false",
            ["Uploads:PetMediaRoot"]=mediaRoot
        }));
        builder.ConfigureServices(s=>s.AddDataProtection().UseEphemeralDataProtectionProvider());
        // Keep real Identity, SqlAccountAccess, session boundary, SqlPetService and DbContext.
    }
}

public sealed class PetDevelopmentWebFactAttribute : FactAttribute
{
    public PetDevelopmentWebFactAttribute()
    {
        if(Environment.GetEnvironmentVariable("PET001_DEV_SQL_GO")!="enabled"||Environment.GetEnvironmentVariable("PET001_DEV_WEB_PREVIEW")!="enabled")
            Skip="Explicit Development SQL and native real-web host opt-ins required.";
    }
}

[Collection("PET001 Development SQL")]
public sealed class PetDevelopmentWebTests
{
    [PetDevelopmentFact]
    public async Task DevelopmentIdentityProfileAdminAndRevokedSessionUseRealSql()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();await using var host=new PetDevelopmentHost(f.Runtime);
        foreach(var role in new[]{"customer","staff","admin"})
        {
            using var browser=new Browser(host.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));
            using var login=await browser.Post("Login",new(){["Email"]=f.Emails[role],["Password"]=f.Password});Assert.Equal(HttpStatusCode.Redirect,login.StatusCode);
            foreach(var path in role=="admin"?new[]{"/Home/Admin","/Account/Profile","/Admin/Users","/Admin/AuditLogs"}:new[]{"/Home/"+(role=="customer"?"Customer":"Staff"),"/Account/Profile"})
            {
                using var page=await browser.Send(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.OK,page.StatusCode);
            }
            if(role=="customer")
            {
                await f.DeactivateOwnCustomer();using var denied=await browser.Send(HttpMethod.Get,"/Customer/Pets");
                Assert.Equal(HttpStatusCode.Redirect,denied.StatusCode);
                var location=new Uri(new Uri("https://localhost"),denied.Headers.Location!);
                Assert.Equal("localhost",location.Host);Assert.Equal("/Account/Login",location.AbsolutePath);
            }
        }
    }
    [PetDevelopmentWebFact]
    public async Task RealDevelopmentRazorJourneyForPlaywrightMcp()
    {
        var root=Path.GetFullPath(Environment.GetEnvironmentVariable("PET001_DEV_WEB_OUTPUT")??throw new InvalidOperationException("Fresh external web evidence directory required."));
        if(!root.StartsWith(@"D:\PetHotel\Dev\PET001-20261106\development-final\",StringComparison.OrdinalIgnoreCase)||File.Exists(Path.Combine(root,"web-browser-complete.txt")))
            throw new InvalidOperationException("Fresh task-owned browser session required; never reuse a previous completion receipt.");
        await using var f=new PetDevelopmentFixture();await f.Initialize();
        var foreign=await f.NewPet(f.Other);
        var contact=await f.NewContact();var detail=await f.Pets.Detail(f.Customer,f.Receipt.AssignedSupportPetId!.Value);
        var list=await f.Contacts.ListContacts(f.Customer);
        Assert.Equal(200,(await f.Contacts.Preferred(f.Customer,detail.Data!.Pet.Id,contact.Id,detail.Data.Pet.Version,list.Data!.Version)).Status);
        await using var host=new PetDevelopmentHost(f.Runtime);host.UseKestrel(0);host.StartServer();
        var output=Path.Combine(root,"private");Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(Path.Combine(output,"web-session.json"),JsonSerializer.Serialize(new
        {
            mode="REAL_DEVELOPMENT_SQL",endpoint=host.ClientOptions.BaseAddress.AbsoluteUri,f.RunTag,f.Emails,f.Password,
            customerId=f.CustomerId,foreignPetId=foreign.Id,supportPetId=detail.Data.Pet.Id,supportCode=detail.Data.Pet.PetCode,workId=f.Receipt.AssignedSupportId
        }));
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(25));
        var completion=Path.Combine(root,"web-browser-complete.txt");
        while(!File.Exists(completion))await Task.Delay(500,timeout.Token);
        Assert.Equal("PASS",(await File.ReadAllTextAsync(completion,timeout.Token)).Trim());
        var report=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"web-browser-result.json"),timeout.Token));
        var petId=report.RootElement.GetProperty("petId").GetGuid();var contactId=report.RootElement.GetProperty("contactId").GetGuid();
        var name=report.RootElement.GetProperty("finalPetName").GetString();
        await using var db=await f.Fresh();
        var pet=await db.Pets.AsNoTracking().SingleAsync(p=>p.Id==petId&&p.CustomerId==f.CustomerId);
        Assert.Equal(name,pet.Name);Assert.True(pet.IsActive);Assert.Equal(contactId,pet.PreferredEmergencyContactId);Assert.Equal(4.5m,pet.WeightKg);
        Assert.True(await db.EmergencyContacts.AnyAsync(c=>c.Id==contactId&&c.CustomerId==f.CustomerId&&c.IsActive));
        Assert.Equal(f.OtherId,await db.Pets.Where(p=>p.Id==foreign.Id).Select(p=>p.CustomerId).SingleAsync());
        Assert.True(await db.AuditLogs.AnyAsync(a=>a.EntityId==pet.Id.ToString()&&a.ActionCode=="PET_CREATED"&&a.ActorUserId==f.Customer.UserId));
        Assert.True(await db.AuditLogs.AnyAsync(a=>a.EntityId==pet.Id.ToString()&&a.ActionCode=="PET_UPDATED"&&a.ActorUserId==f.Admin.UserId&&a.Reason!=null));
        await File.WriteAllTextAsync(Path.Combine(root,"web-fresh-sql.json"),JsonSerializer.Serialize(new{Result="PASS",Runtime="pethotel_app",Target="./PetHotel",f.RunTag,pet.Id,pet.CustomerId,pet.Name,pet.WeightKg,pet.IsActive,pet.PreferredEmergencyContactId,ForeignOwnershipPreserved=true,CreatedAuditVerified=true}));
    }
}
