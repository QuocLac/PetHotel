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
using PetHotel.Tests.Integration.Inventory;

namespace PetHotel.Tests.Integration.DevelopmentData;

public sealed class RevisionTwoBrowserFactAttribute : FactAttribute
{
    public RevisionTwoBrowserFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("G01_DEV_SQL_GO") != InventoryDevelopmentFixture.Revision2Go
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("G01_R2_BROWSER_OUTPUT")))
            Skip = "Requires the recorded revision-2 GO, verified Development SQL and an explicit native browser output directory.";
    }
}

// Real production Identity, repositories and Kestrel. No role, ownership or persistence doubles.
internal sealed class RevisionTwoNativeHost(InventoryDevelopmentFixture fixture) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:PetHotelDb"] = fixture.Runtime,
            ["Auth:IpHashKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Auth:IpHashKeyVersion"] = "G01R2TEST",
            ["Http:RedirectToHttps"] = "false",
            ["Uploads:RoomCatalogRoot"] = fixture.MediaRoot
        }));
        builder.ConfigureServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(fixture.Clock));
            services.Replace(ServiceDescriptor.Singleton<IInventoryCommitObserver>(fixture.Observer));
            fixture.ConfigureR2Services(services);
        });
    }
}

// Same production application, using the persistent media roots and runtime SQL principal.
// Only the existing, bounded three-user smoke cohort supplies Admin/Staff credentials.
internal sealed class RevisionTwoPopulatedHost(string runtime,string roomRoot,string petRoot) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_,configuration)=>configuration.AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["ConnectionStrings:PetHotelDb"]=runtime,["Http:RedirectToHttps"]="false",
            ["Auth:IpHashKey"]=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),["Auth:IpHashKeyVersion"]="G01R2DEMO",
            ["Uploads:RoomCatalogRoot"]=roomRoot,["Uploads:PetMediaRoot"]=petRoot
        }));
        builder.ConfigureServices(services=>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddDbContext<PetHotel.Infrastructure.Persistence.AppDbContext>(o=>o.UseSqlServer(runtime,s=>s.CommandTimeout(15)));
        });
    }
}

