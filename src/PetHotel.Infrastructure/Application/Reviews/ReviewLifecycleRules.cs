namespace PetHotel.Infrastructure.Application.Reviews;

/// <summary>Post-moderation policy. APPROVED_PUBLIC is the existing storage code for
/// visible content, not evidence of a manual approval. Historical statuses are preserved.</summary>
public static class ReviewLifecycleRules
{
    public const string Pending = "PENDING"; // historical only
    public const string PublicStatus = "APPROVED_PUBLIC";
    public const string Hidden = "REJECTED_HIDDEN";
    public static bool ValidReason(string? reason) => reason?.Trim().Length is > 0 and <= 500;
    public static bool ValidTitle(string? title) => (title?.Trim().Length ?? 0) <= 150;
    public static bool IsHiddenAfterEdit(string previousStatus) => previousStatus == Hidden;
    public static bool CanChangeVisibility(int latest, int expected, string status, bool withdrawn, bool hide) =>
        !withdrawn && latest >= 0 && latest == expected && status == (hide ? PublicStatus : Hidden);
}
