using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using PetHotel.Infrastructure.Application.Profiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace PetHotel.Tests.Integration.Profiles;

public sealed class ProfileSqlFactAttribute : FactAttribute
{
    public ProfileSqlFactAttribute() { if (!ProfileSqlEnvelope.Enabled) Skip = "Requires fresh Human D12 clone recovery, verified envelope and exclusive lease."; }
}
public sealed class ProfileSqlTheoryAttribute : TheoryAttribute
{
    public ProfileSqlTheoryAttribute() { if (!ProfileSqlEnvelope.Enabled) Skip = "Requires fresh Human D12 clone recovery, verified envelope and exclusive lease."; }
}
public sealed class ProfileBrowserFactAttribute : FactAttribute
{
    public ProfileBrowserFactAttribute() { if (!ProfileSqlEnvelope.Enabled || Environment.GetEnvironmentVariable("PETHOTEL_PROFILE_PIPE") is null) Skip = "Requires guarded Profile clone and private current-user browser IPC."; }
}
internal sealed class ProfileSqlEnvelope
{
    internal static bool Enabled => Environment.GetEnvironmentVariable("PETHOTEL_PROFILE_GO") == "human-approved";
    internal readonly string Root, Clone, Connection, Snapshot;
    internal readonly Guid CloneGuid;
    private readonly string receiptHash, goHash;
    internal static ProfileSqlEnvelope Load() => new(Environment.GetEnvironmentVariable("PETHOTEL_PROFILE_PRIVATE") ?? throw new InvalidOperationException("Missing Profile recovery envelope"));
    internal ProfileSqlEnvelope(string root)
    {
        if (!Enabled || !Path.IsPathFullyQualified(root)) throw new InvalidOperationException("Profile SQL gate closed");
        Root = Path.GetFullPath(root);
        var bytes=File.ReadAllBytes(Path.Combine(Root,"recovery.json"));receiptHash=Convert.ToHexString(SHA256.HashData(bytes));
        using var doc=JsonDocument.Parse(bytes);var r=doc.RootElement;
        Clone=r.GetProperty("Clone").GetString()!; CloneGuid=r.GetProperty("CloneGuid").GetGuid();Snapshot=r.GetProperty("MigrationSnapshot").GetString()!;
        goHash=r.GetProperty("GoHash").GetString()!;
        if(r.GetProperty("Task").GetString()!="ADM-001-Profile" || !Regex.IsMatch(Clone,"^PetHotel_ADM001_Profile_Fixtures_[0-9]{8}_[0-9]{6}_[a-f0-9]{8}$")
            || CloneGuid==Guid.Empty || CloneGuid==Guid.Parse("53a98005-ef14-4f87-b41d-4aab688ae9d7")
            || r.GetProperty("SourceGuid").GetString()!="53a98005-ef14-4f87-b41d-4aab688ae9d7" || r.GetProperty("Machine").GetString()!="LAPTOP-OP60JBSA"
            || r.GetProperty("GovernanceSha").GetString()!="72503141c873c6b58e42ba6f3841bb63d19cb26a"
            || r.GetProperty("SourceSha").GetString()!="4c82890920b4cf634d2094bb8034c502cf3d1d00"
            || r.GetProperty("Restore").GetString()!="PASS" || r.GetProperty("CheckDb").GetString()!="PASS" || r.GetProperty("VerifyOnly").GetString()!="PASS" || r.GetProperty("CopyOnly").GetString()!="PASS"
            || !Regex.IsMatch(r.GetProperty("BackupHash").GetString()??"","^[A-F0-9]{64}$")
            || File.ReadAllText(Path.Combine(Root,"backup.sha256")).Trim()!=r.GetProperty("BackupHash").GetString()) throw new InvalidOperationException("Invalid Profile recovery authority");
        using var migrations=JsonDocument.Parse(Snapshot);
        var ids=migrations.RootElement.EnumerateArray().Select(x=>x.GetProperty("MigrationId").GetString()).ToArray();
        if(!ids.SequenceEqual(new[]{"20261027115638_InitialBootstrap","20261031050445_GlobalSchemaBaselineV1_1","20261105143630_AddUserAvatar"}))throw new InvalidOperationException("Unexpected Profile migration snapshot");
        Connection=new SqlConnectionStringBuilder{DataSource=".",InitialCatalog=Clone,IntegratedSecurity=true,Encrypt=true,TrustServerCertificate=true,ConnectTimeout=5}.ConnectionString;
        VerifyAuthority();
    }
    internal void VerifyAuthority()
    {
        if(!Enabled || !AvatarRules.Same(receiptHash,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Root,"recovery.json")))) )
            || !AvatarRules.Same(goHash,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Root,"human-go.txt")))))) throw new InvalidOperationException("Profile approval/recovery drift");
    }
    internal void BeforeOpen(DbConnection connection)
    {
        VerifyAuthority();var b=new SqlConnectionStringBuilder(connection.ConnectionString);
        if(b.DataSource!="."||b.InitialCatalog!=Clone||!b.IntegratedSecurity)throw new InvalidOperationException("Profile connection target denied before opening");
    }
    internal async Task Verify(DbConnection connection,CancellationToken ct=default)
    {
        BeforeOpen(connection);
        using var cmd=connection.CreateCommand();cmd.CommandText="""
            IF DB_NAME()<>@clone OR CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))<>N'LAPTOP-OP60JBSA'
             OR NOT EXISTS(SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid=@guid)
             OR NOT EXISTS(SELECT 1 FROM msdb.dbo.restorehistory WHERE destination_database_name=@clone)
             OR ISNULL(COL_LENGTH('dbo.AspNetUsers','AvatarStorageKey'),-1)<>36
             OR (SELECT COUNT(*) FROM dbo.BootstrapState)<>1 OR NOT EXISTS(SELECT 1 FROM dbo.BootstrapState WHERE Id=1 AND Version='OPS-01')
             THROW 51850,'Profile clone identity failed',1;
            IF (SELECT MigrationId,ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId FOR JSON PATH) COLLATE Latin1_General_100_BIN2 <> @snapshot COLLATE Latin1_General_100_BIN2
             THROW 51850,'Profile schema drift',1;
            """;
        cmd.Parameters.Add(new SqlParameter("@clone",Clone));cmd.Parameters.Add(new SqlParameter("@guid",CloneGuid));cmd.Parameters.Add(new SqlParameter("@snapshot",Snapshot));await cmd.ExecuteNonQueryAsync(ct);
    }
}
internal static class ProfileTestFixture
{
    internal static AvatarFixture Create(bool missingAdminEmployment=false) => new(ProfileSqlEnvelope.Load(),missingAdminEmployment);
    internal static IPersonalProfileService Profiles(this AvatarFixture fixture) => new PetHotel.Infrastructure.Persistence.Profiles.SqlPersonalProfileService(fixture.Host.Services.GetRequiredService<IServiceScopeFactory>(),fixture.Host.Services.GetRequiredService<TimeProvider>());
    internal static ProfileActor ProfileActor(this AvatarAccount account) => new(account.Id,account.Actor.Stamp,account.Role,"127.0.0.1","profile-synthetic-test");
}
internal sealed class ProfileCommitFault : DbTransactionInterceptor
{
    internal bool AfterCommit;
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken ct=default)
    {
        if(AfterCommit){AfterCommit=false;throw new IOException("Controlled test lost commit acknowledgement");}
        return Task.CompletedTask;
    }
}
