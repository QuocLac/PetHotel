using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Tests.Unit.Persistence;

public sealed class IdentityModelTests
{
    private static AppDbContext CreateDesignTimeContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=metadata-only;Encrypt=False")
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public void Identity_Model_Has_Exact_7_Tables_And_NonFiltered_Canonical_Unique_Indexes()
    {
        using var db = CreateDesignTimeContext();

        var users = db.Model.FindEntityType(typeof(ApplicationUser))!;
        var roles = db.Model.FindEntityType(typeof(ApplicationRole))!;
        var userRoles = db.Model.FindEntityType(typeof(IdentityUserRole<Guid>))!;
        var userLogins = db.Model.FindEntityType(typeof(IdentityUserLogin<Guid>))!;
        var userTokens = db.Model.FindEntityType(typeof(IdentityUserToken<Guid>))!;
        var userClaims = db.Model.FindEntityType(typeof(IdentityUserClaim<Guid>))!;
        var roleClaims = db.Model.FindEntityType(typeof(IdentityRoleClaim<Guid>))!;

        Assert.Equal("AspNetUsers", users.GetTableName());
        Assert.Equal("AspNetRoles", roles.GetTableName());
        Assert.Equal("AspNetUserRoles", userRoles.GetTableName());
        Assert.Equal("AspNetUserLogins", userLogins.GetTableName());
        Assert.Equal("AspNetUserTokens", userTokens.GetTableName());
        Assert.Equal("AspNetUserClaims", userClaims.GetTableName());
        Assert.Equal("AspNetRoleClaims", roleClaims.GetTableName());

        // AspNetUsers: NormalizedEmail & NormalizedUserName required, PasswordHash nullable, no duplicate default EmailIndex/UserNameIndex
        Assert.False(users.FindProperty(nameof(ApplicationUser.NormalizedEmail))!.IsNullable);
        Assert.False(users.FindProperty(nameof(ApplicationUser.NormalizedUserName))!.IsNullable);
        Assert.True(users.FindProperty(nameof(ApplicationUser.PasswordHash))!.IsNullable);

        var userIndexes = users.GetIndexes().ToList();
        var normEmailIndexes = userIndexes.Where(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(ApplicationUser.NormalizedEmail)).ToList();
        var normUserIndexes = userIndexes.Where(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(ApplicationUser.NormalizedUserName)).ToList();

        Assert.Single(normEmailIndexes);
        Assert.Equal("UX_AspNetUsers_NormalizedEmail", normEmailIndexes[0].GetDatabaseName());
        Assert.True(normEmailIndexes[0].IsUnique);
        Assert.Null(normEmailIndexes[0].GetFilter());

        Assert.Single(normUserIndexes);
        Assert.Equal("UX_AspNetUsers_NormalizedUserName", normUserIndexes[0].GetDatabaseName());
        Assert.True(normUserIndexes[0].IsUnique);
        Assert.Null(normUserIndexes[0].GetFilter());

        // AspNetRoles: UX_AspNetRoles_NormalizedName single non-filtered unique index
        var roleNormIndexes = roles.GetIndexes().Where(i => i.Properties.Count == 1 && i.Properties[0].Name == nameof(ApplicationRole.NormalizedName)).ToList();
        Assert.Single(roleNormIndexes);
        Assert.Equal("UX_AspNetRoles_NormalizedName", roleNormIndexes[0].GetDatabaseName());
        Assert.True(roleNormIndexes[0].IsUnique);
        Assert.Null(roleNormIndexes[0].GetFilter());

        // AspNetUserRoles: UX_AspNetUserRoles_SingleRole UNIQUE (UserId)
        var userRoleUserIdIndexes = userRoles.GetIndexes().Where(i => i.Properties.Count == 1 && i.Properties[0].Name == "UserId").ToList();
        Assert.Single(userRoleUserIdIndexes);
        Assert.Equal("UX_AspNetUserRoles_SingleRole", userRoleUserIdIndexes[0].GetDatabaseName());
        Assert.True(userRoleUserIdIndexes[0].IsUnique);
        Assert.Null(userRoleUserIdIndexes[0].GetFilter());

        // Key lengths 128 on Logins and Tokens
        Assert.Equal(128, userLogins.FindProperty("LoginProvider")!.GetMaxLength());
        Assert.Equal(128, userLogins.FindProperty("ProviderKey")!.GetMaxLength());
        Assert.Equal(128, userTokens.FindProperty("LoginProvider")!.GetMaxLength());
        Assert.Equal(128, userTokens.FindProperty("Name")!.GetMaxLength());
    }
}
