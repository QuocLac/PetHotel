using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Pets;

public sealed class PetSqlFactAttribute : FactAttribute
{
    public PetSqlFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("PET001_SQL_RUNTIME_GO") != "enabled")
            Skip = "BLOCKED/NOT_RUN until current S1-S4, recovery and PET-owned fixture ledger are independently verified; no inherited AUTH/ADM/D2 authorization.";
    }
}
[CollectionDefinition("PET001 isolated runtime", DisableParallelization = true)]
public sealed class PetSqlCollection;

// External runtime receipt is evidence input, never a Governance approval or substitute for the signed GO.
// No test creates accounts, grants, tables, migrations or work-link fixtures.
internal sealed record PetSqlReceipt(string GovernanceSha, string DatabaseMarker, string DockerSession, string ContainerId,
    string BackupPath, string BackupSha256, string RestoreLogPath, string RestoreLogSha256, DateTimeOffset RestoredAtUtc,
    string FixtureLedgerPath, string FixtureLedgerSha256, string FixtureAuthorityReference, Guid CustomerUserId, Guid OtherCustomerUserId,
    Guid AdminUserId, Guid StaffUserId, Guid[] OwnedLivePetIds, Guid? AssignedSupportId, Guid? AssignedSupportPetId);
internal sealed class PetSqlFixture : IAsyncDisposable
{
    public const string Governance = "68d32593c4b8f0c456764a9c9b55661c600908a9";
    public ServiceProvider Provider { get; private set; } = null!;
    public PetSqlReceipt Receipt { get; private set; } = null!;
    public PetActor Customer { get; private set; } = null!;
    public PetActor Other { get; private set; } = null!;
    public PetActor Admin { get; private set; } = null!;
    public PetActor Staff { get; private set; } = null!;
    public Guid CustomerId { get; private set; }
    public Guid OtherId { get; private set; }
    public SwitchObserver Observer { get; } = new();
    public ControlledCodes Codes { get; } = new();
    public string RunTag { get; } = "PET001-" + Guid.NewGuid().ToString("N")[..12];
    private readonly SqlFixture _guarded = new();
    public IPetProfileService Pets => Provider.GetRequiredService<IPetProfileService>();
    public IEmergencyContactService Contacts => Provider.GetRequiredService<IEmergencyContactService>();
    public IPetSupportService Support => Provider.GetRequiredService<IPetSupportService>();
    private string _ledgerPath = null!;

