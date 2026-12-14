using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Tests.Integration.Profiles;

public sealed class AvatarSqlFactAttribute : FactAttribute
{
    public AvatarSqlFactAttribute() { if(Environment.GetEnvironmentVariable("PETHOTEL_AVATAR_GO")!="human-approved" && !ProfileSqlEnvelope.Enabled)Skip="Requires new avatar-specific backup/restore/migration receipt and isolated clone."; }
}
public sealed class AvatarBrowserFactAttribute : FactAttribute
{
    public AvatarBrowserFactAttribute() { if(Environment.GetEnvironmentVariable("PETHOTEL_AVATAR_GO")!="human-approved"||Environment.GetEnvironmentVariable("PETHOTEL_AVATAR_PIPE") is null)Skip="Requires guarded avatar clone and private Playwright IPC."; }
}
[CollectionDefinition("Avatar owned SQL",DisableParallelization=true)]public sealed class AvatarSqlCollection;

internal sealed class AvatarGuard : DbConnectionInterceptor
{
    internal readonly string Root, Clone, Connection;internal readonly Guid CloneGuid;
    private readonly string snapshot;
    private readonly ProfileSqlEnvelope? profileEnvelope;
    internal AvatarGuard(ProfileSqlEnvelope envelope)
    { envelope.VerifyAuthority();profileEnvelope=envelope;Root=envelope.Root;Clone=envelope.Clone;CloneGuid=envelope.CloneGuid;snapshot=envelope.Snapshot;Connection=envelope.Connection; }
    internal AvatarGuard()
    {
        if(Environment.GetEnvironmentVariable("PETHOTEL_AVATAR_GO")!="human-approved")throw new InvalidOperationException("Avatar SQL gate closed");
        Root=Environment.GetEnvironmentVariable("PETHOTEL_AVATAR_PRIVATE")??throw new InvalidOperationException("Missing avatar recovery directory");
        using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,"recovery.json")));var r=json.RootElement;
        Clone=r.GetProperty("Clone").GetString()!;CloneGuid=r.GetProperty("CloneGuid").GetGuid();snapshot=r.GetProperty("MigrationSnapshot").GetString()!;
        if(r.GetProperty("Task").GetString()!="UserAvatar"||!Regex.IsMatch(Clone,"^PetHotel_Avatar_Fixtures_[0-9]{8}_[0-9]{6}_[a-f0-9]{8}$")
            ||r.GetProperty("SourceGuid").GetString()!="53a98005-ef14-4f87-b41d-4aab688ae9d7"||CloneGuid==Guid.Parse("53a98005-ef14-4f87-b41d-4aab688ae9d7")
            ||r.GetProperty("Machine").GetString()!="LAPTOP-OP60JBSA"||r.GetProperty("BackupHash").GetString()?.Length!=64
            ||r.GetProperty("CheckDb").GetString()!="PASS"||r.GetProperty("Restore").GetString()!="PASS"||r.GetProperty("VerifyOnly").GetString()!="PASS"
            ||r.GetProperty("Migration").GetString()!="20261105143630_AddUserAvatar")throw new InvalidOperationException("Incomplete avatar recovery identity");
        var scriptHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Root,"avatar-migration.sql"))));
        if(scriptHash!=r.GetProperty("MigrationScriptHash").GetString())throw new InvalidOperationException("Avatar migration digest mismatch");
        Connection=new SqlConnectionStringBuilder{DataSource=".",InitialCatalog=Clone,IntegratedSecurity=true,Encrypt=true,TrustServerCertificate=true,ConnectTimeout=5}.ConnectionString;
    }
    internal async Task Verify(DbConnection connection,CancellationToken ct=default)
    {
        if(profileEnvelope is not null){await profileEnvelope.Verify(connection,ct);return;}
        using var cmd=connection.CreateCommand();cmd.CommandText="""
            IF DB_NAME()<>@clone OR CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))<>N'LAPTOP-OP60JBSA'
             OR NOT EXISTS(SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid=@guid)
             OR NOT EXISTS(SELECT 1 FROM msdb.dbo.restorehistory WHERE destination_database_name=@clone)
             OR ISNULL(COL_LENGTH('dbo.AspNetUsers','AvatarStorageKey'),-1)<>36 THROW 51800,'Avatar clone guard failed',1;
            IF (SELECT MigrationId,ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId FOR JSON PATH) COLLATE Latin1_General_100_BIN2 <> @snapshot COLLATE Latin1_General_100_BIN2
             THROW 51800,'Avatar migration snapshot drift',1;
            """;
        cmd.Parameters.Add(new SqlParameter("@clone",Clone));cmd.Parameters.Add(new SqlParameter("@guid",CloneGuid));cmd.Parameters.Add(new SqlParameter("@snapshot",snapshot));await cmd.ExecuteNonQueryAsync(ct);
    }
    public override Task ConnectionOpenedAsync(DbConnection c,ConnectionEndEventData e,CancellationToken ct=default)=>Verify(c,ct);
    public override void ConnectionOpened(DbConnection c,ConnectionEndEventData e)=>Verify(c).GetAwaiter().GetResult();
    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection c,ConnectionEventData e,InterceptionResult result,CancellationToken ct=default){profileEnvelope?.BeforeOpen(c);return ValueTask.FromResult(result);}
    public override InterceptionResult ConnectionOpening(DbConnection c,ConnectionEventData e,InterceptionResult result){profileEnvelope?.BeforeOpen(c);return result;}
}
internal sealed class AvatarFault : SaveChangesInterceptor
{
    internal bool FailAfterFlush;
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e,int result,CancellationToken ct=default)
    {if(FailAfterFlush)throw new DbUpdateException("Controlled avatar rollback after SQL flush");return ValueTask.FromResult(result);}
}
internal sealed class AvatarFaultStore(string root):IAvatarStore
{
    private readonly PetHotel.Infrastructure.Integrations.Media.LocalAvatarStore inner=new(new(root,true));
    internal bool FailWrite,FailDelete;
    public Task<string> Write(byte[] b,CancellationToken ct)=>FailWrite?throw new IOException("Controlled store failure"):inner.Write(b,ct);
    public Task<byte[]?> Read(string key,CancellationToken ct)=>inner.Read(key,ct);
    public Task Delete(string key,CancellationToken ct)=>FailDelete?throw new IOException("Controlled cleanup failure"):inner.Delete(key,ct);
}
internal sealed class AvatarHost(AvatarGuard guard,AvatarFault fault,string files,AvatarFaultStore store,ProfileCommitFault? commitFault=null):WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseEnvironment("Development");b.ConfigureLogging(l=>l.ClearProviders());
        b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{["Auth:IpHashKey"]=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),["Auth:IpHashKeyVersion"]="avatar-test",["ConnectionStrings:PetHotelDb"]="Server=.;Database=PetHotel;Integrated Security=True;Encrypt=True;TrustServerCertificate=True",["Uploads:AvatarRoot"]=files,["Http:RedirectToHttps"]="false"}));
        b.ConfigureServices(s=>{s.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();s.AddDbContext<AppDbContext>(o=>{o.UseSqlServer(guard.Connection).AddInterceptors(guard,fault);if(commitFault is not null)o.AddInterceptors(commitFault);});s.Replace(ServiceDescriptor.Singleton<IAvatarStore>(store));});
    }
}
internal sealed record AvatarAccount(Guid Id,string Role,string Email,string Password,AvatarActor Actor);
internal sealed class AvatarFixture : IAsyncDisposable
{
    internal readonly AvatarGuard Guard;internal readonly AvatarFault Fault=new();internal AvatarHost Host;
    internal readonly string Files;internal readonly AvatarFaultStore Store;internal readonly List<AvatarAccount> Accounts=[];private readonly FileStream lease;
    private readonly bool adminWithoutEmployment;
    private readonly ProfileCommitFault? commitFault;
    internal AvatarFixture():this(new AvatarGuard(),false,null){}
    internal AvatarFixture(ProfileSqlEnvelope envelope,bool missingAdminEmployment=false,ProfileCommitFault? commitFault=null):this(new AvatarGuard(envelope),missingAdminEmployment,commitFault){}
    private AvatarFixture(AvatarGuard guard,bool missingAdminEmployment,ProfileCommitFault? transactionFault)
    {
        Guard=guard;adminWithoutEmployment=missingAdminEmployment;commitFault=transactionFault;
        lease=new(Path.Combine(Guard.Root,ProfileSqlEnvelope.Enabled?"profile-test.lock":"avatar-test.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        Files=Path.Combine(Guard.Root,"files",Guid.NewGuid().ToString("N"));Store=new(Files);Host=new(Guard,Fault,Files,Store,commitFault);
    }
    internal IAvatarService Service=>new PetHotel.Infrastructure.Persistence.Profiles.SqlAvatarService(Host.Services.GetRequiredService<IServiceScopeFactory>(),Host.Services.GetRequiredService<IAvatarStore>(),Host.Services.GetRequiredService<IAvatarImageProcessor>(),Host.Services.GetRequiredService<TimeProvider>(),Host.Services.GetRequiredService<ILogger<PetHotel.Infrastructure.Persistence.Profiles.SqlAvatarService>>());
    internal async Task Initialize()
    {
        await using var scope=Host.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();Assert.False(db.Database.HasPendingModelChanges());
        foreach(var role in new[]{"CUSTOMER","STAFF","ADMIN"})
        {
            var id=Guid.NewGuid();var email="avatar-"+id.ToString("N")+"@example.invalid";var password=Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))+"aA1";var now=DateTime.UtcNow;
            var user=new ApplicationUser{Id=id,UserName=email,NormalizedUserName=email.ToUpperInvariant(),Email=email,NormalizedEmail=email.ToUpperInvariant(),FullName="Kiểm thử ảnh "+role,SecurityStamp=Guid.NewGuid().ToString("N"),ConcurrencyStamp=Guid.NewGuid().ToString("N"),CreatedAtUtc=now,UpdatedAtUtc=now,AccountStatus="ACTIVE",LockoutEnabled=true};
            user.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(user,password);
            // Ledger before writes. These records belong only to this disposable restored clone.
            File.AppendAllText(Path.Combine(Guard.Root,"synthetic-ledger.txt"),$"{DateTimeOffset.UtcNow:o} clone={Guard.Clone} user={id:D} role={role} files={Path.GetFileName(Files)}\n");
            db.Users.Add(user);db.UserRoles.Add(new(){UserId=id,RoleId=await db.Roles.Where(r=>r.NormalizedName==role).Select(r=>r.Id).SingleAsync()});
            if(role=="CUSTOMER")db.CustomerProfiles.Add(new(){Id=Guid.NewGuid(),UserId=id,CreatedAtUtc=now,UpdatedAtUtc=now});
            else if(role!="ADMIN"||!adminWithoutEmployment) db.StaffProfiles.Add(new(){Id=Guid.NewGuid(),UserId=id,StaffCode="AV-"+id.ToString("N")[..24],CreatedByUserId=id,CreatedAtUtc=now,UpdatedAtUtc=now,IsActiveDuty=true});
            Accounts.Add(new(id,role,email,password,new(id,user.SecurityStamp!,role)));
        }
        await db.SaveChangesAsync();
    }
    internal async Task<string?> Key(Guid id)
    {await using var s=Host.Services.CreateAsyncScope();return await s.ServiceProvider.GetRequiredService<AppDbContext>().Users.Where(u=>u.Id==id).Select(u=>u.AvatarStorageKey).SingleAsync();}
    internal async Task Update(Guid id,Action<ApplicationUser> change)
    {await using var s=Host.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AppDbContext>();change(await db.Users.SingleAsync(u=>u.Id==id));await db.SaveChangesAsync();}
    internal async Task Restart()
    {await Host.DisposeAsync();Host=new(Guard,Fault,Files,Store,commitFault);}
    public async ValueTask DisposeAsync(){Fault.FailAfterFlush=false;await Host.DisposeAsync();lease.Dispose();}
}
