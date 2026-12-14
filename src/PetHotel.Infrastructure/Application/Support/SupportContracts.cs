namespace PetHotel.Infrastructure.Application.Support;

public sealed record SupportActor(Guid? UserId, string Role, string Stamp, string Binding, string? IpHash = null, string? IpKey = null)
{
    public bool Guest => UserId is null && Role == "ANONYMOUS";
}
public sealed record SupportIntent(Guid OperationId, Guid? ActorId, string Role, string Binding, string Action,
    Guid RootId, string Version, string PurposeCode, string PurposeVersion, DateTimeOffset Expires);
public sealed record SupportForm(string Intent, string Version, string? Name = null, string? Phone = null, string? Email = null);
public sealed record SupportSubmission(string? ContactName, string? ContactPhone, string? ContactEmail,
    string? PreferredChannel, string? TopicSummary, bool PurposeAcknowledged);
public sealed record SupportChange(string Action, Guid? StaffUserId = null, string? ReasonCode = null, string? Note = null);
public sealed record SupportReceipt(Guid Id, string Code, string Channel, DateTime CreatedAt);
public sealed record SupportRow(Guid Id, string Code, string Name, string Topic, string Channel, string Status,
    DateTime CreatedAt, string? Assignee, bool Assigned)
{
    public int UnreadMessages { get; init; }
    public bool HasConversation { get; init; }
}
public sealed record SupportDetail(SupportRow Row, string Phone, string? Email, string? InternalNote,
    DateTime? ResolvedAt, DateTime? ClosedAt, string Version);
public sealed record SupportFilter(string? Status = null, Guid? Assignee = null, string? Code = null, int Page = 1, int Size = 20);
public sealed record SupportPage(IReadOnlyList<SupportRow> Rows, int Total, SupportFilter Filter);
public sealed record SupportStaff(Guid UserId, string Name);
public sealed record SupportResult<T>(int Status, T? Value = default, string? Message = null,
    IReadOnlyDictionary<string, string>? Errors = null, bool CommitUnknown = false)
{
    public bool Success => Status is >= 200 and < 400;
}
public interface ISupportService
{
    Task<SupportResult<SupportForm>> Form(SupportActor actor, string action, Guid root, CancellationToken ct = default);
    Task<SupportResult<SupportPage>> List(SupportActor actor, SupportFilter filter, CancellationToken ct = default);
    Task<SupportResult<SupportDetail>> Detail(SupportActor actor, Guid id, CancellationToken ct = default);
    Task<SupportResult<IReadOnlyList<SupportStaff>>> Staff(SupportActor actor, CancellationToken ct = default);
    Task<SupportResult<SupportReceipt>> Create(SupportActor actor, SupportSubmission input, string intent, CancellationToken ct = default);
    Task<SupportResult<SupportReceipt>> CreateLive(SupportActor actor, string? message, bool acknowledged, string intent, CancellationToken ct = default)
        => Task.FromResult(new SupportResult<SupportReceipt>(403));
    Task<SupportResult<SupportReceipt>> Change(SupportActor actor, Guid id, SupportChange input, string intent, CancellationToken ct = default);
}
public interface ISupportCommitObserver { Task Observe(string point, CancellationToken ct); }
public sealed class SupportCommitObserver : ISupportCommitObserver
{ public Task Observe(string point, CancellationToken ct) => Task.CompletedTask; }
public interface ISupportCodeGenerator { string Next(); }
public sealed class SupportCodeGenerator : ISupportCodeGenerator { public string Next() => SupportRules.NewCode(); }
