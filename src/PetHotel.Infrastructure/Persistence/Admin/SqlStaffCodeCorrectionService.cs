using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Admin;

/// <summary>
/// One transaction for StaffCode, target stamp and append-only audit.
/// Uses a fresh scoped DbContext on every retry and the shared admin applock.
/// No SQL mutation is performed by registering or instantiating this service.
/// </summary>
public sealed class SqlStaffCodeCorrectionService(IServiceScopeFactory scopes) : IStaffCodeCorrectionService
{
    private static bool SameStamp(string? cookie, string? database)
    {
        if (string.IsNullOrEmpty(cookie) || string.IsNullOrEmpty(database)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(cookie), Encoding.UTF8.GetBytes(database));
    }

    private static async Task<bool> FreshAdmin(
        AppDbContext db, Guid id, string stamp, CancellationToken ct, bool locked = false)
    {
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(stamp)) return false;
        var users = locked ? db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK) WHERE Id={id}") : db.Users.AsQueryable();
        var userStamp = await users.AsNoTracking()
            .Where(u => u.Id == id && u.AccountStatus == "ACTIVE")
            .Select(u => u.SecurityStamp).SingleOrDefaultAsync(ct);

        if (!SameStamp(stamp, userStamp)) return false;

        var roles = await (from ur in db.UserRoles
                           join role in db.Roles on ur.RoleId equals role.Id
                           where ur.UserId == id
                           select role.NormalizedName).ToListAsync(ct);
        return roles.Count == 1 && roles[0] == "ADMIN";
    }

    private static async Task<bool> InternalTarget(AppDbContext db, Guid id, CancellationToken ct)
    {
        var roles = await (from ur in db.UserRoles
                           join role in db.Roles on ur.RoleId equals role.Id
                           where ur.UserId == id
                           select role.NormalizedName).ToListAsync(ct);
        return roles.Count == 1 && roles[0] is "STAFF" or "ADMIN";
    }

    public async Task<StaffCodeCorrectionPreview> PreviewAsync(
        Guid actorUserId, string cookieSecurityStamp, Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await FreshAdmin(db, actorUserId, cookieSecurityStamp, cancellationToken))
            return new(StaffCodeCorrectionOutcome.Forbidden);

        var user = await db.Users.AsNoTracking().Where(u => u.Id == targetUserId)
            .Select(u => new { u.FullName, u.AccountStatus })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null || !await InternalTarget(db, targetUserId, cancellationToken))
            return new(StaffCodeCorrectionOutcome.NotFound);

        var profile = await db.StaffProfiles.AsNoTracking()
            .Where(p => p.UserId == targetUserId)
            .Select(p => new { p.StaffCode })
            .SingleOrDefaultAsync(cancellationToken);
        if (profile is null) return new(StaffCodeCorrectionOutcome.NotFound);

        return new(
            user.AccountStatus == "DEACTIVATED" ? StaffCodeCorrectionOutcome.Terminal : StaffCodeCorrectionOutcome.Updated,
            targetUserId, user.FullName, profile.StaffCode, user.AccountStatus);
    }

    private static bool DuplicateError(Exception ex) =>
        ex is SqlException { Number: 2601 or 2627 }
        || ex is DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } };

    private static bool DeadlockError(Exception ex) =>
        ex is SqlException { Number: 1205 }
        || ex is DbUpdateException { InnerException: SqlException { Number: 1205 } };

    public async Task<StaffCodeCorrectionOutcome> CorrectAsync(
        StaffCodeCorrectionRequest request, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested) return StaffCodeCorrectionOutcome.Cancelled;
        var newCode = StaffCodeCorrectionRules.NormalizeCode(request.NewStaffCode);
        if (newCode is null) return StaffCodeCorrectionOutcome.InvalidCode;

        var reason = StaffCodeCorrectionRules.NormalizeReason(request.Reason);
        if (reason is null) return StaffCodeCorrectionOutcome.InvalidReason;

        var expected = StaffCodeCorrectionRules.NormalizeCode(request.ExpectedStaffCode);
        if (expected is null) return StaffCodeCorrectionOutcome.Stale;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            // Never reuse DbContext after a deadlock/rollback.
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var locks = scope.ServiceProvider.GetRequiredService<IApplicationLockManager>();
            var fingerprint = scope.ServiceProvider.GetRequiredService<AuthFingerprint>();
            var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
            await using var tx = await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted, cancellationToken);

            try
            {
                var acquired = await locks.AcquireAsync(
                    ApplicationLockResource.AdminInvariant,
                    cancellationToken: cancellationToken);
                if (!acquired.IsAcquired)
                {
                    if (acquired.ReturnCode == -3 && attempt < 2) continue;
                    return acquired.ReturnCode switch
                    {
                        -1 or -3 => StaffCodeCorrectionOutcome.Unavailable,
                        -2 => StaffCodeCorrectionOutcome.Cancelled,
                        _ => StaffCodeCorrectionOutcome.ContractFailure
                    };
                }

                // Mandatory post-lock revalidation. Cookie claims alone are not authority.
                if (!await FreshAdmin(db, request.ActorUserId, request.CookieSecurityStamp, cancellationToken, true))
                {
                    await tx.RollbackAsync(cancellationToken);
                    await AdminDenialAudit.Record(scopes, new(request.ActorUserId, request.CookieSecurityStamp, request.IpAddress, request.CorrelationId), cancellationToken);
                    return StaffCodeCorrectionOutcome.Forbidden;
                }

                // UPDLOCK coordinates with AUTH Login/Reset writes to the same user row.
                var user = await db.Users
                    .FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH (UPDLOCK) WHERE Id = {request.TargetUserId}")
                    .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
                if (user is null || !await InternalTarget(db, user.Id, cancellationToken))
                    return StaffCodeCorrectionOutcome.NotFound;
                if (user.AccountStatus == "DEACTIVATED")
                    return StaffCodeCorrectionOutcome.Terminal;
                if (user.AccountStatus is not ("ACTIVE" or "LOCKED"))
                    return StaffCodeCorrectionOutcome.Forbidden;

                var profile = await db.StaffProfiles
                    .FromSqlInterpolated($"SELECT * FROM dbo.StaffProfile WITH (UPDLOCK) WHERE UserId = {user.Id}")
                    .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
                if (profile is null) return StaffCodeCorrectionOutcome.NotFound;
                if (StaffCodeCorrectionRules.IsStale(profile.StaffCode, expected))
                    return StaffCodeCorrectionOutcome.Stale;
                if (StaffCodeCorrectionRules.IsNoOp(profile.StaffCode, newCode))
                    return StaffCodeCorrectionOutcome.NoChange;

                // Helpful early duplicate check; unique index remains the final oracle.
                var duplicate = await db.StaffProfiles.AsNoTracking()
                    .AnyAsync(p => p.Id != profile.Id && p.StaffCode == newCode, cancellationToken);
                if (duplicate) return StaffCodeCorrectionOutcome.Duplicate;

                var now = clock.GetUtcNow().UtcDateTime;

                // Predicate protects against stale code; no entity mass assignment.
                var profileRows = await db.StaffProfiles
                    .Where(p => p.Id == profile.Id && p.StaffCode == profile.StaffCode)
                    .ExecuteUpdateAsync(updates => updates
                        .SetProperty(p => p.StaffCode, newCode)
                        .SetProperty(p => p.UpdatedAtUtc, now), cancellationToken);
                if (profileRows != 1) return StaffCodeCorrectionOutcome.Stale;

                // Expected-state CAS prevents AUTH Login/Reset from being overwritten.
                var freshSecurityStamp = Guid.NewGuid().ToString("N");
                var freshConcurrencyStamp = Guid.NewGuid().ToString("N");
                var userRows = await db.Users.Where(u =>
                        u.Id == user.Id
                        && u.ConcurrencyStamp == user.ConcurrencyStamp
                        && u.SecurityStamp == user.SecurityStamp
                        && u.AccountStatus == user.AccountStatus)
                    .ExecuteUpdateAsync(updates => updates
                        .SetProperty(u => u.SecurityStamp, freshSecurityStamp)
                        .SetProperty(u => u.ConcurrencyStamp, freshConcurrencyStamp)
                        .SetProperty(u => u.UpdatedAtUtc, now), cancellationToken);
                if (userRows != 1) return StaffCodeCorrectionOutcome.Stale;

                // This INSERT must commit with BOTH updates; otherwise rollback all.
                db.AuditLogs.Add(new AuditLog
                {
                    OccurredAtUtc = now,
                    ActorUserId = request.ActorUserId,
                    ActorType = "USER",
                    ActorRoleSnapshot = "ADMIN",
                    ActionCode = "ADM_STAFF_CODE_CORRECTED",
                    EntityType = "StaffProfile",
                    EntityId = profile.Id.ToString("D"),
                    Summary = $"StaffCode: {profile.StaffCode} -> {newCode}",
                    Reason = reason,
                    CorrelationId = request.CorrelationId.Length <= 64
                        ? request.CorrelationId : request.CorrelationId[..64],
                    IpAddressHash = fingerprint.Hash(request.IpAddress),
                    IpHashKeyVersion = fingerprint.Version
                });
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
                return StaffCodeCorrectionOutcome.Updated;
            }
            catch (Exception ex) when (DuplicateError(ex))
            {
                return StaffCodeCorrectionOutcome.Duplicate;
            }
            catch (Exception ex) when (DeadlockError(ex))
            {
                if (attempt == 2) return StaffCodeCorrectionOutcome.Unavailable;
                // Fresh scope, context and transaction on the next iteration.
            }
            catch (OperationCanceledException) { return StaffCodeCorrectionOutcome.Cancelled; }
        }

        return StaffCodeCorrectionOutcome.Unavailable;
    }
}
