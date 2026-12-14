using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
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
using Microsoft.Extensions.Options;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Security.Auth;
using PetHotel.Tests.Integration.Profiles;
namespace PetHotel.Tests.Integration.Admin;

public sealed class AdminSqlFactAttribute:FactAttribute {public AdminSqlFactAttribute(){if(Environment.GetEnvironmentVariable("ADM001_SQL_GO")!="human-signed" && !ProfileSqlEnvelope.Enabled)Skip="BLOCKED until ADM-specific signed identity/recovery/backup SHA256/owned-clone S1-S4 receipt is complete.";}}
public sealed class AdminSqlTheoryAttribute:TheoryAttribute {public AdminSqlTheoryAttribute(){if(Environment.GetEnvironmentVariable("ADM001_SQL_GO")!="human-signed" && !ProfileSqlEnvelope.Enabled)Skip="Requires complete ADM001 S1-S4 receipt; legacy SQL flags confer no authority.";}}
[CollectionDefinition("ADM001 owned SQL",DisableParallelization=true)]public sealed class AdminSqlCollection{}
internal sealed class AdminGuard : DbConnectionInterceptor
{
    internal readonly string Clone;internal readonly Guid Guid;internal readonly string Run;internal readonly string Root;
    private readonly string migrations;
    private readonly ProfileSqlEnvelope? profileEnvelope;
    internal AdminGuard(ProfileSqlEnvelope envelope){envelope.VerifyAuthority();profileEnvelope=envelope;Clone=envelope.Clone;Guid=envelope.CloneGuid;Root=envelope.Root;Run=Clone["PetHotel_ADM001_Profile_Fixtures_".Length..];migrations=envelope.Snapshot;}
    internal AdminGuard()
    {
        if(Environment.GetEnvironmentVariable("ADM001_SQL_GO")!="human-signed")throw new InvalidOperationException("ADM SQL gate closed");
        foreach(var key in new[]{"AUTH_LOCAL_GO","AUTH_D2_GO","AUTH_R3_FIXTURE_GO","AUTH_R3_LIFECYCLE_CLONE","PETHOTEL_TEST_SQL","PETHOTEL_TEST_SQL_MIGRATOR","PETHOTEL_ALLOW_ISOLATED_SQL_TESTS"})if(Environment.GetEnvironmentVariable(key)is not null)throw new InvalidOperationException("Legacy SQL flag prohibited");
        Root=Environment.GetEnvironmentVariable("ADM001_PRIVATE_DIR")??throw new InvalidOperationException("Private ADM receipt directory missing");
        using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,"recovery.json")));var r=doc.RootElement;
        Run=Environment.GetEnvironmentVariable("ADM001_RUN_ID")??"";Clone=r.GetProperty("Clone").GetString()!;Guid=System.Guid.Parse(r.GetProperty("CloneGuid").GetString()!);
        migrations=r.GetProperty("MigrationSnapshot").GetString()!;
        if(r.GetProperty("Task").GetString()!="ADM-001"||Run!=r.GetProperty("RunId").GetString()||!System.Text.RegularExpressions.Regex.IsMatch(Run,"^[A-Za-z0-9_]+$")||Clone!="PetHotel_ADM001_Fixtures_"+Run||r.GetProperty("SourceGuid").GetString()!="53a98005-ef14-4f87-b41d-4aab688ae9d7"||r.GetProperty("Machine").GetString()!="LAPTOP-OP60JBSA"||r.GetProperty("Governance").GetString()!="0c8510ebeffff86eb954bd8f3af20401bae76802"||r.GetProperty("BackupHash").GetString()?.Length!=64||r.GetProperty("CheckDb").GetString()!="PASS"||r.GetProperty("Restore").GetString()!="PASS"||r.GetProperty("VerifyOnly").GetString()!="PASS")throw new InvalidOperationException("Incomplete ADM authority/recovery identity");
        var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Root,"approval.md"))));if(!hash.Equals(r.GetProperty("ApprovalHash").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Approval digest mismatch");
    }
    internal string Connection=>$"Server=.;Database={Clone};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5";
    internal async Task Verify(DbConnection connection,CancellationToken ct=default)
    {
        if(profileEnvelope is not null){await profileEnvelope.Verify(connection,ct);return;}
        using var command=connection.CreateCommand();command.CommandText="""
            IF DB_NAME()<>@name OR CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))<>N'LAPTOP-OP60JBSA'
              OR NOT EXISTS(SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid=@guid)
              OR NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId='20261031050445_GlobalSchemaBaselineV1_1')
              OR NOT EXISTS(SELECT 1 FROM msdb.dbo.restorehistory WHERE destination_database_name=@name)
              THROW 51800,'ADM clone guard failed',1;
            IF (SELECT MigrationId,ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId FOR JSON PATH) COLLATE Latin1_General_100_BIN2 <> @migrations COLLATE Latin1_General_100_BIN2
              THROW 51800,'ADM migration snapshot drift',1;
            """;
        command.Parameters.Add(new SqlParameter("@name",Clone));command.Parameters.Add(new SqlParameter("@guid",Guid));command.Parameters.Add(new SqlParameter("@migrations",migrations));await command.ExecuteNonQueryAsync(ct);
    }
    public override Task ConnectionOpenedAsync(DbConnection connection,ConnectionEndEventData eventData,CancellationToken cancellationToken=default)=>Verify(connection,cancellationToken);
    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection c,ConnectionEventData e,InterceptionResult result,CancellationToken ct=default){profileEnvelope?.BeforeOpen(c);return ValueTask.FromResult(result);}
    public override InterceptionResult ConnectionOpening(DbConnection c,ConnectionEventData e,InterceptionResult result){profileEnvelope?.BeforeOpen(c);return result;}
    public override void ConnectionOpened(DbConnection c,ConnectionEndEventData e){if(profileEnvelope is not null)profileEnvelope.Verify(c).GetAwaiter().GetResult();}
}
internal sealed class AdminFaults:SaveChangesInterceptor
{
    internal string? LedgerPath;
    internal string? Mode;private bool roleDelete,audit,userWrite;internal bool Fired;
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e,InterceptionResult<int> result,CancellationToken ct=default)
    {
        if(LedgerPath is {} path)foreach(var entry in e.Context!.ChangeTracker.Entries<ApplicationUser>().Where(x=>x.State==EntityState.Added))
            File.AppendAllText(path,$"{DateTimeOffset.UtcNow:o} beforeSaveUser={entry.Entity.Id:D}\n");
        roleDelete=e.Context!.ChangeTracker.Entries<IdentityUserRole<System.Guid>>().Any(x=>x.State==EntityState.Deleted);
        audit=e.Context.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added);
        userWrite=e.Context.ChangeTracker.Entries<ApplicationUser>().Any(x=>x.State==EntityState.Modified);
        return ValueTask.FromResult(result);
    }
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e,int result,CancellationToken ct=default)
    {if(Mode=="role-delete"&&roleDelete||Mode=="audit"&&audit||Mode=="stamp"&&userWrite){Fired=true;throw new DbUpdateException("Controlled ADM fault AFTER SQL flush");}return ValueTask.FromResult(result);}
}
internal sealed class AdminRace
{
    internal int? ForcedReturnCode;internal int Calls;
    internal readonly AsyncLocal<string?> Tag=new();internal TaskCompletionSource Held=new(TaskCreationOptions.RunContinuationsAsynchronously),Trying=new(TaskCreationOptions.RunContinuationsAsynchronously),Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal bool Enabled;
}
internal sealed class OrderedAdminLock(AppDbContext db,ILogger<SqlServerApplicationLockManager> logger,AdminRace race):IApplicationLockManager
{
    readonly SqlServerApplicationLockManager real=new(db,logger);
    public async Task<ApplicationLockResult> AcquireAsync(ApplicationLockResource resource,int timeoutMilliseconds=5000,CancellationToken cancellationToken=default)
    {
        Interlocked.Increment(ref race.Calls);
        if(race.ForcedReturnCode is {} code)return ApplicationLockResult.FromFailureCode(resource.Name,code);
        if(race.Enabled&&race.Tag.Value=="second")race.Trying.TrySetResult();
        var result=await real.AcquireAsync(resource,timeoutMilliseconds,cancellationToken);
        if(race.Enabled&&race.Tag.Value=="first"&&result.IsAcquired){race.Held.TrySetResult();await race.Release.Task.WaitAsync(TimeSpan.FromSeconds(4),cancellationToken);}return result;
    }
    public Task<ApplicationLockResult> AcquireMultipleAsync(IReadOnlyCollection<ApplicationLockResource> resources,int timeoutMilliseconds=5000,CancellationToken cancellationToken=default)=>real.AcquireMultipleAsync(resources,timeoutMilliseconds,cancellationToken);
}
internal sealed class AdminTargetBarrier:DbCommandInterceptor
{
    internal Guid Target;internal string? Email;internal bool Active;private int count;
    internal readonly TaskCompletionSource Held=new(TaskCreationOptions.RunContinuationsAsynchronously),Waiting=new(TaskCreationOptions.RunContinuationsAsynchronously),Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool Matches(DbCommand cmd)=>Active&&cmd.CommandText.Contains("UPDLOCK",StringComparison.OrdinalIgnoreCase)&&cmd.Parameters.Cast<DbParameter>().Any(p=>p.Value is Guid id&&id==Target||p.Value is string value&&Email is not null&&value.Equals(Email,StringComparison.OrdinalIgnoreCase));
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand cmd,CommandEventData e,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
    {if(Matches(cmd)&&Interlocked.Increment(ref count)==2)Waiting.TrySetResult();return ValueTask.FromResult(result);}
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand cmd,CommandExecutedEventData e,DbDataReader reader,CancellationToken ct=default)
    {if(Matches(cmd)&&Held.TrySetResult())await Release.Task.WaitAsync(TimeSpan.FromSeconds(4),ct);return reader;}
}
internal sealed class AdminSqlHost(AdminGuard guard,AdminFaults faults,AdminRace race,AdminTargetBarrier targetRace,Action<IServiceCollection>? configure=null):WebApplicationFactory<Program>
{
    internal bool Native;
    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseEnvironment("Development");b.ConfigureLogging(l=>l.ClearProviders());
        b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(new Dictionary<string,string?>{["Auth:IpHashKey"]=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),["Auth:IpHashKeyVersion"]="adm-test",["ConnectionStrings:PetHotelDb"]="Server=.;Database=PetHotel;Integrated Security=True;Encrypt=True;TrustServerCertificate=True",["Http:RedirectToHttps"]="false"}));
        b.ConfigureServices(s=>{s.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();s.AddDbContext<AppDbContext>(o=>o.UseSqlServer(guard.Connection).AddInterceptors(guard,faults,targetRace));s.AddSingleton(race);s.Replace(ServiceDescriptor.Scoped<IApplicationLockManager,OrderedAdminLock>());configure?.Invoke(s);});
    }
    internal Browser Browser()=>Native?new(new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){BaseAddress=ClientOptions.BaseAddress}):new(CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false,HandleCookies=false}));
}
internal sealed class AdminSqlFixture:IAsyncDisposable
{
    internal readonly AdminGuard Guard;internal readonly AdminFaults Faults=new();internal readonly AdminRace Race=new();internal readonly AdminSqlHost Host;
    internal readonly AdminTargetBarrier TargetRace=new();
    internal readonly string Password=Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))+"aA1";
    internal readonly Guid A=Guid.NewGuid(),B=Guid.NewGuid();internal readonly string EmailA="adm001-"+Guid.NewGuid().ToString("N")+"@example.invalid",EmailB="adm001-"+Guid.NewGuid().ToString("N")+"@example.invalid";
    internal AdminActor ActorA=null!,ActorB=null!;private readonly FileStream lease;
    internal AdminSqlFixture(Action<IServiceCollection>? configure=null):this(ProfileSqlEnvelope.Enabled?new AdminGuard(ProfileSqlEnvelope.Load()):new AdminGuard(),configure){}
    internal AdminSqlFixture(ProfileSqlEnvelope envelope,Action<IServiceCollection>? configure=null):this(new AdminGuard(envelope),configure){}
    private AdminSqlFixture(AdminGuard guard,Action<IServiceCollection>? configure){Guard=guard;lease=new FileStream(Path.Combine(Guard.Root,ProfileSqlEnvelope.Enabled?"profile-test.lock":"task.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);Faults.LedgerPath=Path.Combine(Guard.Root,"synthetic-ledger.txt");Host=new(Guard,Faults,Race,TargetRace,configure);}
    internal async Task<object?> Sql(string sql,Guid id=default)
    {await using var c=new SqlConnection(Guard.Connection);await c.OpenAsync();await Guard.Verify(c);using var cmd=new SqlCommand(sql,c);cmd.Parameters.AddWithValue("@id",id);return await cmd.ExecuteScalarAsync();}
    internal async Task Initialize()
    {
        File.AppendAllText(Path.Combine(Guard.Root,"synthetic-ledger.txt"),$"{DateTimeOffset.UtcNow:o} clone={Guard.Clone} setupA={A:D} setupB={B:D}\n");
        await using var scope=Host.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(db.Database.HasPendingModelChanges());
        await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted))
        {
            var held=await scope.ServiceProvider.GetRequiredService<IApplicationLockManager>().AcquireAsync(ApplicationLockResource.AdminInvariant);Assert.True(held.IsAcquired);
            var role=await db.Roles.SingleAsync(r=>r.NormalizedName=="ADMIN");var now=DateTime.UtcNow;
            foreach(var (id,email) in new[]{(A,EmailA),(B,EmailB)})
            {
                var u=new ApplicationUser{Id=id,UserName=email,NormalizedUserName=email.ToUpperInvariant(),Email=email,NormalizedEmail=email.ToUpperInvariant(),FullName="ADM001 controlled actor",AccountStatus="ACTIVE",SecurityStamp=Guid.NewGuid().ToString("N"),ConcurrencyStamp=Guid.NewGuid().ToString("N"),CreatedAtUtc=now,UpdatedAtUtc=now,LockoutEnabled=true};u.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(u,Password);db.Users.Add(u);db.UserRoles.Add(new(){UserId=id,RoleId=role.Id});db.StaffProfiles.Add(new(){Id=Guid.NewGuid(),UserId=id,StaffCode="ADM001-"+id.ToString("N")[..20],CreatedByUserId=id,CreatedAtUtc=now,UpdatedAtUtc=now,IsActiveDuty=true});
            }
            await db.SaveChangesAsync();
            if(ProfileSqlEnvelope.Enabled)
            {
                var copiedOrPriorAdmins=await db.Users.Where(u=>u.Id!=A&&u.Id!=B&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&ur.RoleId==role.Id)).Select(u=>u.Id).ToListAsync();
                File.AppendAllText(Path.Combine(Guard.Root,"synthetic-ledger.txt"),$"{DateTimeOffset.UtcNow:o} beforeCloneOnlyAdminLock={string.Join(',',copiedOrPriorAdmins)}\n");
            }
            await db.Users.Where(u=>u.Id!=A&&u.Id!=B&&db.UserRoles.Any(ur=>ur.UserId==u.Id&&ur.RoleId==role.Id)).ExecuteUpdateAsync(s=>s.SetProperty(u=>u.AccountStatus,"LOCKED").SetProperty(u=>u.SecurityStamp,Guid.NewGuid().ToString("N")).SetProperty(u=>u.UpdatedAtUtc,now));
            await tx.CommitAsync();
        }
        using var a=await Login(EmailA);using var b=await Login(EmailB);ActorA=Actor(a,A);ActorB=Actor(b,B);
        Assert.Equal(2,Convert.ToInt32(await Sql("SELECT COUNT(*) FROM dbo.AspNetUsers u JOIN dbo.AspNetUserRoles ur ON ur.UserId=u.Id JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE r.Name='ADMIN' AND u.AccountStatus='ACTIVE'")));
    }
    internal async Task<Browser> Login(string email)
    {var browser=Host.Browser();using var response=await browser.Post("Login",new(){["Email"]=email,["Password"]=Password});Assert.Equal(System.Net.HttpStatusCode.Redirect,response.StatusCode);Assert.NotNull(browser.AuthCookie);return browser;}
    private AdminActor Actor(Browser b,Guid id)
    {var ticket=Host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(SessionSecurity.Scheme).TicketDataFormat.Unprotect(b.AuthCookie!)!;Assert.Equal(id.ToString(),ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier));Assert.Equal("ADMIN",ticket.Principal.FindFirstValue(ClaimTypes.Role));return new(id,ticket.Principal.FindFirstValue(SessionSecurity.Stamp)!,"::1",Guid.NewGuid().ToString("N"));}
    internal IAdminService Service=>new PetHotel.Infrastructure.Persistence.Admin.SqlAdminService(Host.Services.GetRequiredService<IServiceScopeFactory>());
    internal StaffCreation Input(string role="STAFF")=>new("ADM001 synthetic employee","adm001-"+Guid.NewGuid().ToString("N")+"@example.invalid",null,role,"ADM001-"+Guid.NewGuid().ToString("N")[..20],null,null,Password);
    internal async Task<Guid> Create(string role="STAFF")
    {var r=await Service.Create(ActorA,Input(role));Assert.Equal(303,r.Status);var id=r.TargetId!.Value;File.AppendAllText(Path.Combine(Guard.Root,"synthetic-ledger.txt"),$"ownedTarget={id:D}\n");return id;}
    internal async Task<string> Snapshot(Guid id)
    {return (string)(await Sql("SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',CONCAT((SELECT * FROM dbo.AspNetUsers WHERE Id=@id FOR JSON PATH,INCLUDE_NULL_VALUES),(SELECT * FROM dbo.AspNetUserRoles WHERE UserId=@id FOR JSON PATH),(SELECT * FROM dbo.StaffProfile WHERE UserId=@id FOR JSON PATH,INCLUDE_NULL_VALUES),(SELECT * FROM dbo.AuditLog WHERE EntityId=CONVERT(nvarchar(36),@id) ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES))),2)",id))!;}
    public async ValueTask DisposeAsync(){Faults.Mode=null;Race.Release.TrySetResult();TargetRace.Release.TrySetResult();await Host.DisposeAsync();lease.Dispose();}
}