    public async Task Initialize()
    {
        if (Environment.GetEnvironmentVariable("PET001_SQL_RUNTIME_GO") != "enabled") throw new InvalidOperationException("Explicit PET runtime opt-in required.");
        var settings = SqlIsolationSettings.FromEnvironment();
        var canonical = ValidateCloneEndpoint(settings);
        var path = Environment.GetEnvironmentVariable("PET001_SQL_RECEIPT") ?? throw new InvalidOperationException("Current S2/S3 evidence receipt missing; stop before DML.");
        Receipt = JsonSerializer.Deserialize<PetSqlReceipt>(await File.ReadAllTextAsync(path)) ?? throw new InvalidOperationException("Invalid PET SQL receipt.");
        if (Receipt.GovernanceSha != Governance || Receipt.DatabaseMarker != settings.ExpectedMarkerId || Receipt.DockerSession != settings.ExpectedDockerSession
            || Receipt.ContainerId != settings.ExpectedContainerId || string.IsNullOrWhiteSpace(Receipt.FixtureAuthorityReference)
            || Receipt.RestoredAtUtc > DateTimeOffset.UtcNow || DateTimeOffset.UtcNow - Receipt.RestoredAtUtc > TimeSpan.FromHours(24))
            throw new InvalidOperationException("S1/S2/S3 current identity/recovery/fixture authorization evidence mismatch; stop before DML.");
        await MatchHash(Receipt.BackupPath, Receipt.BackupSha256);
        await MatchHash(Receipt.RestoreLogPath, Receipt.RestoreLogSha256);
        await MatchHash(Receipt.FixtureLedgerPath, Receipt.FixtureLedgerSha256);
        // Prove all four actors and every special work-link/live pet are explicitly listed in an independently supplied, hashed ledger.
        var ledger = await File.ReadAllTextAsync(Receipt.FixtureLedgerPath);
        foreach (var id in new[] { Receipt.CustomerUserId, Receipt.OtherCustomerUserId, Receipt.AdminUserId, Receipt.StaffUserId }.Concat(Receipt.OwnedLivePetIds))
            if (id == Guid.Empty || !ledger.Contains(id.ToString("D"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unowned fixture identity; no DML.");
        if (!ledger.Contains(Receipt.FixtureAuthorityReference, StringComparison.Ordinal))
            throw new InvalidOperationException("The fixture ledger must reference actual separately approved setup authority; no inherited maintenance identity.");
        await using var db = await _guarded.CreateAppDbContextAsync();
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        if (!migrations.SequenceEqual(new[] { "20261027115638_InitialBootstrap", "20261031050445_GlobalSchemaBaselineV1_1", "20261105143630_AddUserAvatar" }) || db.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Accepted schema/migration mismatch; PET cannot migrate or repair it.");
        if (await db.BootstrapStates.CountAsync(x => x.Id == 1 && x.Version == "OPS-01") != 1)
            throw new InvalidOperationException("Bootstrap identity mismatch.");
        var conn = (SqlConnection)db.Database.GetDbConnection();
        using (var rights = conn.CreateCommand())
        {
            rights.CommandText = """
              SELECT CASE WHEN ORIGINAL_LOGIN()=N'pethotel_app' AND USER_NAME()=N'pethotel_app'
                AND HAS_PERMS_BY_NAME(N'dbo.Pet',N'OBJECT',N'INSERT')=1 AND HAS_PERMS_BY_NAME(N'dbo.Pet',N'OBJECT',N'UPDATE')=1
                AND HAS_PERMS_BY_NAME(N'dbo.EmergencyContact',N'OBJECT',N'INSERT')=1 AND HAS_PERMS_BY_NAME(N'dbo.EmergencyContact',N'OBJECT',N'UPDATE')=1
                AND HAS_PERMS_BY_NAME(N'dbo.CustomerProfile',N'OBJECT',N'UPDATE')=1 AND HAS_PERMS_BY_NAME(N'dbo.AuditLog',N'OBJECT',N'INSERT')=1
                AND HAS_PERMS_BY_NAME(N'dbo.Pet',N'OBJECT',N'DELETE')=0 AND HAS_PERMS_BY_NAME(N'dbo.EmergencyContact',N'OBJECT',N'DELETE')=0
                AND HAS_PERMS_BY_NAME(N'dbo.AuditLog',N'OBJECT',N'UPDATE')=0 AND HAS_PERMS_BY_NAME(N'dbo.AuditLog',N'OBJECT',N'DELETE')=0
                AND HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'ALTER')=0 AND IS_SRVROLEMEMBER(N'sysadmin')=0 THEN 1 ELSE 0 END
              """;
            if (Convert.ToInt32(await rights.ExecuteScalarAsync()) != 1) throw new InvalidOperationException("S3 effective runtime rights mismatch; no permission changes are authorized.");
        }
        Customer = await Actor(db, Receipt.CustomerUserId, "CUSTOMER"); Other = await Actor(db, Receipt.OtherCustomerUserId, "CUSTOMER");
        Admin = await Actor(db, Receipt.AdminUserId, "ADMIN"); Staff = await Actor(db, Receipt.StaffUserId, "STAFF");
        CustomerId = await db.CustomerProfiles.Where(c => c.UserId == Customer.UserId).Select(c => c.Id).SingleAsync();
        OtherId = await db.CustomerProfiles.Where(c => c.UserId == Other.UserId).Select(c => c.Id).SingleAsync();
        if (CustomerId == OtherId) throw new InvalidOperationException("Fixture owners must be distinct.");
        var services = new ServiceCollection(); services.AddLogging();
        services.AddSingleton<TimeProvider>(TimeProvider.System); services.AddSingleton<IPetCodeGenerator>(Codes); services.AddSingleton<IPetCommitObserver>(Observer);
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(canonical, sql => sql.CommandTimeout(15))
            .AddInterceptors(SqlIsolationGuard.CreateEfCoreInterceptors(SqlIsolationSettings.FromEnvironment)));
        services.AddScoped<SqlPetService>();
        services.AddScoped<IPetProfileService>(s => s.GetRequiredService<SqlPetService>());
        services.AddScoped<IEmergencyContactService>(s => s.GetRequiredService<SqlPetService>());
        services.AddScoped<IPetSupportService>(s => s.GetRequiredService<SqlPetService>());
        Provider = services.BuildServiceProvider();
        _ledgerPath = Path.GetFullPath(Environment.GetEnvironmentVariable("PET001_SQL_RUN_LEDGER") ?? throw new InvalidOperationException("External runtime fixture ledger path required."));
        var taskRoot = Path.GetFullPath(@"D:\PetHotel\Dev\PET001-20261106") + Path.DirectorySeparatorChar;
        if (!_ledgerPath.StartsWith(taskRoot, StringComparison.OrdinalIgnoreCase)
            || string.Equals(_ledgerPath, Path.GetFullPath(Receipt.FixtureLedgerPath), StringComparison.OrdinalIgnoreCase)
            || string.Equals(_ledgerPath, Path.GetFullPath(Receipt.BackupPath), StringComparison.OrdinalIgnoreCase)
            || string.Equals(_ledgerPath, Path.GetFullPath(Receipt.RestoreLogPath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Run ledger must remain in the external PET task root and cannot modify recovery/authority evidence.");
        var sourceSha = Environment.GetEnvironmentVariable("PET001_SOURCE_SHA") ?? "";
        if (sourceSha.Length != 40 || sourceSha.Any(c => !Uri.IsHexDigit(c))) throw new InvalidOperationException("Actual tested source SHA is required before DML.");
        Directory.CreateDirectory(Path.GetDirectoryName(_ledgerPath)!);
        await File.AppendAllTextAsync(_ledgerPath, $"{DateTimeOffset.UtcNow:O}|PREFLIGHT_PASS|{RunTag}|{sourceSha}|{Receipt.DatabaseMarker}|{Receipt.ContainerId}{Environment.NewLine}");
    }
    public static string ValidateCloneEndpoint(SqlIsolationSettings settings)
    {
        var (canonical, port, _) = SqlIsolationGuard.ValidateIsolatedEndpointOffline(settings.RuntimeConnectionString, settings.AllowOptInFlag, settings.ExpectedMarkerId);
        if (port != 14335) throw new InvalidOperationException("PET SQL writes may use the approved clone port 14335 only, never isolated source 14334.");
        return canonical;
    }
    private async Task<PetActor> Actor(AppDbContext db, Guid id, string role)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == id && u.AccountStatus == "ACTIVE");
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == id select r.NormalizedName).ToListAsync();
        if (roles.Count != 1 || roles[0] != role || user.LockoutEnd > DateTimeOffset.UtcNow || string.IsNullOrEmpty(user.SecurityStamp))
            throw new InvalidOperationException("Fixture actor identity or role mismatch.");
        return new(id, user.SecurityStamp, role, RunTag, role == "CUSTOMER" ? null : "PET001 isolated synthetic support test");
    }
    private static async Task MatchHash(string path, string expected)
    {
        if (!File.Exists(path) || expected.Length != 64) throw new InvalidOperationException("S2 recovery/ledger artifact missing.");
        await using var file = File.OpenRead(path);
        if (!string.Equals(Convert.ToHexString(await SHA256.HashDataAsync(file)), expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("S2 recovery/ledger artifact hash mismatch.");
    }
    public Task<AppDbContext> Fresh() => _guarded.CreateAppDbContextAsync();
    public async Task<PetData> NewPet(PetActor? actor = null, Guid? contact = null)
    {
        actor ??= Customer;
        var list = await Contacts.ListContacts(actor);
        Assert.Equal(200, list.Status);
        var result = await Pets.Create(actor, new(RunTag, "DOG", "UNKNOWN", 5.25m, PreferredContactId: contact), list.Data!.Version);
        Assert.Equal(200, result.Status);
        await File.AppendAllTextAsync(_ledgerPath, $"{DateTimeOffset.UtcNow:O}|PET_CREATED|{RunTag}|{result.Data!.Id:D}|{result.Data.OwnerId:D}{Environment.NewLine}");
        return result.Data;
    }
    public async Task<ContactData> NewContact(PetActor? actor = null)
    {
        actor ??= Customer; var list = await Contacts.ListContacts(actor); Assert.Equal(200, list.Status);
        var before = list.Data!.Items.Select(c => c.Id).ToHashSet();
        var result = await Contacts.CreateContact(actor, new(RunTag, "Synthetic", "0900000001"), list.Data.Version);
        Assert.Equal(200, result.Status); var contact = Assert.Single(result.Data!.Items, c => !before.Contains(c.Id));
        await File.AppendAllTextAsync(_ledgerPath, $"{DateTimeOffset.UtcNow:O}|CONTACT_CREATED|{RunTag}|{contact.Id:D}|{result.Data.OwnerId:D}{Environment.NewLine}");
        return contact;
    }
    public async ValueTask DisposeAsync()
    {
        // Runtime DELETE/restore is prohibited. Session-owned retained rows are recorded for authorized disposable-clone recovery.
        if (Provider is not null) await Provider.DisposeAsync();
    }
    public sealed class SwitchObserver : IPetCommitObserver
    {
        public bool FailAfterFlush { get; set; }
        public Func<Task>? AfterFlushHook { get; set; }
        public Task AfterFlush(CancellationToken ct) => FailAfterFlush ? throw new IOException("PET001 controlled failure after flushed SQL before commit.") : AfterFlushHook?.Invoke() ?? Task.CompletedTask;
    }
    public sealed class ControlledCodes : IPetCodeGenerator
    {
        public Queue<string> NextCodes { get; } = new();
        public int Calls { get; private set; }
        public string Next() { Calls++; return NextCodes.Count > 0 ? NextCodes.Dequeue() : new PetCodeGenerator().Next(); }
    }
}
