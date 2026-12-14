using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Persistence.Configurations;

namespace PetHotel.Tests.Integration.Persistence;

[Collection("IsolatedSqlServer")]
public sealed class BaselineMigrationTests(SqlFixture fixture)
{
    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac001_And_Ac003_Baseline_Migrations_And_Approved_C2_Seeds_Are_Present_And_Exact()
    {
        await using var db = await fixture.CreateAppDbContextAsync();

        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();

        Assert.Equal(2, applied.Count);
        Assert.Equal("20261027115638_InitialBootstrap", applied[0]);
        Assert.EndsWith("_GlobalSchemaBaselineV1_1", applied[1], StringComparison.Ordinal);
        Assert.Empty(pending);
        Assert.False(db.Database.HasPendingModelChanges());

        // AC-DBA-001: BootstrapState(1, 'OPS-01') preserved untouched
        var bootstrap = Assert.Single(await db.BootstrapStates.AsNoTracking().ToListAsync());
        Assert.Equal(1, bootstrap.Id);
        Assert.Equal("OPS-01", bootstrap.Version);

        // AC-DBA-003: AspNetRoles 3 constant-GUID roles
        var roles = await db.Roles.AsNoTracking().OrderBy(r => r.Id).ToListAsync();
        Assert.Equal(3, roles.Count);
        Assert.Equal(
            [
                ApplicationRoleConfiguration.CustomerRoleId,
                ApplicationRoleConfiguration.StaffRoleId,
                ApplicationRoleConfiguration.AdminRoleId
            ],
            roles.Select(r => r.Id).ToArray());
        Assert.Equal(["CUSTOMER", "STAFF", "ADMIN"], roles.Select(r => r.NormalizedName!).ToArray());
        Assert.All(roles, r => Assert.True(r.IsSystemRole));

        // AC-DBA-003: HotelProfileSetting(Id = 1)
        var hotel = Assert.Single(await db.HotelProfileSettings.AsNoTracking().ToListAsync());
        Assert.Equal(1, hotel.Id);
        Assert.Equal("Pet Hotel Saigon — Khách sạn & Chăm sóc Nội trú Thú cưng", hotel.HotelName);
        Assert.Equal(new TimeOnly(14, 0, 0), hotel.StandardCheckInTime);
        Assert.Equal(new TimeOnly(12, 0, 0), hotel.StandardCheckOutTime);
        Assert.Equal("support@pethotel.example.com", hotel.SupportEmail);

        // AC-DBA-003: PolicyFaqEntry v1.0 PRIVACY_POLICY and MARKETING_CONSENT_TERMS
        var policies = await db.PolicyFaqEntries.AsNoTracking().OrderBy(p => p.SortOrder).ToListAsync();
        Assert.Equal(2, policies.Count);

        Assert.Equal(PolicyFaqEntryConfiguration.PrivacyPolicyV1Id, policies[0].Id);
        Assert.Equal("PRIVACY_POLICY", policies[0].EntryCode);
        Assert.Equal("v1.0", policies[0].VersionTag);
        Assert.True(policies[0].IsPublished);
        Assert.True(policies[0].IsCurrentVersion);
        Assert.Equal(1568, policies[0].ApprovedBodyOrAnswer.Length);

        Assert.Equal(PolicyFaqEntryConfiguration.MarketingConsentTermsV1Id, policies[1].Id);
        Assert.Equal("MARKETING_CONSENT_TERMS", policies[1].EntryCode);
        Assert.Equal("v1.0", policies[1].VersionTag);
        Assert.True(policies[1].IsPublished);
        Assert.True(policies[1].IsCurrentVersion);
        Assert.Equal(979, policies[1].ApprovedBodyOrAnswer.Length);
    }
}
