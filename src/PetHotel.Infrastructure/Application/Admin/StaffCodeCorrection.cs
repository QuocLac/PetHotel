namespace PetHotel.Infrastructure.Application.Admin;

/// <summary>
/// BD-01B: normal profile update must not change StaffCode. This separate
/// administrative correction is the only supported StaffCode mutation.
/// </summary>
public static class StaffCodeCorrectionRules
{
    public static string? NormalizeCode(string? value)
    {
        var code = value?.Trim();
        return code is { Length: >= 1 and <= 32 } && !code.Any(char.IsControl)
            ? code : null;
    }

    public static string? NormalizeReason(string? value)
    {
        var reason = value?.Trim();
        return reason is { Length: >= 10 and <= 500 } ? reason : null;
    }

    public static bool IsNoOp(string existing, string proposed) =>
        string.Equals(existing, proposed, StringComparison.Ordinal);

    public static bool IsStale(string current, string expected) =>
        !string.Equals(current, expected, StringComparison.Ordinal);
}

public enum StaffCodeCorrectionOutcome
{
    Updated,
    Forbidden,
    NotFound,
    Terminal,
    InvalidCode,
    InvalidReason,
    Stale,
    Duplicate,
    NoChange,
    Unavailable,
    Cancelled,
    ContractFailure
}

public sealed record StaffCodeCorrectionPreview(
    StaffCodeCorrectionOutcome Outcome,
    Guid TargetUserId = default,
    string? FullName = null,
    string? CurrentCode = null,
    string? AccountStatus = null);

public sealed record StaffCodeCorrectionRequest(
    Guid ActorUserId,
    string CookieSecurityStamp,
    Guid TargetUserId,
    string? ExpectedStaffCode,
    string? NewStaffCode,
    string? Reason,
    string IpAddress,
    string CorrelationId);

public interface IStaffCodeCorrectionService
{
    Task<StaffCodeCorrectionPreview> PreviewAsync(
        Guid actorUserId, string cookieSecurityStamp, Guid targetUserId,
        CancellationToken cancellationToken = default);

    Task<StaffCodeCorrectionOutcome> CorrectAsync(
        StaffCodeCorrectionRequest request, CancellationToken cancellationToken = default);
}
