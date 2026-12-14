using PetHotel.Infrastructure.Application.Auth;
namespace PetHotel.Infrastructure.Application.Admin;

public sealed record AdminActor(Guid Id, string Stamp, string Ip, string Correlation);
public sealed record StaffCreation(string? FullName, string? Email, string? PhoneNumber, string? Role,
    string? StaffCode, string? JobTitle, DateOnly? HiredDate, string? InitialPassword);
public sealed record AdminMutation(Guid TargetId, string Action, string? Reason = null,
    string? NewRole = null, string? JobTitle = null, bool IsActiveDuty = true, string? ExpectedVersion = null);
public sealed record AdminResult(int Status, string Message, Guid? TargetId = null);
public sealed record UserSearch(string? Q = null, string? Role = null, string? Status = null, int Page = 1, int PageSize = 25);
public sealed record AuditSearch(DateTime? FromUtc = null, DateTime? ToUtc = null, string? ActionCode = null,
    string? EntityType = null, Guid? ActorUserId = null, string? ActorEmail = null, string? EntityId = null, int Page = 1, int PageSize = 25);
public sealed record PageData<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
public sealed record AdminUser(Guid Id, string FullName, string Email, string? PhoneNumber, string Role,
    string Status, DateTime CreatedAtUtc, DateTime? LastLoginAtUtc, DateTimeOffset? LockoutEnd,
    int AccessFailedCount, DateTime? DeactivatedAtUtc, Guid? ProfileId, string? StaffCode,
    string? JobTitle, bool? IsActiveDuty, DateOnly? HiredDate, Guid? CreatedByUserId,
    bool HasCustomerProfile, string Version, bool HasAvatar = false);
public sealed record AdminAudit(long Id, DateTime OccurredAtUtc, Guid? ActorUserId, string? ActorRoleSnapshot,
    string ActionCode, string EntityType, string EntityId, string Summary, string? Reason, string? CorrelationId);
public interface IAdminService
{
    Task<bool> IsAdmin(AdminActor actor, CancellationToken ct = default);
    Task<PageData<AdminUser>> Users(AdminActor actor, UserSearch search, CancellationToken ct = default);
    Task<AdminUser?> Detail(AdminActor actor, Guid id, CancellationToken ct = default);
    Task<PageData<AdminAudit>> Audits(AdminActor actor, AuditSearch search, CancellationToken ct = default);
    Task<AdminResult> Create(AdminActor actor, StaffCreation input, CancellationToken ct = default);
    Task<AdminResult> Mutate(AdminActor actor, AdminMutation input, CancellationToken ct = default);
}
public sealed class AdminDeniedException : Exception;
public static class AdminRules
{
    public static bool Internal(string? role) => role is "STAFF" or "ADMIN";
    public static bool Reason(string? reason) => reason?.Trim().Length is >= 10 and <= 500;
    public static bool LastAdmin(string role, string status, int activeAdmins, string action, string? newRole) =>
        role != "ADMIN" || status != "ACTIVE" || activeAdmins > 1 ||
        !(action is "Lock" or "Deactivate" || action == "ChangeRole" && newRole != "ADMIN");
    public static bool ValidSearch(UserSearch s) => s.Page >= 1 && s.Page <= 1000000 && s.PageSize is >= 1 and <= 100 &&
        (string.IsNullOrEmpty(s.Role) || s.Role is "CUSTOMER" or "STAFF" or "ADMIN") &&
        (string.IsNullOrEmpty(s.Status) || s.Status is "ACTIVE" or "LOCKED" or "DEACTIVATED") && (s.Q?.Length ?? 0) <= 254;
    public static string? Validate(StaffCreation i) =>
        i.FullName?.Trim().Length is not (>= 1 and <= 150) ? "Vui lòng nhập họ tên, tối đa 150 ký tự." :
        Credentials.Email(i.Email) is null ? "Địa chỉ email chưa hợp lệ." :
        !Internal(i.Role) ? "Vai trò nội bộ chưa hợp lệ." :
        i.JobTitle?.Trim().Length > 100 ? "Chức danh không được vượt quá 100 ký tự." :
        i.PhoneNumber?.Trim().Length > 20 ? "Số điện thoại không được vượt quá 20 ký tự." :
        !Credentials.Strong(i.InitialPassword) ? "Mật khẩu cần từ 8 đến 128 ký tự, có chữ hoa, chữ thường và chữ số." : null;
}
