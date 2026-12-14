namespace PetHotel.Infrastructure.Application.Pets;

public sealed record CareEntry(Guid Id, string Type, string Note, string? Mood, string? Medication,
    string? StaffName, DateTime Time, bool Shared);
public sealed record StayPhoto(Guid Id, string? Caption, DateTime Time, bool Shared);
public sealed record IncidentEntry(Guid Id, string Code, string Severity, string Status, string Symptoms,
    string? FirstAid, string Reporter, string? Resolution, DateTime Time, IReadOnlyList<IncidentAction> Actions);
public sealed record IncidentAction(string Kind, string? Target, string? Outcome, string Detail, string StaffName, DateTime Time);
public sealed record StayContact(string Kind, string Name, string Phone);
public sealed record StayCarePage(Guid BookingId, Guid ItemId, string BookingCode, string PetName, string? AssignedStaff,
    bool CanRecord, bool CanFollowIncident, IReadOnlyList<CareEntry> Entries, int Page, int Pages,
    IReadOnlyList<StayPhoto> Photos, IReadOnlyList<IncidentEntry> Incidents,
    IReadOnlyList<PetHotel.Infrastructure.Domain.PetMedicationInstruction> Medications)
{
    public IReadOnlyList<StayContact> Contacts { get; init; } = [];
}
public sealed record StayCareInput(Guid RequestId, string? Type, string? Note, string? Mood, Guid? MedicationId,
    bool MedicationGiven, DateTime? LocalTime, bool Shared);
public sealed record IncidentInput(Guid RequestId, string? Severity, string? Symptoms, string? FirstAid, DateTime? LocalTime);
public sealed record IncidentActionInput(Guid RequestId, string? Kind, string? Target, string? Outcome, string? Detail);
public sealed record WorkQueueItem(Guid BookingId, Guid ItemId, string BookingCode, string PetName,
    DateOnly Arrival, DateOnly Departure, string State, bool Urgent, bool OpenIncident, bool NoCareToday, bool Due);
public sealed record WorkQueuePage(string? Q, string? Filter, int Page, int Pages, int Total, IReadOnlyList<WorkQueueItem> Items);
public sealed record StayNotification(Guid Id, string Title, string Message, string Priority, DateTime Time,
    bool Read, Guid? BookingId, Guid? ItemId)
{
    public Guid? GroomingAppointmentId { get; init; }
    public Guid? SupportRequestId { get; init; }
    public Guid? ReviewSourceId { get; init; }
    public string? ReviewKind { get; init; }
}
public sealed record NotificationPage(int Page, int Pages, int Unread, bool UnreadOnly, IReadOnlyList<StayNotification> Items);

public static class StayCareRules
{
    public static readonly IReadOnlyList<string> CareTypes = ["FEEDING", "WATER", "EXERCISE_PLAY", "HYGIENE_GROOMING", "GENERAL_OBSERVATION", "MEDICATION"];
    public static readonly IReadOnlyList<string> Moods = ["NORMAL", "REDUCED", "REFUSED", "ENERGETIC", "ANXIOUS"];
    public static readonly IReadOnlyList<string> Severities = ["LOW", "MODERATE", "URGENT", "CRITICAL_EMERGENCY"];
    public static readonly IReadOnlyList<string> Actions = ["CALL_OWNER", "CALL_EMERGENCY_CONTACT", "FIRST_AID", "VET_TRANSFER", "STATUS_UPDATE", "RESOLVE"];
    public static readonly IReadOnlyList<string> Outcomes = ["REACHED_CONFIRMED", "NO_ANSWER", "LEFT_MESSAGE"];

    public static bool IsOpen(string status) => status is not ("RESOLVED" or "CLOSED");
    public static bool IsUrgent(string severity) => severity is "URGENT" or "CRITICAL_EMERGENCY";
    public static bool IsContact(string kind) => kind is "CALL_OWNER" or "CALL_EMERGENCY_CONTACT";
    public static string NextIncidentStatus(string current, string action) => action switch
    {
        "RESOLVE" => "RESOLVED",
        "FIRST_AID" or "VET_TRANSFER" or "STATUS_UPDATE" => "IN_TREATMENT",
        _ when IsContact(action) && current == "OPEN" => "CONTACTING_OWNER",
        _ => current
    };
    public static DateTime? EventTime(DateTime? vietnamLocal, DateTimeOffset now, DateTime checkedIn)
    {
        var offset = TimeSpan.FromHours(7);
        if (vietnamLocal is { } local && local.Ticks < offset.Ticks) return null;
        var utc = vietnamLocal is null ? now.UtcDateTime :
            new DateTimeOffset(DateTime.SpecifyKind(vietnamLocal.Value, DateTimeKind.Unspecified), offset).UtcDateTime;
        return utc >= checkedIn && utc <= now.UtcDateTime ? utc : null;
    }
}
