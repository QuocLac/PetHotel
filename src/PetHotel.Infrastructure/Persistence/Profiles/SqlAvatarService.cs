using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Profiles;

public sealed class SqlAvatarService(IServiceScopeFactory scopes, IAvatarStore store, IAvatarImageProcessor processor,
    TimeProvider time, ILogger<SqlAvatarService> log) : IAvatarService
{
    private async Task<ApplicationUser?> Fresh(AppDbContext db, AvatarActor actor, bool locked, CancellationToken ct)
    {
        if (actor.Role is not ("ADMIN" or "STAFF" or "CUSTOMER")) return null;
        var query = locked ? db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK) WHERE Id={actor.Id}") : db.Users.AsNoTracking();
        var user = await query.SingleOrDefaultAsync(x => x.Id == actor.Id, ct);
        if (user is null || user.AccountStatus != "ACTIVE" || !AvatarRules.Same(user.SecurityStamp, actor.Stamp)
            || user.LockoutEnd > time.GetUtcNow()) return null;
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == actor.Id select r.NormalizedName).ToListAsync(ct);
        return roles.Count == 1 && roles[0] == actor.Role ? user : null;
    }
    public async Task<AvatarProfile?> Profile(AvatarActor actor, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var user = await Fresh(scope.ServiceProvider.GetRequiredService<AppDbContext>(), actor, false, ct);
        return user is null ? null : new(user.FullName, user.AvatarStorageKey is not null, AvatarRules.Version(user.ConcurrencyStamp));
    }
    public async Task<byte[]?> Image(AvatarActor actor, Guid target, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await Fresh(db, actor, false, ct) is null || target != actor.Id && actor.Role != "ADMIN") throw new AvatarDeniedException();
        var key = await db.Users.Where(x => x.Id == target).Select(x => x.AvatarStorageKey).SingleOrDefaultAsync(ct);
        return key is null ? null : await store.Read(key, ct);
    }
    public async Task<AvatarResult> Replace(AvatarActor actor, string version, Stream input, string fileName, string contentType, CancellationToken ct = default)
    {
        // Reject unauthorized callers before accepting a native decoding workload.
        if (await Profile(actor, ct) is null) return new(403, "Phiên đăng nhập không còn hợp lệ.");
        var image = await processor.Process(input, fileName, contentType, ct);
        return await Change(actor, version, image, ct);
    }
    public Task<AvatarResult> Remove(AvatarActor actor, string version, CancellationToken ct = default) => Change(actor, version, null, ct);

    private async Task<AvatarResult> Change(AvatarActor actor, string version, byte[]? image, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var acquired = await scope.ServiceProvider.GetRequiredService<IApplicationLockManager>().AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
        if (!acquired.IsAcquired) return new(503, "Hệ thống đang bận. Vui lòng thử lại.");
        var user = await Fresh(db, actor, true, ct);
        if (user is null) return new(403, "Phiên đăng nhập không còn hợp lệ.");
        if (!AvatarRules.Same(version, AvatarRules.Version(user.ConcurrencyStamp))) return new(409, "Hồ sơ đã thay đổi. Vui lòng tải lại trang rồi thử lại.");
        var old = user.AvatarStorageKey;
        if (image is null && old is null) return new(200, "Bạn đang sử dụng ảnh mặc định.");
        string? added = null;
        var commitAttempted = false;
        try
        {
            if (image is not null) added = await store.Write(image, ct);
            user.AvatarStorageKey = added;
            user.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            user.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
            var fingerprint = scope.ServiceProvider.GetRequiredService<AuthFingerprint>();
            db.AuditLogs.Add(new AuditLog { OccurredAtUtc = user.UpdatedAtUtc, ActorUserId = actor.Id, ActorType = "USER", ActorRoleSnapshot = actor.Role,
                ActionCode = image is null ? "ACCOUNT_AVATAR_REMOVED" : "ACCOUNT_AVATAR_UPDATED", EntityType = "ApplicationUser", EntityId = actor.Id.ToString("D"),
                Summary = "Updated Avatar", CorrelationId = actor.Correlation[..Math.Min(64, actor.Correlation.Length)],
                IpAddressHash = fingerprint.Hash(actor.Ip), IpHashKeyVersion = fingerprint.Version });
            await db.SaveChangesAsync(ct);
            ct.ThrowIfCancellationRequested();
            commitAttempted = true;
            // An interrupted commit has an uncertain outcome: retain both files for recovery.
            await tx.CommitAsync(CancellationToken.None);
        }
        catch
        {
            if (!commitAttempted && added is not null) await Cleanup(added);
            if (commitAttempted) log.LogWarning("AVATAR_COMMIT_OUTCOME_UNKNOWN_FILES_RETAINED");
            throw;
        }
        if (old is not null) await Cleanup(old);
        return new(200, image is null ? "Đã xóa ảnh đại diện." : "Đã cập nhật ảnh đại diện.");
    }
    private async Task Cleanup(string key)
    {
        try { await store.Delete(key, CancellationToken.None); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { log.LogWarning("AVATAR_PRIVATE_FILE_CLEANUP_DEFERRED"); }
    }
}
