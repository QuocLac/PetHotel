using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Support;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Tests.Integration.Support;

public sealed class SupportDevelopmentFactAttribute : FactAttribute
{
    public SupportDevelopmentFactAttribute() { if (Environment.GetEnvironmentVariable("G02_DEV_SQL_GO") != "GO-G02-ONEPASS-01") Skip = "NOT_RUN: scoped G02 Development SQL GO and private configuration required."; }
}
public sealed class SupportNativeFactAttribute : FactAttribute
{
    public SupportNativeFactAttribute() { if (Environment.GetEnvironmentVariable("G02_DEV_SQL_GO") != "GO-G02-ONEPASS-01" || Environment.GetEnvironmentVariable("G02_RUN_BROWSER") != "1") Skip = "NOT_RUN: explicit native browser run and scoped G02 GO required."; }
}
[CollectionDefinition("G02 Development SQL", DisableParallelization = true)]
public sealed class SupportDevelopmentCollection { }
internal sealed class SupportEnvironment(string root) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = "Development";
    public string ApplicationName { get; set; } = "PetHotel.Web";
    public string ContentRootPath { get; set; } = root;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
internal sealed class SupportFixtureClock : TimeProvider
{
    public DateTimeOffset? Frozen;
    public override DateTimeOffset GetUtcNow() => Frozen ?? DateTimeOffset.UtcNow;
}
internal sealed class SupportFault : ISupportCommitObserver
{
    public Func<Task>? BeforeLocks;
    public string? Point; public bool Cancel; public bool FailRecovery; private int remaining;
    public void Arm(string point, bool cancel = false) { Point = point; Cancel = cancel; remaining = 1; }
    public Task Observe(string point, CancellationToken ct)
    {
        if (point == "BeforeLocks" && BeforeLocks is { } callback) { BeforeLocks = null; return callback(); }
        if (point == "BeforeRecovery" && FailRecovery) { FailRecovery = false; throw new IOException("Owned recovery outage."); }
        if (Point == point && Interlocked.Exchange(ref remaining, 0) == 1)
        { Point = null; if (Cancel) throw new OperationCanceledException(); throw new IOException("Owned G02 injected failure."); }
        return Task.CompletedTask;
    }
}
internal sealed class SupportLockFault
{
    public Queue<int> Returns { get; } = new();
    public List<Guid> Contexts { get; } = [];
    public void Arm(params int[] codes) { Returns.Clear(); Contexts.Clear(); foreach (var code in codes) Returns.Enqueue(code); }
}
internal sealed class SupportFixtureLocks(AppDbContext db, ILogger<SqlServerApplicationLockManager> log, SupportLockFault fault) : IApplicationLockManager
{
    private readonly SqlServerApplicationLockManager actual = new(db, log);
    public Task<ApplicationLockResult> AcquireAsync(ApplicationLockResource resource, int timeoutMilliseconds = 5000, CancellationToken cancellationToken = default)
    {
        fault.Contexts.Add(db.ContextId.InstanceId);
        return fault.Returns.TryDequeue(out var code) ? Task.FromResult(ApplicationLockResult.FromFailureCode(resource.Name, code)) : actual.AcquireAsync(resource, timeoutMilliseconds, cancellationToken);
    }
    public Task<ApplicationLockResult> AcquireMultipleAsync(IReadOnlyCollection<ApplicationLockResource> resources, int timeoutMilliseconds = 5000, CancellationToken cancellationToken = default) => actual.AcquireMultipleAsync(resources, timeoutMilliseconds, cancellationToken);
}
internal sealed class SupportCodes : ISupportCodeGenerator
{
    public string? Collision; public int Remaining;
    public string Next() => Remaining-- > 0 && Collision is not null ? Collision : SupportRules.NewCode();
}
internal sealed class SupportDevelopmentFixture : IAsyncDisposable
{
    public string RunTag { get; } = "G02-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    public DateTime Began { get; } = DateTime.UtcNow;
    public string Root { get; private set; } = "";
    public string Runtime { get; private set; } = "";
    public string Setup { get; private set; } = "";
    public ServiceProvider Provider { get; private set; } = null!;
    public SupportFault Fault { get; } = new(); public SupportCodes Codes { get; } = new();
    public SupportLockFault Locks { get; } = new();
    public SupportFixtureClock Clock { get; } = new();
    public SupportActor Customer = null!, Other = null!, Admin = null!, Staff = null!, OtherStaff = null!;
    public Guid CustomerId, OtherCustomerId, PetId;
    public string PetCode = "", PurposeCode = "";
    public string Password { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)) + "g!";
    public string GuestEmail { get; } = "kiman." + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant() + "@mypet.invalid";
    public List<Guid> Users { get; } = []; public List<Guid> Tickets { get; } = []; public List<Guid> Policies { get; } = [];
    public Dictionary<string, string> Emails { get; } = [];
    private string? before; private PublicContentApproval approval = null!;
    public ISupportService Service => Provider.GetRequiredService<ISupportService>();
    public AppDbContext Db(bool setup = false) => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(setup ? Setup : Runtime, x => x.CommandTimeout(15)).Options);
    public static string RepositoryRoot()
    { var path = new DirectoryInfo(AppContext.BaseDirectory); while (path is not null && !File.Exists(Path.Combine(path.FullName, "PetHotel.slnx"))) path = path.Parent; return path?.FullName ?? throw new IOException("Repository root missing."); }
    public async Task Initialize()
    {
        if (Environment.GetEnvironmentVariable("G02_DEV_SQL_GO") != "GO-G02-ONEPASS-01") throw new InvalidOperationException("G02 GO required.");
        Root = RepositoryRoot();
        var privatePath = Environment.GetEnvironmentVariable("G02_PRIVATE_CONFIG") ?? throw new InvalidOperationException("Private runtime configuration required.");
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(privatePath)); Runtime = json.RootElement.GetProperty("Runtime").GetString()!; Setup = json.RootElement.GetProperty("Setup").GetString()!;
        foreach (var connection in new[] { Runtime, Setup }) { var b = new SqlConnectionStringBuilder(connection); Assert.Equal(".", b.DataSource); Assert.Equal("PetHotel", b.InitialCatalog); }
        Assert.Equal("pethotel_app", new SqlConnectionStringBuilder(Runtime).UserID); Assert.True(new SqlConnectionStringBuilder(Setup).IntegratedSecurity);
        await using (var db = Db()) { await SupportWriteScope.Target(db, default); var identity = await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN ORIGINAL_LOGIN()=N'pethotel_app' AND USER_NAME()=N'pethotel_app' AND IS_SRVROLEMEMBER('sysadmin')=0 AND IS_ROLEMEMBER('db_owner')=0 THEN 1 ELSE 0 END AS [Value]").SingleAsync(); Assert.Equal(1, identity); }
        before = await ForeignDigest();
        await using (var db = Db(true))
        {
            await SupportWriteScope.Target(db, default);
            var roles = await db.Roles.Where(x => x.NormalizedName == "ADMIN" || x.NormalizedName == "STAFF" || x.NormalizedName == "CUSTOMER").ToDictionaryAsync(x => x.NormalizedName!, x => x.Id);
            Assert.Equal(3, roles.Count); var hasher = new PasswordHasher<ApplicationUser>();
            SupportActor Add(string key, string role, string name)
            {
                var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = key.ToLowerInvariant() + "." + RunTag.ToLowerInvariant() + "@mypet.invalid", FullName = name,
                    AccountStatus = "ACTIVE", SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString("N"), CreatedAtUtc = Began, UpdatedAtUtc = Began, EmailConfirmed = true, PhoneNumber = "0900000000" };
                user.Email = user.UserName; user.NormalizedEmail = user.Email!.ToUpperInvariant(); user.NormalizedUserName = user.NormalizedEmail; user.PasswordHash = hasher.HashPassword(user, Password);
                db.Users.Add(user); db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = roles[role] }); Users.Add(user.Id); Emails[key] = user.Email;
                return new(user.Id, role, user.SecurityStamp, RunTag + key);
            }
            Admin = Add("Admin", "ADMIN", "Điều phối viên MyPet"); Customer = Add("Customer", "CUSTOMER", "Nguyễn An"); Other = Add("Other", "CUSTOMER", "Trần Bình"); Staff = Add("Staff", "STAFF", "Mai Thanh"); OtherStaff = Add("OtherStaff", "STAFF", "Hoàng Phúc");
            CustomerId = Guid.NewGuid(); OtherCustomerId = Guid.NewGuid();
            db.CustomerProfiles.AddRange(new CustomerProfile { Id = CustomerId, UserId = Customer.UserId!.Value, CreatedAtUtc = Began, UpdatedAtUtc = Began }, new CustomerProfile { Id = OtherCustomerId, UserId = Other.UserId!.Value, CreatedAtUtc = Began, UpdatedAtUtc = Began });
            foreach (var staffActor in new[] { Staff, OtherStaff }) db.StaffProfiles.Add(new StaffProfile { Id = Guid.NewGuid(), UserId = staffActor.UserId!.Value, StaffCode = RunTag + (staffActor == Staff ? "A" : "B"), IsActiveDuty = true, JobTitle = "Hỗ trợ khách hàng", CreatedByUserId = Admin.UserId!.Value, CreatedAtUtc = Began, UpdatedAtUtc = Began });
            await db.SaveChangesAsync();
            PurposeCode = RunTag.Replace('-', '_') + "_PURPOSE";
            PolicyFaqEntry Policy(string code, string version, bool current, bool published, string body) => new() { Id = Guid.NewGuid(), EntryCode = code, VersionTag = version, ContentType = "SERVICE_POLICY", Category = "PRIVACY", TitleOrQuestion = "Thông tin tiếp nhận hỗ trợ", ApprovedBodyOrAnswer = body, IsPublished = published, IsCurrentVersion = current, ApprovedAtUtc = published ? Began : null, UpdatedAtUtc = Began, SortOrder = 900 };
            var policyRows = new[] { Policy(PurposeCode, "v0.9", false, true, "Thông báo hỗ trợ trước đây."), Policy(PurposeCode, "v1.0", true, true, "Thông tin chỉ dùng để xử lý yêu cầu hỗ trợ."), Policy(PurposeCode, "v2.0", false, false, "Bản chưa công bố."), Policy(PurposeCode + "_LONG", "v1.0", true, true, new string('Á', 3900) + "<script>x</script>") };
            db.PolicyFaqEntries.AddRange(policyRows); Policies.AddRange(policyRows.Select(x => x.Id)); await db.SaveChangesAsync();
            approval = PublicContentApproval.Load(Path.Combine(Root, "src/PetHotel.Web/Content/G02_PUBLIC_CONTENT_APPROVAL.json")); approval.PurposeCode = PurposeCode;
            foreach (var row in policyRows.Where(x => x.IsCurrentVersion)) approval.Policies.Add(new(row.EntryCode, row.VersionTag, row.ContentType, row.Category, row.TitleOrQuestion, row.ApprovedBodyOrAnswer, row.SortOrder));
        }
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:PetHotelDb"] = Runtime }).Build();
        var services = new ServiceCollection().AddLogging().AddInfrastructure(config); services.AddSingleton<IHostEnvironment>(new SupportEnvironment(Path.Combine(Root, "src/PetHotel.Web"))); services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton(new AuthFingerprint(RandomNumberGenerator.GetBytes(32), "g02-owned")); services.Replace(ServiceDescriptor.Singleton(approval)); services.Replace(ServiceDescriptor.Singleton<ISupportCommitObserver>(Fault)); services.Replace(ServiceDescriptor.Singleton<ISupportCodeGenerator>(Codes));
        services.Replace(ServiceDescriptor.Scoped<IApplicationLockManager>(sp => new SupportFixtureLocks(sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<ILogger<SqlServerApplicationLockManager>>(), Locks)));
        Provider = services.BuildServiceProvider();
        var pets = Provider.GetRequiredService<IPetProfileService>(); var actor = new PetActor(Customer.UserId!.Value, Customer.Stamp, "CUSTOMER", RunTag);
        var list = await pets.List(actor); Assert.True(list.Success); var created = await pets.Create(actor, new("Mây", "CAT", "FEMALE", 4, "Mèo nhà", true, EstimatedAgeMonths: 24, MicrochipNumber: RunTag), list.Data!.OwnerVersion); Assert.True(created.Success, created.Message); PetId = created.Data!.Id; PetCode = created.Data.PetCode;
        await Receipt("initialized");
    }
    public async Task<SupportForm> Form(SupportActor actor, string action = "CREATE", Guid root = default)
    { var result = await Service.Form(actor, action, root); Assert.Equal(200, result.Status); return result.Value!; }
    public async Task<SupportReceipt> Create(SupportActor? actor = null, string? topic = null)
    {
        actor ??= Customer; var form = await Form(actor); Track(form.Intent);
        var result = await Service.Create(actor, Input(topic), form.Intent); Assert.Equal(303, result.Status); return result.Value!;
    }
    public void Track(string intent)
    { var id = JsonSerializer.Deserialize<SupportIntent>(intent)!.OperationId; if (!Tickets.Contains(id)) Tickets.Add(id); Assert.True(Tickets.Count <= 24, "G02 fixture ticket cap"); }
    public static SupportSubmission Input(string? topic = null) => new("Nguyễn An", "0900000000", "an@mypet.invalid", "EMAIL", topic ?? "Tôi muốn hỏi phòng dành cho mèo và cách chuẩn bị khi đến.", true);
    public async Task<SupportResult<SupportReceipt>> Change(SupportActor actor, Guid id, SupportChange change)
    { var form = await Form(actor, change.Action, id); return await Service.Change(actor, id, change, form.Intent); }
    public async Task Duty(SupportActor actor, bool value)
    { Assert.Contains(actor.UserId!.Value, Users); await using var db = Db(true); await SupportWriteScope.Target(db, default); var row = await db.StaffProfiles.SingleAsync(x => x.UserId == actor.UserId); row.IsActiveDuty = value; await db.SaveChangesAsync(); }
    public async Task<string> ForeignDigest()
    {
        await using var db = Db(true); await SupportWriteScope.Target(db, default);
        var users = await db.Users.AsNoTracking().Where(x => !Users.Contains(x.Id)).OrderBy(x => x.Id).ToArrayAsync();
        var roles = await db.UserRoles.AsNoTracking().Where(x => !Users.Contains(x.UserId)).OrderBy(x => x.UserId).ThenBy(x => x.RoleId).ToArrayAsync();
        var customers = await db.CustomerProfiles.AsNoTracking().Where(x => !Users.Contains(x.UserId)).OrderBy(x => x.Id).ToArrayAsync();
        var staff = await db.StaffProfiles.AsNoTracking().Where(x => !Users.Contains(x.UserId)).OrderBy(x => x.Id).ToArrayAsync();
        var tickets = await db.SupportRequests.AsNoTracking().Where(x => !Tickets.Contains(x.Id)).OrderBy(x => x.Id).ToArrayAsync();
        var pets = await db.Pets.AsNoTracking().Where(x => x.Id != PetId).OrderBy(x => x.Id).ToArrayAsync();
        var rooms = await db.Rooms.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        var products = await db.RoomTypes.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        var rates = await db.RoomPricingTiers.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        var fees = await db.SurchargeRules.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        var media = await db.MediaAssets.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        var photos = await db.Set<PetPhoto>().AsNoTracking().OrderBy(x => x.MediaAssetId).ToArrayAsync();
        var policy = await db.PolicyFaqEntries.AsNoTracking().Where(x => !Policies.Contains(x.Id)).OrderBy(x => x.Id).ToArrayAsync();
        var consents = await db.UserConsentRecords.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { users, roles, customers, staff, tickets, pets, rooms, products, rates, fees, media, photos, policy, consents }))));
    }
    public async Task Receipt(string stage)
    {
        var path = Path.Combine(Root, ".git/g02-execution/fixture-private.json");
        var content = JsonSerializer.Serialize(new { RunTag, Began, Stage = stage, Users, Tickets, Policies, PetId, CustomerId, Emails, Password, GuestEmail, BeforeDigest = before }, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(path, content);
        await File.WriteAllTextAsync(Path.Combine(Root, ".git/g02-execution/fixture-" + RunTag + ".json"), content);
    }
    public async ValueTask DisposeAsync()
    {
        if (Provider is null) return;
        Fault.Point = null;
        await Duty(Staff, true); await Duty(OtherStaff, true);
        foreach (var id in Tickets)
        {
            await using var db = Db(); var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id); if (row is null || !SupportRules.IsG02(row) || row.Status == "CLOSED") continue;
            var result = await Change(Admin, id, new("CLOSE", ReasonCode: "SUPPORT_FOLLOWUP_COMPLETED")); Assert.Equal(303, result.Status);
        }
        var pets = Provider.GetRequiredService<IPetProfileService>(); var actor = new PetActor(Customer.UserId!.Value, Customer.Stamp, "CUSTOMER", RunTag);
        var detail = await pets.Detail(actor, PetId); if (detail.Data?.Pet.IsActive == true) Assert.True((await pets.State(actor, PetId, false, detail.Data.Pet.Version)).Success);
        await using (var db = Db(true))
        {
            await SupportWriteScope.Target(db, default);
            foreach (var row in await db.SupportRequests.Where(x => Tickets.Contains(x.Id) && x.Status != "CLOSED").ToArrayAsync()) { row.Status = "CLOSED"; row.ResolvedAtUtc ??= DateTime.UtcNow; }
            foreach (var row in await db.PolicyFaqEntries.Where(x => Policies.Contains(x.Id)).ToArrayAsync()) row.IsCurrentVersion = false;
            foreach (var row in await db.Users.Where(x => Users.Contains(x.Id)).ToArrayAsync()) { row.AccountStatus = "DEACTIVATED"; row.DeactivatedAtUtc = DateTime.UtcNow; row.UpdatedAtUtc = DateTime.UtcNow; }
            foreach (var row in await db.StaffProfiles.Where(x => Users.Contains(x.UserId)).ToArrayAsync()) row.IsActiveDuty = false;
            await db.SaveChangesAsync();
        }
        Assert.Equal(before, await ForeignDigest()); await Receipt("retired-foreign-digest-unchanged"); await Provider.DisposeAsync();
    }
}
