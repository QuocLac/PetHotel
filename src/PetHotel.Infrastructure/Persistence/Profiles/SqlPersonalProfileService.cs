using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Profiles;

public sealed class SqlPersonalProfileService(IServiceScopeFactory scopes, TimeProvider time) : IPersonalProfileService
{
    public async Task<OwnProfile?> Read(ProfileActor actor, CancellationToken ct = default)
    {
        if (actor.Role is not ("CUSTOMER" or "STAFF" or "ADMIN")) return null;
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = time.GetUtcNow();
        // One projection: both version digests and visible data belong to the same SQL snapshot.
        var row = await (from u in db.Users.AsNoTracking()
                         join ur in db.UserRoles on u.Id equals ur.UserId
                         join r in db.Roles on ur.RoleId equals r.Id
                         join p in db.StaffProfiles on u.Id equals p.UserId into personnel
                         from p in personnel.DefaultIfEmpty()
                         where u.Id == actor.Id && u.AccountStatus == "ACTIVE" && (u.LockoutEnd == null || u.LockoutEnd <= now)
                             && r.NormalizedName == actor.Role && db.UserRoles.Count(x => x.UserId == u.Id) == 1
                         select new { u.FullName, u.Email, u.PhoneNumber, u.AccountStatus, u.CreatedAtUtc, u.LastLoginAtUtc,
                             u.SecurityStamp, u.ConcurrencyStamp, HasAvatar = u.AvatarStorageKey != null,
                             ProfileId = (Guid?)p.Id, p.StaffCode, p.JobTitle, p.HiredDate,
                             Duty = (bool?)p.IsActiveDuty, Updated = (DateTime?)p.UpdatedAtUtc }).SingleOrDefaultAsync(ct);
        if (row is null || !AvatarRules.Same(row.SecurityStamp, actor.Stamp)) return null;
        var internalRole = PersonalProfileRules.Internal(actor.Role);
        return new(row.FullName, row.Email ?? "", row.PhoneNumber, actor.Role, row.AccountStatus,
            row.CreatedAtUtc, row.LastLoginAtUtc, row.HasAvatar,
            internalRole && row.ProfileId is not null ? new(row.StaffCode, row.JobTitle, row.HiredDate, row.Duty!.Value) : null,
            PersonalProfileRules.Version(row.ConcurrencyStamp, internalRole ? row.ProfileId : null, internalRole ? row.Updated : null, internalRole ? row.StaffCode : null),
            AvatarRules.Version(row.ConcurrencyStamp));
    }

    public async Task<ProfileResult> Update(ProfileActor actor, PersonalProfileUpdate input, CancellationToken ct = default)
    {
        if (!PersonalProfileRules.Internal(actor.Role)) return new(403, "Bạn không có quyền sửa thông tin này.");
        var name = PersonalProfileRules.Name(input.FullName);
        if (name is null || !PersonalProfileRules.Phone(input.PhoneNumber, out var phone)) return new(422, "Vui lòng kiểm tra họ tên và số điện thoại liên hệ.");
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var commitAttempted = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var acquired = await scope.ServiceProvider.GetRequiredService<IApplicationLockManager>().AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
            if (!acquired.IsAcquired) return new(503, "Hệ thống đang bận. Vui lòng thử lại sau.");
            var u = await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK) WHERE Id={actor.Id}").SingleOrDefaultAsync(ct);
            var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == actor.Id select r.NormalizedName).ToListAsync(ct);
            if (u is null || u.AccountStatus != "ACTIVE" || u.LockoutEnd > time.GetUtcNow() || !AvatarRules.Same(u.SecurityStamp, actor.Stamp)
                || roles.Count != 1 || roles[0] != actor.Role) return new(403, "Phiên đăng nhập không còn hợp lệ.");
            var p = await db.StaffProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == actor.Id, ct);
            if (!AvatarRules.Same(input.ExpectedVersionDigest, PersonalProfileRules.Version(u.ConcurrencyStamp, p?.Id, p?.UpdatedAtUtc, p?.StaffCode)))
                return new(409, "Hồ sơ đã thay đổi. Hãy tải lại để xem và kiểm tra thông tin trước khi lưu.");
            var changed = new List<string>();
            if (!string.Equals(u.FullName, name, StringComparison.Ordinal)) { u.FullName = name; changed.Add("FullName"); }
            if (!string.Equals(u.PhoneNumber, phone, StringComparison.Ordinal))
            {
                var sameNumber = PersonalProfileRules.Phone(u.PhoneNumber, out var previousNumber)
                    && string.Equals(previousNumber, phone, StringComparison.Ordinal);
                u.PhoneNumber = phone;
                if (!sameNumber) u.PhoneNumberConfirmed = false;
                changed.Add("PhoneNumber");
            }
            if (changed.Count == 0) return new(200, "Thông tin đã khớp với hồ sơ hiện tại.");
            u.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
            u.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            var fingerprint = scope.ServiceProvider.GetRequiredService<AuthFingerprint>();
            db.AuditLogs.Add(new AuditLog { OccurredAtUtc = u.UpdatedAtUtc, ActorUserId = actor.Id, ActorType = "USER", ActorRoleSnapshot = roles[0],
                ActionCode = "ACCOUNT_PROFILE_UPDATED", EntityType = "ApplicationUser", EntityId = actor.Id.ToString("D"),
                Summary = "Updated " + string.Join(", ", changed), CorrelationId = actor.Correlation[..Math.Min(64, actor.Correlation.Length)],
                IpAddressHash = fingerprint.Hash(actor.Ip), IpHashKeyVersion = fingerprint.Version });
            await db.SaveChangesAsync(ct);
            ct.ThrowIfCancellationRequested();
            commitAttempted = true;
            await tx.CommitAsync(CancellationToken.None);
            return new(200, "Đã cập nhật thông tin cá nhân.");
        }
        catch (DbUpdateConcurrencyException) when (!commitAttempted) { return new(409, "Hồ sơ đã thay đổi. Hãy tải lại và kiểm tra thông tin."); }
        catch (OperationCanceledException) when (!commitAttempted) { return new(499, "Yêu cầu đã hủy; thay đổi chưa được lưu."); }
        catch (Exception e) when (e is DbUpdateException or SqlException or IOException or OperationCanceledException)
        {
            return new(503, commitAttempted ? "Chưa thể xác nhận kết quả lưu. Hãy tải lại hồ sơ để kiểm tra trước khi thử lại."
                : "Tạm thời chưa thể lưu thông tin. Vui lòng thử lại sau.");
        }
    }
}
