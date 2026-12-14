using Microsoft.EntityFrameworkCore;

namespace PetHotel.Infrastructure.Persistence.Reviews;

/// <summary>Use current database role, account and duty, not job title or stale cookie claims.</summary>
public sealed class SqlReviewAccess(AppDbContext db, TimeProvider clock)
{
    public const string Capability = "pethotel.review.respond";
    public async Task<bool> Role(Guid userId, string role, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.AccountStatus == "ACTIVE" &&
            (u.LockoutEnd == null || u.LockoutEnd <= now) &&
            db.UserRoles.Count(m => m.UserId == u.Id) == 1 &&
            (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id
             where m.UserId == u.Id && r.NormalizedName == role select m).Any() &&
            (role != "STAFF" || db.StaffProfiles.Any(s => s.UserId == u.Id && s.IsActiveDuty)), ct);
    }

    public async Task<bool> Responder(Guid userId, CancellationToken ct) =>
        await Role(userId, "STAFF", ct) && await db.UserClaims.AsNoTracking().AnyAsync(c =>
            c.UserId == userId && c.ClaimType == Capability && c.ClaimValue == "1", ct);

    public async Task<bool> Operator(Guid userId, string role, CancellationToken ct) =>
        role == "ADMIN" ? await Role(userId, role, ct) : role == "STAFF" && await Responder(userId, ct);
}
