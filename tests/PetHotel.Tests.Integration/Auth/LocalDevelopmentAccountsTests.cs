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

public sealed class VerifiedDevelopmentFactAttribute : FactAttribute
{
    public VerifiedDevelopmentFactAttribute() { if (Environment.GetEnvironmentVariable("AUTH_LOCAL_GO") != "verified") Skip = "Requires the explicitly authorized local Development GUID and successful backup/restore drill."; }
}
[Collection("Authorized R3 SQL clone")]
public sealed class LocalDevelopmentAccountsTests
{
    private const string First = "CustomerPass93", Second = "ReplacementPass72";
    [VerifiedDevelopmentFact]
    public async Task CustomerLifecycleAndInterleavingsOnRealSql()
    {
        string Env(string key) => Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException("Missing local Development guard");
        using var exclusive = new FileStream(Path.Combine(Path.GetTempPath(), "PetHotel.AUTH001.LocalDevelopment.exclusive"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using (var proof = File.OpenRead(Env("AUTH_LOCAL_RECOVERY_PROOF")))
            Assert.Equal(Env("AUTH_LOCAL_RECOVERY_HASH"), Convert.ToHexString(SHA256.HashData(proof)));
        var r3Clone = Environment.GetEnvironmentVariable("AUTH_R3_LIFECYCLE_CLONE") == "approved";
        var targetDb = r3Clone ? "PetHotel_AUTH001_R3_Fixtures" : "PetHotel";
        var targetGuid = r3Clone ? Guid.Parse(Env("AUTH_R3_FIXTURE_GUID")) : Guid.Parse("53a98005-ef14-4f87-b41d-4aab688ae9d7");
        var restoreTarget = r3Clone ? targetDb : "PetHotel_AUTH001_RestoreDrill";
        var cs = $"Server=.;Database={targetDb};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5";
        async Task<SqlConnection> OpenVerifiedLocal()
        {
            var connection = new SqlConnection(cs);
            try
            {
                await connection.OpenAsync();
                using var guard = new SqlCommand("""
                    IF CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))<>N'LAPTOP-OP60JBSA' OR DB_NAME()<>@targetDb THROW 51300,'Wrong local target',1;
                    IF NOT EXISTS(SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid=@targetGuid) THROW 51300,'GUID mismatch',1;
                    IF NOT EXISTS(SELECT 1 FROM msdb.dbo.restorehistory WHERE destination_database_name=@restoreTarget AND restore_date>=CONVERT(date,'20261102',112)) THROW 51300,'Missing approved restore drill',1;
                    IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId='20261031050445_GlobalSchemaBaselineV1_1') THROW 51300,'Missing baseline',1;
                    """, connection);
                guard.Parameters.Add("@targetDb", SqlDbType.NVarChar, 128).Value = targetDb;
                guard.Parameters.Add("@targetGuid", SqlDbType.UniqueIdentifier).Value = targetGuid;
                guard.Parameters.Add("@restoreTarget", SqlDbType.NVarChar, 128).Value = restoreTarget;
                await guard.ExecuteNonQueryAsync();
                return connection;
            }
            catch { await connection.DisposeAsync(); throw; }
        }
        int baselineUserCount;
        await using (var preflight = await OpenVerifiedLocal())
        {
            using var footprint = new SqlCommand("SELECT COUNT(*) FROM dbo.AspNetUsers", preflight);
            baselineUserCount = Convert.ToInt32(await footprint.ExecuteScalarAsync());
            Assert.InRange(baselineUserCount, 0, 190);
        }
        var email = "auth-" + Guid.NewGuid().ToString("N") + "@example.invalid";
        var barrier = new AuthRaceBarrier();
        var ledger = new Ledger(Env("AUTH_LOCAL_LEDGER"), email);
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
            s.AddDbContext<AppDbContext>(o => o.UseSqlServer(cs).AddInterceptors(ledger, barrier));
            // Keep the verified SQL session for the lifetime of this request, as the baseline SqlFixture does.
            // SqlClient removes the password from its exposed connection string after the first open.
            s.Replace(ServiceDescriptor.Scoped<AppDbContext>(sp =>
            {
                var context = new AppDbContext(sp.GetRequiredService<DbContextOptions<AppDbContext>>());
                try { context.Database.OpenConnection(); return context; }
                catch { context.Dispose(); throw; }
            }));
        });
        await using var catalog = await OpenVerifiedLocal();
        async Task<object?> Query(string sql, Guid id = default)
        {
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
            await using var runtime = await OpenVerifiedLocal();
            async Task RuntimeFk(string sql, Guid userId)
            {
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
            Assert.Equal(baselineUserCount, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers"));
        }
    }
}
