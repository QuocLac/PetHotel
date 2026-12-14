using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;

namespace PetHotel.Tests.Integration.Auth;

public sealed class PolicyReadbackFactAttribute : FactAttribute
{
    public PolicyReadbackFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("AUTH_POLICY_READBACK") != "verified")
            Skip = "Read-only opt-in for the exact authorized local Development GUID; no fixture or policy write.";
    }
}

public sealed class PolicySqlIntegrityTests
{
    [PolicyReadbackFact]
    public async Task LivePolicyTitlesBodiesAndAllTextColumnsMatchCanonicalSeedWithoutWrites()
    {
        const string cs = "Server=.;Database=PetHotel;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5";
        await using var connection = new SqlConnection(cs);
        await connection.OpenAsync();
        using (var guard = new SqlCommand("""
            IF DB_NAME()<>'PetHotel' OR CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))<>N'LAPTOP-OP60JBSA'
              OR NOT EXISTS(SELECT 1 FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid='53a98005-ef14-4f87-b41d-4aab688ae9d7')
              THROW 51500,'Policy readback target mismatch',1;
            """, connection)) await guard.ExecuteNonQueryAsync();
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options);
        var canonical = db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(PolicyFaqEntry))!.GetSeedData().ToArray();
        Assert.Equal(2, canonical.Length);
        foreach (var seed in canonical)
        {
            using var query = new SqlCommand("SELECT EntryCode,ContentType,Category,TitleOrQuestion,ApprovedBodyOrAnswer,VersionTag FROM dbo.PolicyFaqEntry WHERE Id=@id", connection);
            query.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = (Guid)seed["Id"]!;
            await using (var reader = await query.ExecuteReaderAsync())
            {
                Assert.True(await reader.ReadAsync());
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    var expected = Assert.IsType<string>(seed[reader.GetName(i)]);
                    Assert.True(string.Equals(expected, reader.GetString(i), StringComparison.Ordinal), "Canonical policy text mismatch in " + reader.GetName(i));
                    Assert.Equal(SHA256.HashData(Encoding.Unicode.GetBytes(expected)), SHA256.HashData(Encoding.Unicode.GetBytes(reader.GetString(i))));
                }
                Assert.False(await reader.ReadAsync());
            }
            foreach (var field in new[] { "TitleOrQuestion", "ApprovedBodyOrAnswer" })
            {
                using var wire = new SqlCommand("SELECT CAST(@unicode AS nvarchar(max))", connection);
                wire.Parameters.Add("@unicode", SqlDbType.NVarChar, -1).Value = (string)seed[field]!;
                Assert.Equal(seed[field], await wire.ExecuteScalarAsync());
            }
        }
    }
}
