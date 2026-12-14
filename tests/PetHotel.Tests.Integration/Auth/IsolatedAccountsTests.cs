using System.Collections.Concurrent;
using System.Data;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Auth;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Auth;

public sealed class AuthSqlFactAttribute : FactAttribute
{
    public AuthSqlFactAttribute() { if (Environment.GetEnvironmentVariable("AUTH_D2_GO") != "verified") Skip = "Requires live OD-04 guard and verified recovery copy."; }
}
internal sealed class InMemoryEmailCaptureSink : IEmailSenderPort, IDisposable
{
    private readonly Dictionary<Guid, string> tokens = new();
    public void Capture(Guid id, string email, string token) { lock (tokens) { if (tokens.Count >= 32 && !tokens.ContainsKey(id)) throw new InvalidOperationException("Capture full"); tokens[id] = token; } }
    public string Take(Guid id) { lock (tokens) { var t = tokens[id]; tokens.Remove(id); return t; } }
    public int Count { get { lock (tokens) return tokens.Count; } }
    public void Dispose() { lock (tokens) tokens.Clear(); }
}
internal sealed class ObservedHasher : PasswordHasher<ApplicationUser>
{
    public int DummyChecks;
    public override PasswordVerificationResult VerifyHashedPassword(ApplicationUser user, string hash, string password)
    {
        if (user.Email is null) Interlocked.Increment(ref DummyChecks);
        return base.VerifyHashedPassword(user, hash, password);
    }
}
internal sealed class Ledger(string path, string email) : SaveChangesInterceptor
{
    public ConcurrentDictionary<Guid, byte> Ids { get; } = new();
    public bool BreakAudit { get; set; }
    private readonly Lock sync = new();
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData e, InterceptionResult<int> r, CancellationToken ct = default)
    {
        foreach (var entry in e.Context!.ChangeTracker.Entries<ApplicationUser>().Where(x => x.State == EntityState.Added))
        {
            if ((entry.Entity.Email != email && entry.Entity.Email != "m-" + email) || Ids.Count >= 8) throw new InvalidOperationException("Unexpected synthetic user");
            lock (sync) { if (Ids.TryAdd(entry.Entity.Id, 0)) File.AppendAllText(path, entry.Entity.Id + Environment.NewLine); }
        }
        return ValueTask.FromResult(r);
    }
    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e, int r, CancellationToken ct = default)
    {
        if (BreakAudit && e.Context!.ChangeTracker.Entries<AuditLog>().Any()) throw new DbUpdateException("Injected post-save audit fault");
        return ValueTask.FromResult(r);
    }
}
public sealed class IsolatedAccountsTests
{
    private const string Marker = "8c7ea178-7ba2-44a3-85f1-ea12adfd3231", Container = "b194699db307ed4d97b60b65da5a89404f60ba506539a7f9df5142ab7cbb1f0a";
    private const string First = "CustomerPass93", Second = "ReplacementPass72";
    [AuthSqlFact]
    public async Task CustomerLifecycleAndInterleavingsOnRealSql()
    {
        string Env(string key) => Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException("Missing guarded test configuration");
        using var exclusive = new FileStream(Path.Combine(Path.GetTempPath(), "PetHotel.AUTH001.D2.exclusive"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using (var backup = File.OpenRead(Env("AUTH_D2_BACKUP")))
            Assert.Equal(Env("AUTH_D2_BACKUP_HASH"), Convert.ToHexString(SHA256.HashData(backup)));
        var settings = new SqlIsolationSettings(Env("AUTH_D2_RUNTIME"), Env("AUTH_D2_CATALOG"), "true", Marker, Container, Marker);
        var (cs, port, _) = SqlIsolationGuard.ValidateIsolatedEndpointOffline(settings.RuntimeConnectionString, "true", Marker);
        Assert.Equal(14334, port);
        Assert.Equal("tcp:127.0.0.1,14334", new SqlConnectionStringBuilder(settings.RuntimeConnectionString).DataSource);
        var email = "auth-" + Guid.NewGuid().ToString("N") + "@example.invalid";
        var barrier = new AuthRaceBarrier();
        var ledger = new Ledger(Env("AUTH_D2_LEDGER"), email);
        var sharedTestKeys = new EphemeralDataProtectionProvider();
        var spy = new ObservedHasher();
        using var sink = new InMemoryEmailCaptureSink();
        await using var host = new AuthHost(s =>
        {
            s.Replace(ServiceDescriptor.Singleton<IDataProtectionProvider>(sharedTestKeys.CreateProtector("PetHotel")));
            s.Replace(ServiceDescriptor.Singleton<IPasswordHasher<ApplicationUser>>(spy));
            s.Replace(ServiceDescriptor.Scoped<IAccountAccess, SqlAccountAccess>());
            s.Replace(ServiceDescriptor.Singleton<IEmailSenderPort>(sink));
            s.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            s.AddDbContext<AppDbContext>(o => o.UseSqlServer(cs).AddInterceptors(SqlIsolationGuard.CreateEfCoreInterceptors(() => settings)).AddInterceptors(ledger, barrier));
            // Keep the verified SQL session for the lifetime of this request, as the baseline SqlFixture does.
            // SqlClient removes the password from its exposed connection string after the first open.
            s.Replace(ServiceDescriptor.Scoped<AppDbContext>(sp =>
            {
                var context = new AppDbContext(sp.GetRequiredService<DbContextOptions<AppDbContext>>());
                try { context.Database.OpenConnection(); return context; }
                catch { context.Dispose(); throw; }
            }));
        });
        await using var catalog = await SqlIsolationGuard.OpenVerifiedCatalogConnectionAsync(() => settings);
        async Task<object?> Query(string sql, Guid id = default)
        {
            if (!SqlIsolationGuard.HasValidLiveSessionStamp(catalog, settings, false)) throw new InvalidOperationException("Catalog guard lost");
            using var cmd = new SqlCommand(sql, catalog); cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = email.ToUpperInvariant();
            return await cmd.ExecuteScalarAsync();
        }
        async Task<T> With<T>(Func<IAccountAccess, Task<T>> work)
        { using var scope = host.Services.CreateScope(); return await work(scope.ServiceProvider.GetRequiredService<IAccountAccess>()); }
        async Task Forgot(string e) { await With(async a => { await a.Forgot(e, "::1", default); return true; }); }
        var registration = new Registration(email, "Khách kiểm thử", null, First, true, "v1.0", false, "v1.0");
        Task<string?> Register(Registration r) => With(a => a.Register(r, "::1", default));
        Task<SessionUser?> Login(string pass) => With(a => a.Login(email, pass, "::1", default));
        Task<bool> Reset(string token) => With(a => a.Reset(email, token, Second, "::1", default));
        const string snapshot = "SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT * FROM dbo.PolicyFaqEntry WHERE EntryCode IN ('PRIVACY_POLICY','MARKETING_CONSENT_TERMS') ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)),2)";
        await using (var appProbe = await SqlIsolationGuard.OpenVerifiedRuntimeConnectionAsync(() => settings))
        {
            Assert.True(SqlIsolationGuard.HasValidLiveSessionStamp(appProbe, settings));
            using var guard = new SqlCommand("""
                IF ORIGINAL_LOGIN()<>'pethotel_app' OR IS_SRVROLEMEMBER('sysadmin')<>0 OR IS_ROLEMEMBER('db_owner')<>0
                  OR HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','CONTROL')<>0 OR HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','CREATE TABLE')<>0
                  THROW 51200,'Privilege drift',1;
                IF EXISTS(SELECT 1 FROM sys.tables t CROSS APPLY sys.fn_my_permissions('dbo.'+QUOTENAME(t.name),'OBJECT') p
                  WHERE t.name IN ('PolicyFaqEntry','AspNetRoles','BootstrapState') AND p.permission_name IN ('INSERT','UPDATE','DELETE','ALTER','CONTROL'))
                  OR EXISTS(SELECT 1 FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id WHERE t.name IN ('AspNetRoles','PolicyFaqEntry','BootstrapState')
                    AND HAS_PERMS_BY_NAME('dbo.'+t.name,'OBJECT','UPDATE',c.name,'COLUMN')=1)
                  THROW 51200,'G1 writable',1;
                IF CONVERT(nvarchar(32),SERVERPROPERTY('ProductVersion'))<>'16.0.4215.2' THROW 51200,'Version changed',1;
                """, appProbe); await guard.ExecuteNonQueryAsync();
        }
        var before = await Query(snapshot);
        Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE NormalizedEmail=@email"));
        Assert.Equal(56, await Query("SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0 AND name<>'__EFMigrationsHistory'"));
        Assert.Equal(3, await Query("SELECT COUNT(*) FROM dbo.AspNetRoles WHERE NormalizedName IN ('CUSTOMER','STAFF','ADMIN')"));
        Assert.Equal(2, await Query("SELECT COUNT(*) FROM dbo.PolicyFaqEntry WHERE EntryCode IN ('PRIVACY_POLICY','MARKETING_CONSENT_TERMS') AND IsPublished=1 AND IsCurrentVersion=1 AND VersionTag='v1.0'"));
        Assert.Equal(1, await Query("SELECT COUNT(*) FROM sys.indexes WHERE name='UX_AspNetUsers_NormalizedEmail' AND has_filter=0 AND is_unique=1"));
        Assert.Equal(1, await Query("SELECT COUNT(*) FROM sys.tables WHERE name='AspNetUserLogins'"));
        Assert.Equal(1, await Query("SELECT is_nullable+0 FROM sys.columns WHERE object_id=OBJECT_ID('dbo.AspNetUsers') AND name='PasswordHash'"));
        using (var scope = host.Services.CreateScope()) Assert.False(scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.HasPendingModelChanges());
        try
        {
            Assert.NotNull(await Register(registration with { Privacy = false }));
            Assert.NotNull(await Register(registration with { PrivacyVersion = "v9.9" }));
            ledger.BreakAudit = true; await Assert.ThrowsAsync<DbUpdateException>(() => Register(registration)); ledger.BreakAudit = false;
            Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE NormalizedEmail=@email"));
            using var browser = host.Browser();
            // Capture the actual SQL-backed Razor rendering. Strip the antiforgery value before saving.
            if (Environment.GetEnvironmentVariable("AUTH_UI_CAPTURE") is { } capture)
            {
                using var view = await browser.Send(HttpMethod.Get, "/Account/Register"); Assert.Equal(HttpStatusCode.OK, view.StatusCode);
                var html = Regex.Replace(await view.Content.ReadAsStringAsync(), "(name=\u005c\u0022__RequestVerificationToken\u005c\u0022[^>]*value=\u005c\u0022)[^\u005c\u0022]*", "$1");
                File.WriteAllText(capture, html);
            }
            using (var created = await browser.Post("Register", new()
            {
                ["Email"] = email,
                ["FullName"] = registration.FullName,
                ["Password"] = First,
                ["ConfirmPassword"] = First,
                ["AcceptPrivacyPolicy"] = "true",
                ["PrivacyPolicyVersion"] = "v1.0",
                ["MarketingPolicyVersion"] = "v1.0",
                ["IsAdmin"] = "true",
                ["Role"] = "ADMIN",
                ["AccountStatus"] = "LOCKED"
            }))
                Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
            var id = (Guid)(await Query("SELECT Id FROM dbo.AspNetUsers WHERE NormalizedEmail=@email"))!;
            Assert.True(ledger.Ids.ContainsKey(id));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE Id=@id AND AccountStatus='ACTIVE' AND LockoutEnabled=1 AND PasswordHash IS NOT NULL", id));
            Assert.Equal("CUSTOMER", await Query("SELECT r.Name FROM dbo.AspNetUserRoles ur JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE ur.UserId=@id", id));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.CustomerProfile WHERE UserId=@id", id));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.UserConsentRecord WHERE UserId=@id AND ConsentType='PRIVACY_POLICY' AND IsGranted=1 AND SourceChannel='REGISTRATION_FORM' AND LEN(IpAddressHash)=64", id));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='AUTH_CUSTOMER_REGISTERED' AND LEN(IpAddressHash)=64", id));
            Assert.All(await Task.WhenAll(Register(registration), Register(registration)), x => Assert.NotNull(x));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.UserConsentRecord WHERE UserId=@id", id));
            await using var runtime = await SqlIsolationGuard.OpenVerifiedRuntimeConnectionAsync(() => settings);
            async Task RuntimeFk(string sql, Guid userId)
            {
                Assert.True(SqlIsolationGuard.HasValidLiveSessionStamp(runtime, settings));
                using var cmd = new SqlCommand(sql, runtime); cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = userId;
                await cmd.ExecuteNonQueryAsync();
            }
            await RuntimeFk("BEGIN TRY BEGIN TRAN; INSERT dbo.UserConsentRecord(Id,UserId,ConsentType,PolicyEntryCode,PolicyVersion,IsGranted,SourceChannel,ActionAtUtc) VALUES(NEWID(),@id,'PRIVACY_POLICY','PRIVACY_POLICY','v9.9',1,'REGISTRATION_FORM',SYSUTCDATETIME());ROLLBACK;THROW 51200,'FK accepted invalid version',1; END TRY BEGIN CATCH IF @@TRANCOUNT>0 ROLLBACK; IF ERROR_NUMBER()<>547 OR ERROR_MESSAGE() NOT LIKE '%FK_UserConsent_PolicyVersion%' THROW; END CATCH", id);
            var marketing = registration with { Email = "m-" + email, Marketing = true };
            var duplicates = await Task.WhenAll(Register(marketing), Register(marketing));
            Assert.Single(duplicates, x => x is null);
            Assert.Equal(2, await Query("SELECT COUNT(*) FROM dbo.UserConsentRecord cr JOIN dbo.AspNetUsers u ON u.Id=cr.UserId WHERE u.NormalizedEmail=N'M-'+@email AND IsGranted=1"));
            var stamp = (string)(await Query("SELECT SecurityStamp FROM dbo.AspNetUsers WHERE Id=@id", id))!;
            string? loginDom = null;
            async Task Generic(string e, string p)
            {
                using var anon = host.Browser();
                using var res = await anon.Post("Login", new() { ["Email"] = e, ["Password"] = p });
                Assert.Equal(HttpStatusCode.OK, res.StatusCode); Assert.Empty(Browser.AuthHeaders(res));
                var html = WebUtility.HtmlDecode(await res.Content.ReadAsStringAsync());
                Assert.Contains("Email hoặc mật khẩu không chính xác.", html);
                string dom = Regex.Replace(html, "(name=\"__RequestVerificationToken\"[^>]*value=\")[^\"]*", "$1").Replace(e, "<email>");
                if (loginDom is null) loginDom = dom; else Assert.True(loginDom == dom, "Generic login DOM varied");
            }
            var dummyBefore = spy.DummyChecks; await Generic("missing-" + email, First); Assert.Equal(dummyBefore + 1, spy.DummyChecks); await Generic(email, "WrongPassword7");
            Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Login("WrongPassword7"))), x => Assert.Null(x));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE Id=@id AND AccessFailedCount=0 AND DATEDIFF(minute,SYSUTCDATETIME(),LockoutEnd) BETWEEN 14 AND 15", id));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='AUTH_LOGIN_LOCKED_OUT'", id));
            var until = await Query("SELECT LockoutEnd FROM dbo.AspNetUsers WHERE Id=@id", id);
            dummyBefore = spy.DummyChecks; await Generic(email, First); Assert.Equal(dummyBefore + 1, spy.DummyChecks); Assert.Equal(until, await Query("SELECT LockoutEnd FROM dbo.AspNetUsers WHERE Id=@id", id));
            await Forgot(email); var lockedToken = sink.Take(id); Assert.True(lockedToken.Length > 0);
            async Task<string> ForgotResponse(string addr)
            {
                using var anon = host.Browser(); using var reply = await anon.Post("ForgotPassword", new() { ["Email"] = addr });
                Assert.Equal(HttpStatusCode.OK, reply.StatusCode); Assert.Empty(Browser.AuthHeaders(reply));
                return WebUtility.HtmlDecode(await reply.Content.ReadAsStringAsync());
            }
            var received = await ForgotResponse("missing-" + email);
            Assert.Contains("Yêu cầu đặt lại mật khẩu đã được tiếp nhận.", received);
            Assert.True(received == await ForgotResponse(email)); sink.Take(id);
            foreach (var status in new[] { "LOCKED", "DEACTIVATED" })
            {
                await Query($"UPDATE dbo.AspNetUsers SET AccountStatus='{status}',DeactivatedAtUtc=SYSUTCDATETIME(),LockoutEnd=NULL WHERE Id=@id", id);
                var failures = (int)(await Query("SELECT AccessFailedCount FROM dbo.AspNetUsers WHERE Id=@id", id))!;
                await Generic(email, First); await Generic(email, "WrongPassword7"); Assert.True(received == await ForgotResponse(email)); Assert.False(await Reset(lockedToken));
                Assert.Equal(failures + 1, await Query("SELECT AccessFailedCount FROM dbo.AspNetUsers WHERE Id=@id", id)); Assert.Equal(0, sink.Count);
            }
            Assert.Equal(2, await Query("SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='AUTH_LOGIN_BLOCKED_STATUS'", id));
            await Query("UPDATE dbo.AspNetUsers SET AccountStatus='ACTIVE',DeactivatedAtUtc=NULL WHERE Id=@id", id);
            using (var login = await browser.Post("Login", new() { ["Email"] = email, ["Password"] = First })) Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
            Assert.True(browser.AuthCookie != null);
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE Id=@id AND LastLoginAtUtc IS NOT NULL AND LockoutEnd IS NULL AND AccessFailedCount=0", id));
            await using (var fresh = host.WithWebHostBuilder(_ => { }))
            using (var b = new Browser(fresh.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false })))
            using (var reply = await b.Post("ForgotPassword", new() { ["Email"] = email }))
            { Assert.True(received == WebUtility.HtmlDecode(await reply.Content.ReadAsStringAsync())); sink.Take(id); }
            await Forgot("missing-" + email); Assert.Equal(0, sink.Count);
            await Forgot(email); var token = sink.Take(id);
            Assert.True(stamp == (string?)await Query("SELECT SecurityStamp FROM dbo.AspNetUsers WHERE Id=@id", id));
            Assert.Equal(4, await Query("SELECT COUNT(*) FROM dbo.EmailDispatchLog WHERE RecipientUserId=@id AND ProviderName='FALLBACK_LOG_ONLY' AND TemplateCode='AUTH_PASSWORD_RESET'", id));
            using (var valid = await browser.Send(HttpMethod.Get, "/test-auth/protected")) { Assert.Equal(HttpStatusCode.OK, valid.StatusCode); Assert.Empty(Browser.AuthHeaders(valid)); }
            string Backdated(int minutes, string purpose, Guid user, string app)
            {
                var provider = host.Services.GetRequiredService<IDataProtectionProvider>();
                var appScope = app == "PetHotel" ? provider : sharedTestKeys.CreateProtector(app);
                var dp = appScope.CreateProtector(host.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value.Name);
                using var ms = new MemoryStream(); using (var bw = new BinaryWriter(ms, new UTF8Encoding(false, true), true)) { bw.Write(DateTime.UtcNow.AddMinutes(-minutes).Ticks); bw.Write(user.ToString()); bw.Write(purpose); bw.Write(stamp); }
                return Convert.ToBase64String(dp.Protect(ms.ToArray()));
            }
            const string signature = "SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT PasswordHash,SecurityStamp,ConcurrencyStamp,AccountStatus,LockoutEnd,DeactivatedAtUtc FROM dbo.AspNetUsers WHERE Id=@id FOR JSON PATH,INCLUDE_NULL_VALUES)),2)";
            var unchanged = await Query(signature, id);
            foreach (var invalid in new[] { Backdated(31, "ResetPassword", id, "PetHotel"), Backdated(1, "Wrong", id, "PetHotel"), Backdated(1, "ResetPassword", Guid.NewGuid(), "PetHotel"), Backdated(1, "ResetPassword", id, "Other"), "invalid" }) Assert.False(await Reset(invalid));
            Assert.Equal(unchanged, await Query(signature, id));
            ledger.BreakAudit = true; await Assert.ThrowsAsync<DbUpdateException>(() => Reset(token)); ledger.BreakAudit = false;
            Assert.True(stamp == (string?)await Query("SELECT SecurityStamp FROM dbo.AspNetUsers WHERE Id=@id", id));
            var changed = Convert.FromBase64String(token); changed[^1] ^= 1; Assert.False(await Reset(Convert.ToBase64String(changed)));
            var t29 = Backdated(29, "ResetPassword", id, "PetHotel"); var race = await Task.WhenAll(Reset(t29), Reset(t29));
            Assert.Single(race, x => x); Assert.False(await Reset(token)); Assert.False(await Reset(lockedToken));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='AUTH_PASSWORD_RESET_COMPLETED'", id));
            using (var invalidated = await browser.Send(HttpMethod.Get, "/")) Assert.Null(browser.AuthCookie);
            Assert.Null(await Login(First)); Assert.NotNull(await Login(Second));
            foreach (var resetFirst in new[] { false, true })
            {
                await Forgot(email); var once = sink.Take(id);
                var old = resetFirst ? First : Second;
                var replacement = resetFirst ? Second : First;
                Task<bool> Change() => With(a => a.Reset(email, once, replacement, "::1", default));
                async Task<bool> Enter() => (await Login(old)) != null;
                barrier.Arm();
                try
                {
                    var first = resetFirst ? Change() : Enter();
                    await barrier.Held.Task.WaitAsync(TimeSpan.FromSeconds(20));
                    var other = resetFirst ? Enter() : Change();
                    await barrier.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(20));
                    barrier.Release.TrySetResult();
                    Assert.True(await first); Assert.Equal(!resetFirst, await other);
                }
                finally { barrier.Release.TrySetResult(); barrier.Active = false; }
            }
            await Forgot(email);
            using (var resetPage = await browser.Post("ResetPassword", new()
            {
                ["Email"] = email,
                ["Token"] = sink.Take(id),
                ["Password"] = First,
                ["ConfirmPassword"] = First
            }))
                Assert.Equal(HttpStatusCode.Redirect, resetPage.StatusCode);
            using (var signIn = await browser.Post("Login", new() { ["Email"] = email, ["Password"] = First }))
                Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
            var logoutToken = await browser.Csrf("/");
            using (var signOut = await browser.Send(HttpMethod.Post, "/Account/Logout", new() { ["__RequestVerificationToken"] = logoutToken }))
                Assert.Equal(HttpStatusCode.Redirect, signOut.StatusCode);
            Assert.Null(browser.AuthCookie);
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='AUTH_LOGOUT'", id));
        }
        finally
        {
            ledger.BreakAudit = false;
            foreach (var id in ledger.Ids.Keys)
            {
                // Keys originate in the pre-save session ledger. Snapshot child PKs before removing anything.
                await Query("""
                    SET XACT_ABORT ON;
                    BEGIN TRAN;
                    IF EXISTS(SELECT 1 FROM dbo.AspNetUsers WHERE Id=@id AND NormalizedEmail NOT IN (@email,N'M-'+@email)) THROW 51200,'Ledger ownership mismatch',1;
                    DECLARE @a TABLE(Id bigint PRIMARY KEY); DECLARE @c TABLE(Id uniqueidentifier PRIMARY KEY);
                    DECLARE @e TABLE(Id uniqueidentifier PRIMARY KEY); DECLARE @p TABLE(Id uniqueidentifier PRIMARY KEY);
                    DECLARE @r TABLE(RoleId uniqueidentifier PRIMARY KEY);
                    INSERT @a SELECT Id FROM dbo.AuditLog WHERE ActorUserId=@id;
                    INSERT @c SELECT Id FROM dbo.UserConsentRecord WHERE UserId=@id;
                    INSERT @e SELECT Id FROM dbo.EmailDispatchLog WHERE RecipientUserId=@id;
                    INSERT @p SELECT Id FROM dbo.CustomerProfile WHERE UserId=@id;
                    INSERT @r SELECT RoleId FROM dbo.AspNetUserRoles WHERE UserId=@id;
                    IF (SELECT COUNT(*) FROM @a)+(SELECT COUNT(*) FROM @e)+(SELECT COUNT(*) FROM @c)>100 THROW 51200,'Footprint exceeded',1;
                    DELETE dbo.AuditLog WHERE ActorUserId=@id AND Id IN(SELECT Id FROM @a);
                    IF @@ROWCOUNT<>(SELECT COUNT(*) FROM @a) THROW 51200,'Audit cleanup mismatch',1;
                    DELETE dbo.UserConsentRecord WHERE UserId=@id AND Id IN(SELECT Id FROM @c);
                    IF @@ROWCOUNT<>(SELECT COUNT(*) FROM @c) THROW 51200,'Consent cleanup mismatch',1;
                    DELETE dbo.EmailDispatchLog WHERE RecipientUserId=@id AND Id IN(SELECT Id FROM @e);
                    IF @@ROWCOUNT<>(SELECT COUNT(*) FROM @e) THROW 51200,'Dispatch cleanup mismatch',1;
                    DELETE dbo.CustomerProfile WHERE UserId=@id AND Id IN(SELECT Id FROM @p);
                    IF @@ROWCOUNT<>(SELECT COUNT(*) FROM @p) THROW 51200,'Profile cleanup mismatch',1;
                    DELETE dbo.AspNetUserRoles WHERE UserId=@id AND RoleId IN(SELECT RoleId FROM @r);
                    IF @@ROWCOUNT<>(SELECT COUNT(*) FROM @r) THROW 51200,'Role cleanup mismatch',1;
                    DELETE dbo.AspNetUsers WHERE Id=@id AND NormalizedEmail IN (@email,N'M-'+@email);
                    COMMIT;
                    """, id);
            }
            Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE NormalizedEmail=@email"));
            Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE NormalizedEmail=N'M-'+@email"));
            Assert.Equal(before, await Query(snapshot));
        }
    }
}