[Collection("G01 Development SQL")]
public sealed class DevelopmentDemoBrowserTests
{
    [RevisionTwoBrowserFact]
    public async Task PopulatedNativeBrowserUsesPersistedMediaAfterHostRestartAndSameSmokeIdentities()
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Private Development credentials require the authorized Windows machine.");
        string Required(string name)=>Environment.GetEnvironmentVariable(name) is {Length:>0} value?value:throw new InvalidOperationException(name+" is required.");
        var output=Path.GetFullPath(Required("G01_R2_BROWSER_OUTPUT"));
        Assert.StartsWith(@"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\",output,StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(output,"session-started.json")));Assert.False(File.Exists(Path.Combine(output,"browser-complete.txt")));
        var imported=Path.GetFullPath(Required("G01_DEMO_OUTPUT"));
        Assert.StartsWith(@"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\",imported,StringComparison.OrdinalIgnoreCase);
        var state=JsonSerializer.Deserialize<DemoRunState>(await File.ReadAllTextAsync(Path.Combine(imported,"private","execution-state.json")))!;
        Assert.Equal("IMPORTED",state.Phase);
        var manifest=DevelopmentDemoDataManifest.Load(Path.Combine(imported,"private","execution-manifest.json"));
        Assert.Equal(state.ManifestSha256,manifest.SourceSha256);Assert.Empty(manifest.ValidateAcquisition());
        var roomRoot=Path.GetFullPath(Required("G01_DEMO_ROOM_MEDIA_ROOT"));var petRoot=Path.GetFullPath(Required("G01_DEMO_PET_MEDIA_ROOT"));
        Assert.DoesNotContain("wwwroot",roomRoot,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("wwwroot",petRoot,StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(roomRoot,petRoot);
        await using var fixture=new InventoryDevelopmentFixture();await fixture.Initialize();Assert.True(fixture.Revision2&&fixture.ResumedSmoke);
        // Do not reactivate the retired smoke products: all displayed data is the imported cohort.
        var secret=ProtectedData.Unprotect(await File.ReadAllBytesAsync(Path.Combine(imported,"private","customer-credentials.dpapi")),null,DataProtectionScope.CurrentUser);
        Dictionary<string,string> passwords;try{passwords=JsonSerializer.Deserialize<Dictionary<string,string>>(secret)!;}finally{CryptographicOperations.ZeroMemory(secret);}
        var owner=manifest.Rows("customers").Single(x=>DevelopmentDemoDataRunner.Key(x)=="C001");
        var own=manifest.Rows("pets").First(x=>DevelopmentDemoDataRunner.Text(x,"owner")=="C001");
        var foreign=manifest.Rows("pets").First(x=>DevelopmentDemoDataRunner.Text(x,"owner")=="C002");
        var type=manifest.Rows("roomTypes").Single(x=>DevelopmentDemoDataRunner.Key(x)=="D01");
        var slug=DevelopmentDemoDataRunner.Text(type,"Slug")!;
        await using(var first=new RevisionTwoPopulatedHost(fixture.Runtime,roomRoot,petRoot))
        {
            first.UseKestrel(0);first.StartServer();using var client=first.CreateClient();
            Assert.Equal(System.Net.HttpStatusCode.OK,(await client.GetAsync("/Rooms/"+slug)).StatusCode);
        }
        await using var restarted=new RevisionTwoPopulatedHost(fixture.Runtime,roomRoot,petRoot);restarted.UseKestrel(0);restarted.StartServer();
        using(var scope=restarted.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<PetHotel.Infrastructure.Persistence.AppDbContext>();
            await db.Database.OpenConnectionAsync();await using var command=db.Database.GetDbConnection().CreateCommand();command.CommandText="SELECT ORIGINAL_LOGIN()";
            Assert.Equal("pethotel_app",Convert.ToString(await command.ExecuteScalarAsync()));
        }
        Directory.CreateDirectory(Path.Combine(output,"private"));
        await File.WriteAllTextAsync(Path.Combine(output,"private","session.json"),JsonSerializer.Serialize(new
        {
            Endpoint=restarted.ClientOptions.BaseAddress.AbsoluteUri,Go=InventoryDevelopmentFixture.Revision2Go,
            Emails=new Dictionary<string,string>{{"ADMIN",fixture.Emails["ADMIN"]},{"STAFF",fixture.Emails["STAFF"]},{"CUSTOMER",DevelopmentDemoDataRunner.Text(owner,"Email")!}},
            Passwords=new Dictionary<string,string>{{"ADMIN",fixture.Password},{"STAFF",fixture.Password},{"CUSTOMER",passwords["C001"]}},
            TypeId=state.Ids["RoomType:D01"],Slug=slug,CustomerPetId=state.Ids["Pet:"+DevelopmentDemoDataRunner.Key(own)],ForeignPetId=state.Ids["Pet:"+DevelopmentDemoDataRunner.Key(foreign)],EmitCompletionMarker=true
        }));
        passwords.Clear();
        await File.WriteAllTextAsync(Path.Combine(output,"session-started.json"),JsonSerializer.Serialize(new{NativeKestrel=true,Runtime="pethotel_app",DemoBusinessRows=999,HostRestarted=true,SameSmokeIdentities=true,NewFixtureCohort=false,CanonicalCredentialsUsed=false,MediaRootsPersisted=true}));
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(50));
        while(!File.Exists(Path.Combine(output,"browser-complete.txt")))await Task.Delay(500,timeout.Token);
        Assert.Equal("PASS",(await File.ReadAllTextAsync(Path.Combine(output,"browser-complete.txt"),timeout.Token)).Trim());
        using var result=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output,"browser-result.json"),timeout.Token));
        Assert.Equal("PASS",result.RootElement.GetProperty("verdict").GetString());
        var checks=result.RootElement.GetProperty("checks").EnumerateArray().ToArray();Assert.NotEmpty(checks);Assert.All(checks,x=>Assert.True(x.GetProperty("pass").GetBoolean(),x.GetProperty("id").GetString()));
        await fixture.Receipt("R2_POPULATED_BROWSER",new{Checks=checks.Length,DemoRecords=999,HostRestarted=true,CanonicalLogin="NOT_RUN_NO_CREDENTIALS",NoNewFixtureIdentities=true});
    }

    [RevisionTwoBrowserFact]
    public async Task RevisionTwoNativeAdminWorkspaceUsesRealSqlAndBoundedFixture()
    {
        var output = Path.GetFullPath(Environment.GetEnvironmentVariable("G01_R2_BROWSER_OUTPUT")!);
        const string allowed = @"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\";
        if (!output.StartsWith(allowed, StringComparison.OrdinalIgnoreCase)
            || File.Exists(Path.Combine(output, "session-started.json"))
            || File.Exists(Path.Combine(output, "browser-complete.txt")))
            throw new InvalidOperationException("A fresh task-owned output directory is required; existing fixtures are not silently repeated.");
        Directory.CreateDirectory(Path.Combine(output, "private"));

        await using var fixture = new InventoryDevelopmentFixture();
        await fixture.Initialize();
        Assert.True(fixture.Revision2);

        if(fixture.ResumedSmoke)
        {
            await using var restore=fixture.Fresh();await using var transaction=await restore.Database.BeginTransactionAsync();
            var locks=new PetHotel.Infrastructure.Persistence.Locking.SqlServerApplicationLockManager(restore,Microsoft.Extensions.Logging.Abstractions.NullLogger<PetHotel.Infrastructure.Persistence.Locking.SqlServerApplicationLockManager>.Instance);
            var acquired=await locks.AcquireMultipleAsync([PetHotel.Infrastructure.Persistence.Locking.ApplicationLockResource.Inventory,PetHotel.Infrastructure.Persistence.Locking.ApplicationLockResource.AdminInvariant]);
            Assert.True(acquired.IsAcquired);
            var parent=await restore.RoomTypes.SingleAsync(x=>x.Id==fixture.ResumedTypeId);parent.IsActive=true;
            var unit=await restore.Rooms.SingleAsync(x=>x.Id==fixture.ResumedRoomId);unit.IsActive=true;unit.OperationalStatus="CLEANING";
            foreach(var rate in await restore.RoomPricingTiers.Where(x=>x.RoomTypeId==parent.Id).ToArrayAsync())rate.IsActive=true;
            restore.AuditLogs.Add(new(){OccurredAtUtc=DateTime.UtcNow,ActorUserId=fixture.Admin.Id,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode="G01_R2_SMOKE_RESTORED",EntityType="DevelopmentFixture",EntityId=fixture.RunTag,Summary="Tiếp tục phòng mẫu trong đúng fixture đã duyệt.",Reason="Reuse persisted owned room/type/rate; zero new fixture rows."});
            await restore.SaveChangesAsync();await transaction.CommitAsync();
        }
        var type = fixture.ResumedSmoke?(await fixture.Inventory.Type(fixture.Admin,fixture.ResumedTypeId))!:await fixture.NewType("SHOWCASE", slots: 2);
        var room = fixture.ResumedSmoke?(await fixture.Inventory.Room(fixture.Admin,fixture.ResumedRoomId))!:await fixture.NewRoom(type, cap: 1);
        Assert.Equal(303, (await fixture.Inventory.RoomAction(fixture.Admin, room.Id, "Ready",
            await fixture.Intent("INV_ROOM_READY", room.Id), inspected: true)).Status);

        await using var host = new RevisionTwoNativeHost(fixture);
        host.UseKestrel(0);
        host.StartServer();
        using(var scope=host.Services.CreateScope())
        {
            var runtime=scope.ServiceProvider.GetRequiredService<PetHotel.Infrastructure.Persistence.AppDbContext>();
            var connection=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(runtime.Database.GetDbConnection().ConnectionString);
            Assert.False(connection.IntegratedSecurity);Assert.Equal("pethotel_app",connection.UserID);
            await using var query=runtime.Database.GetDbConnection().CreateCommand();await runtime.Database.OpenConnectionAsync();query.CommandText="SELECT ORIGINAL_LOGIN()";
            Assert.Equal("pethotel_app",Convert.ToString(await query.ExecuteScalarAsync()));
        }
        var webRoot = host.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var photo = Path.Combine(webRoot, "images", "design-demo", "dog-suite.jpg");
        if(!fixture.ResumedSmoke)await using (var input = File.OpenRead(photo))
            Assert.Equal(303, (await fixture.Media.Upload(fixture.Admin, type.Id,
                [new(input, "licensed-room-illustration.jpg", "image/jpeg")], "ILLUSTRATION",
                "Ảnh minh họa góc nghỉ; không phải ảnh cơ sở MyPet.", true,
                await fixture.Intent("PUB_ROOM_PHOTO_UPLOADED", type.Id))).Status);
        if(!fixture.ResumedSmoke)Assert.Equal(303, (await fixture.Pricing.Add(fixture.Admin, type.Id,
            new("Mức giá kiểm thử", 0, 20.01m, 400000, 120000), InventoryRules.Today(fixture.Clock), null,
            await fixture.Intent("PRICE_RATE_CREATED", type.Id))).Status);
        Assert.Equal(303, (await fixture.Inventory.TypeAction(fixture.Admin, type.Id, "Publish",
            await fixture.Intent("INV_TYPE_PUBLISHED", type.Id))).Status);

        var privateSession = new
        {
            Endpoint = host.ClientOptions.BaseAddress.AbsoluteUri,
            fixture.RunTag,
            fixture.Emails,
            fixture.Password,
            TypeId = type.Id,
            Slug = type.Value.Slug,
            RoomId = room.Id,
            fixture.MediaRoot,
            Go = InventoryDevelopmentFixture.Revision2Go
        };
        await File.WriteAllTextAsync(Path.Combine(output, "private", "session.json"), JsonSerializer.Serialize(privateSession));
        File.Copy(photo, Path.Combine(output, "private", "upload.jpg"));
        File.Copy(Path.Combine(webRoot, "images", "design-demo", "pet-lounge.jpg"), Path.Combine(output, "private", "upload-second.jpg"));
        await File.WriteAllTextAsync(Path.Combine(output, "session-started.json"), JsonSerializer.Serialize(new
        {
            fixture.RunTag, TypeId = type.Id, RoomId = room.Id,
            NativeKestrel = true, Runtime = "pethotel_app", PermissionProvisioning = false,
            CanonicalCredentialsUsed = false, DemoSeedExecuted = false
        }));

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(80));
        string? lastControl = null;
        while (!File.Exists(Path.Combine(output, "browser-complete.txt")))
        {
            // Test-only file coordination; no HTTP endpoint or production fault switch is added.
            var controlPath = Path.Combine(output, "private", "server-control.json");
            if (File.Exists(controlPath))
            {
                using var control = JsonDocument.Parse(await File.ReadAllTextAsync(controlPath, timeout.Token));
                var id = control.RootElement.GetProperty("id").GetString();
                if (id != lastControl)
                {
                    var point = control.RootElement.GetProperty("failAt").GetString();
                    if (point is not (null or "AfterFlush" or "BeforeAudit" or "AfterCommit"))
                        throw new InvalidOperationException("Unsupported bounded fixture fault point.");
                    fixture.Observer.FailAt = point;
                    lastControl = id;
                    await File.WriteAllTextAsync(Path.Combine(output, "private", "server-control-ack.json"),
                        JsonSerializer.Serialize(new { id, failAt = point }), timeout.Token);
                }
            }
            await Task.Delay(500, timeout.Token);
        }
        fixture.Observer.FailAt = null;
        Assert.Equal("PASS", (await File.ReadAllTextAsync(Path.Combine(output, "browser-complete.txt"), timeout.Token)).Trim());
        using var result = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output, "browser-result.json"), timeout.Token));
        var checks = result.RootElement.GetProperty("checks").EnumerateArray().ToArray();
        Assert.NotEmpty(checks);
        Assert.All(checks, check => Assert.True(check.GetProperty("pass").GetBoolean(), check.GetProperty("id").GetString()));

        await using var db = fixture.Fresh();
        Assert.Equal(0, await db.RoomTypes.CountAsync(x => x.Code.StartsWith(fixture.RunTag + "-") && x.TargetSpecies != "DOG" && x.TargetSpecies != "CAT"));
        Assert.True(await db.Rooms.AnyAsync(x => x.Id == room.Id && x.SlotCapacity == 1 && x.IsActive));
        Assert.True(await db.RoomTypeMedias.AnyAsync(x => x.RoomTypeId == type.Id));
        Assert.Equal(3, await db.Users.CountAsync(x => fixture.OwnedUsers.Contains(x.Id) && x.AccountStatus == "ACTIVE"));
        await fixture.Receipt("R2_BROWSER_FRESH_SQL", new
        {
            TypeId = type.Id, RoomId = room.Id, NativeBrowserChecks = checks.Length,
            ActualUnitCapacity = 1, TypeCeiling = 2, RealSql = true, CanonicalAccountsUntouched = true
        });
    }
}
