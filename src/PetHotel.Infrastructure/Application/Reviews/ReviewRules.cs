using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Reviews;

public enum ReviewEligibilityState { NotEligible, Eligible, Submitted, Expired }

public sealed record ReviewEligibility(ReviewEligibilityState State, DateTime? EligibleAtUtc, DateTime? DeadlineUtc)
{
    public bool CanSubmit => State == ReviewEligibilityState.Eligible;
}

/// <summary>Shared rules for review entry points, write commands and invitation scheduling.
/// Inputs must be authoritative, owner-scoped service records; never form data.</summary>
public static class ReviewRules
{
    public const int SubmissionDays = 14;
    public const int EditingDays = 7;
    public const int MaxCommentLength = 1500;
    public const int MaxImages = 5;
    public const int MaxImageBytes = 2 * 1024 * 1024;

    public static DateTime? StayEligibleAt(Booking booking, IReadOnlyCollection<BookingPetItem> items,
        IReadOnlyCollection<StayRecord> stays, bool groomingCustodyOpen)
    {
        if (booking.BookingStatus != "CHECKED_OUT" || booking.ActualCheckOutAtUtc is not { } completed ||
            groomingCustodyOpen || items.Count == 0 ||
            items.Any(i => i.BookingId != booking.Id || i.CustomerId != booking.CustomerId ||
                i.StayItemStatus is not ("CHECKED_OUT" or "CANCELLED")))
            return null;

        var served = items.Where(i => i.StayItemStatus == "CHECKED_OUT").Select(i => i.Id).ToHashSet();
        if (served.Count == 0 || stays.Any(s => !served.Contains(s.BookingPetItemId) ||
            s.StayStatus != "CHECKED_OUT" || s.CheckedOutAtUtc is not { } returned ||
            s.CheckedInAtUtc == default || returned < s.CheckedInAtUtc || returned > completed) ||
            served.Any(id => !stays.Any(s => s.BookingPetItemId == id)))
            return null;

        return completed;
    }

    public static DateTime? GroomingEligibleAt(GroomingAppointment appointment, Booking? parentBooking,
        DateTime? parentEligibleAtUtc)
    {
        if (appointment.Status is not (GroomingStatus.Completed or GroomingStatus.Interrupted) ||
            appointment.HandedOverAtUtc is not { } returned ||
            appointment.CheckedInAtUtc is not { } checkedIn ||
            appointment.WorkEndedAtUtc is not { } ended || ended < checkedIn || returned < ended)
            return null;

        // Intake-only interruptions are excluded. A recorded start event or a completed
        // service line is evidence of actual work, regardless of the amount charged.
        var performed = appointment.StartedAtUtc is { } started && started >= checkedIn && started <= ended &&
            (appointment.Lines.Any(l => l.Status == GroomingLineStatus.Completed) ||
             appointment.Events.Any(e => e.Kind == GroomingEventKind.Started &&
                e.OccurredAtUtc >= checkedIn && e.OccurredAtUtc <= ended));
        if (!performed) return null;

        if (appointment.BookingPetItemId is null && appointment.BookingAddonItemId is null)
            return returned;
        if (appointment.BookingPetItemId is null || appointment.BookingAddonItemId is null ||
            parentBooking is null || parentBooking.CustomerId != appointment.CustomerId ||
            parentBooking.BookingStatus != "CHECKED_OUT" || parentEligibleAtUtc is not { } parentCompleted ||
            parentBooking.ActualCheckOutAtUtc != parentCompleted)
            return null;

        return returned > parentCompleted ? returned : parentCompleted;
    }

    public static ReviewEligibility Evaluate(DateTime? eligibleAtUtc, bool alreadySubmitted, DateTime nowUtc)
    {
        var deadline = eligibleAtUtc?.AddDays(SubmissionDays);
        if (alreadySubmitted) return new(ReviewEligibilityState.Submitted, eligibleAtUtc, deadline);
        if (eligibleAtUtc is not { } start || nowUtc < start)
            return new(ReviewEligibilityState.NotEligible, eligibleAtUtc, deadline);
        return new(nowUtc < deadline!.Value ? ReviewEligibilityState.Eligible : ReviewEligibilityState.Expired,
            eligibleAtUtc, deadline);
    }

    public static bool CanEdit(DateTime firstSubmittedAtUtc, DateTime nowUtc, bool withdrawn) =>
        !withdrawn && nowUtc >= firstSubmittedAtUtc && nowUtc < firstSubmittedAtUtc.AddDays(EditingDays);

    public static bool ValidRating(int rating) => rating is >= 1 and <= 5;
    public static string NormalizeComment(string? comment) => comment?.Trim() ?? string.Empty;
    public static bool ValidComment(string? comment) => NormalizeComment(comment).Length <= MaxCommentLength;
}
