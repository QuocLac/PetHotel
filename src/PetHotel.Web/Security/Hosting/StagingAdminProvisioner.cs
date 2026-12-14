using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Web.Security.Hosting;

// An explicit offline command for the Human operator, never a web endpoint.
internal static class StagingAdminProvisioner
{
    internal static async Task<int> Run()
    {
        var stage = "SETUP_GUARD";
        try
        {
            if (!OperatingSystem.IsWindows() || Console.IsInputRedirected)
                throw new InvalidOperationException("Use an interactive Windows setup shell.");
            var connection = new SqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable("ConnectionStrings__StagingSetupDb") ?? "");
            if (connection.DataSource != "lpc:(local)" || connection.InitialCatalog != "PetHotel_Staging" ||
                !connection.IntegratedSecurity)
                throw new InvalidOperationException("Only the explicit local staging setup database is permitted.");
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options;
            await using var db = new AppDbContext(options);
            await db.Database.OpenConnectionAsync();
            await using (var command = db.Database.GetDbConnection().CreateCommand())
            {
                command.CommandText = """
                    SELECT CASE WHEN DB_NAME() = N'PetHotel_Staging'
                        AND IS_SRVROLEMEMBER('sysadmin') = 1
                        AND EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0
                            AND name=N'MyPet.Staging' AND CONVERT(nvarchar(100),value)=N'LOCAL_SYNTHETIC_V1')
                        THEN 1 ELSE 0 END
                    """;
                if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1)
                    throw new InvalidOperationException("Staging setup identity or database marker is invalid.");
            }

            stage = "ADMIN_ROLE_CHECK";
            var role = await db.Roles.SingleAsync(r => r.NormalizedName == "ADMIN");
            if (await db.UserRoles.AnyAsync(r => r.RoleId == role.Id))
            {
                Console.WriteLine("STAGING_ADMIN_EXISTS (no changes)");
                return 0;
            }

            stage = "ADMIN_INPUT";
            Console.Write("Email for the first staging Admin: ");
            var email = Console.ReadLine()?.Trim();
            var normalized = Credentials.Email(email);
            if (normalized is null)
            {
                Console.Error.WriteLine("STAGING_ADMIN_INVALID_EMAIL");
                return 1;
            }

            string? password = null;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                Console.Write("New Admin password (masked, 16-128 chars, upper/lowercase and digit): ");
                var candidate = ReadPassword();
                if (candidate.Length is < 16 or > 128)
                {
                    Console.Error.WriteLine("STAGING_ADMIN_PASSWORD_LENGTH: use 16-128 characters.");
                    continue;
                }
                if (!Credentials.Strong(candidate))
                {
                    Console.Error.WriteLine("STAGING_ADMIN_PASSWORD_COMPLEXITY: use uppercase, lowercase and a digit.");
                    continue;
                }
                Console.Write("Confirm password (masked): ");
                var confirmation = ReadPassword();
                if (candidate != confirmation)
                {
                    Console.Error.WriteLine("STAGING_ADMIN_PASSWORD_MISMATCH: try again.");
                    continue;
                }
                password = candidate;
                break;
            }
            if (password is null)
            {
                Console.Error.WriteLine("STAGING_ADMIN_INPUT_RETRY_LIMIT");
                return 1;
            }

            stage = "ADMIN_TRANSACTION";

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (await db.UserRoles.AnyAsync(r => r.RoleId == role.Id) ||
                await db.Users.AnyAsync(u => u.NormalizedEmail == normalized))
            {
                Console.Error.WriteLine("STAGING_ADMIN_ACCOUNT_CONFLICT: no account was changed.");
                return 1;
            }
            var now = DateTime.UtcNow;
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(), UserName = email, NormalizedUserName = normalized, Email = email,
                NormalizedEmail = normalized, FullName = "MyPet Staging Admin", AccountStatus = "ACTIVE",
                SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                CreatedAtUtc = now, UpdatedAtUtc = now, LockoutEnabled = true
            };
            user.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(user, password);
            db.Users.Add(user);
            db.UserRoles.Add(new() { UserId = user.Id, RoleId = role.Id });
            db.AuditLogs.Add(new AuditLog
            {
                OccurredAtUtc = now, ActorType = "SYSTEM", ActionCode = "STAGING_INITIAL_ADMIN_CREATED",
                EntityType = "User", EntityId = user.Id.ToString("D"),
                Summary = "Human provisioned the initial staging administrator offline."
            });
            stage = "ADMIN_SAVE";
            await db.SaveChangesAsync();
            stage = "ADMIN_COMMIT";
            await tx.CommitAsync();
            Console.WriteLine("STAGING_ADMIN_CREATED");
            return 0;
        }
        catch (Exception ex)
        {
            // Only safe identifiers; never print exception messages, input, or connection details.
            var sql = ex as SqlException ?? ex.InnerException as SqlException;
            Console.Error.WriteLine($"STAGING_ADMIN_PROVISION_FAILED stage={stage} type={ex.GetType().Name}" +
                (sql is null ? "" : $" sql_number={sql.Number}"));
            return 1;
        }
    }

    private static string ReadPassword()
    {
        var chars = new List<char>(128);
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (chars.Count > 0)
                {
                    chars.RemoveAt(chars.Count - 1);
                    Console.Write("\b \b");
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                if (chars.Count >= 128)
                {
                    Console.Error.WriteLine("\nSTAGING_ADMIN_PASSWORD_TOO_LONG");
                    throw new InvalidOperationException("Password exceeds length limit.");
                }
                chars.Add(key.KeyChar);
                Console.Write('*');
            }
        }
        Console.WriteLine();
        var value = new string(chars.ToArray());
        chars.Clear();
        return value;
    }
}
