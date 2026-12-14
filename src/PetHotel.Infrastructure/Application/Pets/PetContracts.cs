namespace PetHotel.Infrastructure.Application.Pets;

public sealed record PetActor(Guid UserId, string Stamp, string Role, string Correlation, string? Reason = null);
public sealed record PetInput(string? Name, string? Species, string? Sex, decimal? WeightKg,
    string? Breed = null, bool? IsNeutered = null, DateOnly? BirthDate = null, int? EstimatedAgeMonths = null,
    string? CoatColor = null, string? MicrochipNumber = null, Guid? PreferredContactId = null);
public sealed record ContactInput(string? FullName, string? Relationship, string? PhoneNumber, string? AlternatePhone = null, string? Notes = null);
public sealed record PetData(Guid Id, Guid OwnerId, string PetCode, string Name, string Species, string Sex, decimal WeightKg,
    string? Breed, bool? IsNeutered, DateOnly? BirthDate, int? EstimatedAgeMonths, string? CoatColor, string? MicrochipNumber,
    Guid? PreferredContactId, bool IsActive, string Version, string Readiness, bool HasActiveStay, ContactData? PreferredContact, Guid? AvatarMediaAssetId = null);
public sealed record ContactData(Guid Id, string FullName, string Relationship, string PhoneNumber, string? AlternatePhone,
    string? Notes, int PriorityOrder, bool IsActive);
public sealed record ContactList(Guid OwnerId, string Version, IReadOnlyList<ContactData> Items);
public sealed record PetList(Guid OwnerId, string OwnerVersion, IReadOnlyList<PetData> Items, int Total, int Page, int PageSize);
public sealed record PetDetail(PetData Pet, ContactList Contacts, bool DuplicateName);
public sealed record SupportSearch(string? Query, int Page = 1);
public sealed record WorkLink(string? Kind, Guid? Id);
public sealed record PetResult<T>(int Status, T? Data = default, string? Message = null,
    IReadOnlyDictionary<string, string>? Errors = null)
{
    public bool Success => Status is >= 200 and < 300;
    public static PetResult<T> Ok(T data, string? message = null) => new(200, data, message);
    public static PetResult<T> Denied() => new(404, Message: "Không tìm thấy hồ sơ hoặc bạn không có quyền truy cập.");
    public static PetResult<T> Conflict() => new(409, Message: "Hồ sơ đã thay đổi. Hãy xem thông tin hiện tại trước khi gửi lại; dữ liệu bạn nhập vẫn được giữ.");
}

public interface IPetProfileService
{
    Task<PetResult<PetList>> List(PetActor actor, bool archived = false, int page = 1, CancellationToken ct = default);
    Task<PetResult<PetDetail>> Detail(PetActor actor, Guid petId, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<PetData>> Create(PetActor actor, PetInput input, string ownerVersion, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<PetData>> Update(PetActor actor, Guid petId, PetInput input, string version, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<PetData>> State(PetActor actor, Guid petId, bool active, string version, Guid? ownerId = null, CancellationToken ct = default);
}
public interface IEmergencyContactService
{
    Task<PetResult<ContactList>> ListContacts(PetActor actor, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<ContactList>> CreateContact(PetActor actor, ContactInput input, string version, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<ContactList>> UpdateContact(PetActor actor, Guid contactId, ContactInput input, string version, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<ContactList>> ContactState(PetActor actor, Guid contactId, bool active, Guid? replacementId, string version, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<ContactList>> Reorder(PetActor actor, IReadOnlyList<Guid> order, string version, Guid? ownerId = null, CancellationToken ct = default);
    Task<PetResult<PetData>> Preferred(PetActor actor, Guid petId, Guid? contactId, string petVersion, string ownerVersion,
        Guid? ownerId = null, CancellationToken ct = default);
}
public interface IPetSupportService
{
    Task<PetResult<PetList>> Search(PetActor actor, SupportSearch search, CancellationToken ct = default);
    Task<PetResult<PetData>> Lookup(PetActor actor, string? exactCode, WorkLink link, CancellationToken ct = default);
    Task<PetResult<PetData>> CorrectPhone(PetActor actor, Guid petId, string? exactCode, WorkLink link,
        string? phone, string? alternatePhone, string petVersion, string ownerVersion, CancellationToken ct = default);
    Task<PetResult<ContactList>> StaffContactVersion(PetActor actor, Guid petId, string? exactCode, WorkLink link, CancellationToken ct = default);
}

// A transaction-bound, no-op production observer. Tests can fail after SQL flush and before commit.
// It cannot select a database, bypass authorization, or change an operation's whitelist.
public interface IPetCommitObserver { Task AfterFlush(CancellationToken ct); }
public sealed class PetCommitObserver : IPetCommitObserver
{
    public Task AfterFlush(CancellationToken ct) => Task.CompletedTask;
}
public interface IPetCodeGenerator { string Next(); }
public sealed class PetCodeGenerator : IPetCodeGenerator
{
    public string Next() => "PET-" + Guid.NewGuid().ToString("N")[..24].ToUpperInvariant();
}
