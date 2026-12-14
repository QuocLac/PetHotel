using System.Data;
using System.Security.Cryptography;
using System.IO.Pipes;
using System.Net;
using System.Text.Json;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Auth;

namespace PetHotel.Tests.Integration.Auth;

public sealed class PolicyFixtureFactAttribute : FactAttribute
{
    public PolicyFixtureFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("AUTH_R3_FIXTURE_GO") != "approved")
            Skip = "Requires Human-approved R3 disposable clone, exact live GUID and fresh restored backup.";
    }
}

[CollectionDefinition("Authorized R3 SQL clone", DisableParallelization = true)]
public sealed class AuthorizedR3CloneCollection { }

internal sealed class CloneConnectionFault : DbConnectionInterceptor
{
    public bool Enabled { get; set; }
    public int Rejected { get; private set; }
    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
        InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (Enabled) { Rejected++; throw new TimeoutException("Controlled authorized-clone connection fault"); }
        return ValueTask.FromResult(result);
    }
}

[Collection("Authorized R3 SQL clone")]
public sealed class PolicyFreshnessFixtureTests
{
    [PolicyFixtureFact]
    public async Task CurrentStaleUnpublishedAndRollbackAreEnforcedOnAuthorizedClone()
    {
        using var exclusive = new FileStream(Path.Combine(Path.GetTempPath(), "PetHotel.AUTH001.LocalDevelopment.exclusive"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        const string cs = "Server=.;Database=PetHotel_AUTH001_R3_Fixtures;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5";
        var expectedGuid = Guid.Parse(Environment.GetEnvironmentVariable("AUTH_R3_FIXTURE_GUID") ?? throw new InvalidOperationException("Clone GUID missing"));
        var ledgerPath = Environment.GetEnvironmentVariable("AUTH_R3_FIXTURE_LEDGER") ?? throw new InvalidOperationException("Ledger missing");
        Assert.True(Path.IsPathFullyQualified(ledgerPath));
        await using var connection = new SqlConnection(cs); await connection.OpenAsync();
        using (var guard = new SqlCommand("""
            IF DB_NAME()<>'PetHotel_AUTH001_R3_Fixtures' OR CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))<>N'LAPTOP-OP60JBSA'
              OR NOT EXISTS(SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid=@guid)
              OR EXISTS(SELECT 1 FROM dbo.AspNetUsers) OR (SELECT COUNT(*) FROM dbo.PolicyFaqEntry)<>2
              OR NOT EXISTS(SELECT 1 FROM msdb.dbo.restorehistory WHERE destination_database_name=DB_NAME() AND restore_date>=CONVERT(date,'20261102',112))
              THROW 51500,'Fixture isolation/restore guard failed',1;
            """, connection))
        { guard.Parameters.Add("@guid", SqlDbType.UniqueIdentifier).Value = expectedGuid; await guard.ExecuteNonQueryAsync(); }
        var email = "r3-policy-" + Guid.NewGuid().ToString("N") + "@example.invalid";
        var ledger = new Ledger(ledgerPath, email);
        var fixtureIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) + "aA1";
        var fault = new CloneConnectionFault();
        await using var host = new AuthHost(s =>
        {
            s.Replace(ServiceDescriptor.Scoped<IAccountAccess, SqlAccountAccess>());
            s.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            s.AddDbContext<AppDbContext>(o => o.UseSqlServer(cs).AddInterceptors(ledger, fault));
        });
        var pipeName = Environment.GetEnvironmentVariable("AUTH_R3_BROWSER_PIPE");
        if (pipeName is not null)
        {
            Assert.True(pipeName.StartsWith("pethotel-auth001-r3-", StringComparison.Ordinal) && pipeName.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'));
            host.UseKestrel(0); host.StartServer();
        }
        async Task<object?> Query(string sql, Guid id = default)
        {
            using var cmd = new SqlCommand(sql, connection);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = email.ToUpperInvariant();
            return await cmd.ExecuteScalarAsync();
        }
        const string snapshot = "SELECT CONVERT(varchar(64),HASHBYTES('SHA2_256',(SELECT * FROM dbo.PolicyFaqEntry ORDER BY Id FOR JSON PATH,INCLUDE_NULL_VALUES)),2)";
        var originalClone = await Query(snapshot);
        var originalLive = await Query(snapshot.Replace("dbo.PolicyFaqEntry", "PetHotel.dbo.PolicyFaqEntry"));
        var originals = new List<PolicyFaqEntry>();
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            originals = await db.Set<PolicyFaqEntry>().AsNoTracking().OrderBy(x => x.EntryCode).ToListAsync();
        }
        Assert.All(originals, p => Assert.True(p.VersionTag == "v1.0" && p.IsCurrentVersion && p.IsPublished));
        try
        {
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await using var tx = await db.Database.BeginTransactionAsync();
                await db.Set<PolicyFaqEntry>().ExecuteUpdateAsync(u => u.SetProperty(p => p.IsCurrentVersion, false));
                foreach (var item in originals.Select((p, i) => (p, i))) db.Add(new PolicyFaqEntry
                {
                    Id = fixtureIds[item.i], EntryCode = item.p.EntryCode, ContentType = item.p.ContentType,
                    Category = item.p.Category, TitleOrQuestion = "R3 synthetic version fixture", ApprovedBodyOrAnswer = item.p.ApprovedBodyOrAnswer,
                    VersionTag = "v1.1", IsCurrentVersion = true, IsPublished = true,
                    SortOrder = item.p.SortOrder, ApprovedAtUtc = item.p.ApprovedAtUtc, UpdatedAtUtc = item.p.UpdatedAtUtc
                });
                await db.SaveChangesAsync(); await tx.CommitAsync();
            }
            async Task<string?> Register(string privacy, bool marketing = false, string marketingVersion = "v1.1")
            {
                using var scope = host.Services.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<IAccountAccess>().Register(
                    new(email, "R3 policy fixture", null, password, true, privacy, marketing, marketingVersion), "::1", default);
            }
            async Task AssertNoFootprint()
            {
                Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers"));
                Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.UserConsentRecord"));
                Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.AuditLog"));
                Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.CustomerProfile"));
            }
            Assert.NotNull(await Register("v1.0")); await AssertNoFootprint();
            Assert.NotNull(await Register("v9.9")); await AssertNoFootprint();
            Assert.NotNull(await Register("v1.1", true, "v1.0")); await AssertNoFootprint();
            Assert.NotNull(await Register("v1.1", true, "v9.9")); await AssertNoFootprint();
            var privacyId = fixtureIds[originals.FindIndex(p => p.EntryCode == "PRIVACY_POLICY")];
            var marketingId = fixtureIds[originals.FindIndex(p => p.EntryCode == "MARKETING_CONSENT_TERMS")];
            await Query("UPDATE dbo.PolicyFaqEntry SET IsPublished=0,IsCurrentVersion=0 WHERE Id=@id", privacyId);
            Assert.NotNull(await Register("v1.1")); await AssertNoFootprint();
            await Query("UPDATE dbo.PolicyFaqEntry SET IsPublished=1,IsCurrentVersion=1 WHERE Id=@id", privacyId);
            await Query("UPDATE dbo.PolicyFaqEntry SET IsPublished=0,IsCurrentVersion=0 WHERE Id=@id", marketingId);
            Assert.NotNull(await Register("v1.1", true)); await AssertNoFootprint();
            await Query("UPDATE dbo.PolicyFaqEntry SET IsPublished=1,IsCurrentVersion=1 WHERE Id=@id", marketingId);
            ledger.BreakAudit = true;
            await Assert.ThrowsAsync<DbUpdateException>(() => Register("v1.1", true));
            ledger.BreakAudit = false; await AssertNoFootprint();
            Assert.Null(await Register("v1.1", true));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers WHERE NormalizedEmail=@email"));
            Assert.Equal(2, await Query("SELECT COUNT(*) FROM dbo.UserConsentRecord WHERE PolicyVersion='v1.1' AND IsGranted=1"));
            Assert.Equal(1, await Query("SELECT COUNT(*) FROM dbo.AuditLog WHERE ActionCode='AUTH_CUSTOMER_REGISTERED'"));
            Browser NewBrowser() => pipeName is null ? host.Browser() : new Browser(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = host.ClientOptions.BaseAddress });
            foreach (var persistent in new[] { false, true })
            {
                host.Clock.Offset = TimeSpan.Zero;
                using var clockBrowser = NewBrowser();
                using var issued = await clockBrowser.Post("Login", new() { ["Email"] = email, ["Password"] = password, ["RememberSession"] = persistent.ToString() });
                Assert.Equal(HttpStatusCode.Redirect, issued.StatusCode);
                Assert.Single(Browser.AuthHeaders(issued));
                Assert.Contains("httponly", Browser.AuthHeaders(issued)[0], StringComparison.OrdinalIgnoreCase);
                Assert.Contains("samesite=lax", Browser.AuthHeaders(issued)[0], StringComparison.OrdinalIgnoreCase);
                foreach (var hours in new[] { 3.833333, 4.0, 4.5, 9.0 })
                {
                    host.Clock.Offset = TimeSpan.FromHours(hours);
                    using var response = await clockBrowser.Send(HttpMethod.Get, "/Home/Customer");
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    Assert.Equal(hours > 4 ? 1 : 0, Browser.AuthHeaders(response).Length);
                }
                host.Clock.Offset = TimeSpan.FromHours(12);
                using var expired = await clockBrowser.Send(HttpMethod.Get, "/Home/Customer");
                Assert.Equal(HttpStatusCode.Redirect, expired.StatusCode); Assert.Null(clockBrowser.AuthCookie);
                host.Clock.Offset = TimeSpan.FromHours(12) + TimeSpan.FromMinutes(1);
                using var stillExpired = await clockBrowser.Send(HttpMethod.Get, "/Home/Customer");
                Assert.Equal(HttpStatusCode.Redirect, stillExpired.StatusCode); Assert.Empty(Browser.AuthHeaders(stillExpired));
            }
            host.Clock.Offset = TimeSpan.Zero;
            using (var browser = NewBrowser())
            {
                using var login = await browser.Post("Login", new() { ["Email"] = email, ["Password"] = password });
                Assert.True(login.StatusCode == HttpStatusCode.Redirect, "SQL login expected redirect; actual status " + login.StatusCode + ", path " + login.RequestMessage?.RequestUri?.AbsolutePath);
                Assert.Equal("/Home/Customer", login.Headers.Location?.OriginalString);
                using var own = await browser.Send(HttpMethod.Get, "/Home/Customer");
                Assert.Equal(HttpStatusCode.OK, own.StatusCode);
                foreach (var role in new[] { "Staff", "Admin" })
                {
                    using var denied = await browser.Send(HttpMethod.Get, "/Home/" + role);
                    Assert.Contains("/Account/AccessDenied", denied.Headers.Location?.OriginalString);
                    using var page = await browser.Send(HttpMethod.Get, denied.Headers.Location!.PathAndQuery);
                    Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
                }
                using var missing = await browser.Send(HttpMethod.Post, "/Account/Logout", new());
                Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
                var token = await browser.Csrf("/Home/Customer");
                var existingCookie = browser.AuthCookie;
                try
                {
                    fault.Enabled = true;
                    using var unavailable = await browser.Send(HttpMethod.Get, "/Home/Customer");
                    Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
                    Assert.Empty(Browser.AuthHeaders(unavailable)); Assert.Equal(existingCookie, browser.AuthCookie);
                    using var badCsrf = await browser.Send(HttpMethod.Post, "/Account/Logout", new());
                    Assert.Equal(HttpStatusCode.BadRequest, badCsrf.StatusCode); Assert.Equal(existingCookie, browser.AuthCookie);
                    using var logout = await browser.Send(HttpMethod.Post, "/Account/Logout", new() { ["__RequestVerificationToken"] = token });
                    Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode); Assert.Null(browser.AuthCookie);
                    Assert.True(fault.Rejected >= 3);
                }
                finally { fault.Enabled = false; }
            }
            if (pipeName is not null)
            {
                // One-shot current-user-only IPC. Credentials never enter source, files or reports.
                await using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                await pipe.WaitForConnectionAsync(timeout.Token);
                using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
                using var reader = new StreamReader(pipe, leaveOpen: true);
                await writer.WriteLineAsync(JsonSerializer.Serialize(new { url = host.ClientOptions.BaseAddress.AbsoluteUri, email, password }).AsMemory(), timeout.Token);
                Assert.Equal("done", await reader.ReadLineAsync(timeout.Token));
            }
        }
        finally
        {
            ledger.BreakAudit = false;
            fault.Enabled = false;
            foreach (var id in ledger.Ids.Keys)
                await Query("""
                    SET XACT_ABORT ON; BEGIN TRAN;
                    IF EXISTS(SELECT 1 FROM dbo.AspNetUsers WHERE Id=@id AND NormalizedEmail<>@email) THROW 51500,'Fixture owner mismatch',1;
                    IF (SELECT COUNT(*) FROM dbo.AuditLog WHERE ActorUserId=@id)>10 OR (SELECT COUNT(*) FROM dbo.UserConsentRecord WHERE UserId=@id)>4 THROW 51500,'Fixture footprint exceeded',1;
                    DELETE dbo.AuditLog WHERE ActorUserId=@id;
                    DELETE dbo.UserConsentRecord WHERE UserId=@id;
                    DELETE dbo.EmailDispatchLog WHERE RecipientUserId=@id;
                    DELETE dbo.CustomerProfile WHERE UserId=@id;
                    DELETE dbo.AspNetUserRoles WHERE UserId=@id;
                    DELETE dbo.AspNetUsers WHERE Id=@id AND NormalizedEmail=@email; COMMIT;
                    """, id);
            foreach (var id in fixtureIds)
                await Query("DELETE dbo.PolicyFaqEntry WHERE Id=@id AND VersionTag='v1.1' AND TitleOrQuestion=N'R3 synthetic version fixture'", id);
            foreach (var original in originals)
                await Query("UPDATE dbo.PolicyFaqEntry SET IsCurrentVersion=1 WHERE Id=@id AND VersionTag='v1.0'", original.Id);
            Assert.Equal(originalClone, await Query(snapshot));
            Assert.Equal(originalLive, await Query(snapshot.Replace("dbo.PolicyFaqEntry", "PetHotel.dbo.PolicyFaqEntry")));
            Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.AspNetUsers"));
            Assert.Equal(0, await Query("SELECT COUNT(*) FROM dbo.UserConsentRecord"));
        }
    }
}
