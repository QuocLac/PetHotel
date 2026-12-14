using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.Profiles;

namespace PetHotel.Tests.Integration.Pets;

// These are controller/Razor/real-cookie component doubles, not SQL, production login or persistence proof.
internal sealed class PetComponentFixture : IAsyncDisposable
{
    public AuthHost Host { get; }
    public PetComponentService Service { get; } = new();
    public ComponentAuditInterceptor Audit { get; } = new();
    public PetComponentFixture(string role = "CUSTOMER")
    {
        Host = new AuthHost(s =>
        {
            s.Replace(ServiceDescriptor.Singleton<IPetProfileService>(Service));
            s.Replace(ServiceDescriptor.Singleton<IEmergencyContactService>(Service));
            s.Replace(ServiceDescriptor.Singleton<IPetSupportService>(Service));
            s.Replace(ServiceDescriptor.Singleton<IPetMediaService>(new PetMediaComponentStub(Service)));
            s.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
            s.Replace(ServiceDescriptor.Singleton<IAvatarService>(new AvatarStub()));
            s.Replace(ServiceDescriptor.Singleton<IPersonalProfileService>(new PersonalProfileStub { MissingEmployment = role == "ADMIN" }));
            s.ConfigureDbContext<AppDbContext>(o => o.AddInterceptors(Audit));
        });
        Host.Accounts.User = Host.Accounts.User with { Id = PetComponentService.UserId, Role = role, Name = "Nguyễn Ánh", Stamp = "pet-component-stamp" };
    }
    public ValueTask DisposeAsync() => Host.DisposeAsync();
}
internal sealed class PetMediaComponentStub(PetComponentService pets) : IPetMediaService
{
    public Task<PetResult<PetPhotoPage>> List(PetActor actor,Guid id,int page=1,CancellationToken ct=default) => Task.FromResult(id==PetComponentService.PetId ? PetResult<PetPhotoPage>.Ok(new([],0,1,pets.Version)) : PetResult<PetPhotoPage>.Denied());
    public Task<PetResult<byte[]>> Image(PetActor actor,Guid id,Guid photo,bool thumbnail,CancellationToken ct=default) => Task.FromResult(PetResult<byte[]>.Denied());
    public Task<PetResult<bool>> Upload(PetActor actor,Guid id,string version,IReadOnlyList<PetPhotoUpload> files,string? caption,bool avatar,CancellationToken ct=default) => Task.FromResult(new PetResult<bool>(503));
    public Task<PetResult<bool>> SelectAvatar(PetActor actor,Guid id,Guid? photo,string version,CancellationToken ct=default) => Task.FromResult(new PetResult<bool>(503));
    public Task<PetResult<bool>> Remove(PetActor actor,Guid id,Guid photo,string version,CancellationToken ct=default) => Task.FromResult(new PetResult<bool>(503));
}
internal sealed class ComponentAuditInterceptor : SaveChangesInterceptor
{
    public int Denials { get; private set; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (data.Context is not null)
        {
            var entries = data.Context.ChangeTracker.Entries<PetHotel.Infrastructure.Domain.AuditLog>().ToArray();
            if (entries.Any(x => x.Entity.ActionCode != "AUTHZ_ADMIN_ACCESS_DENIED"))
                throw new InvalidOperationException("Component interceptor suppresses only existing Admin denial audit; no PET writes are allowed.");
            Denials += entries.Length;
            foreach (var entry in entries) entry.State = EntityState.Detached;
        }
        return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(0));
    }
}
internal sealed class PetComponentService : IPetProfileService, IEmergencyContactService, IPetSupportService
{
    public static readonly Guid UserId = Guid.Parse("ae0cf2ec-a04e-4a33-8d34-000000000001");
    public static readonly Guid OwnerId = Guid.Parse("ae0cf2ec-a04e-4a33-8d34-000000000002");
    public static readonly Guid PetId = Guid.Parse("ae0cf2ec-a04e-4a33-8d34-000000000003");
    public static readonly Guid ContactId = Guid.Parse("ae0cf2ec-a04e-4a33-8d34-000000000004");
    public static readonly Guid SecondContactId = Guid.Parse("ae0cf2ec-a04e-4a33-8d34-000000000005");
    public static readonly Guid WorkId = Guid.Parse("ae0cf2ec-a04e-4a33-8d34-000000000006");
    public string Version => Convert.ToBase64String(BitConverter.GetBytes(_version));
    private long _version = 1;
    public int Writes { get; private set; }
    public bool Empty { get; set; }
    public bool FailWrites { get; set; }
    public bool Archived { get; private set; }
    public bool LiveStay { get; set; }
    public PetInput Input { get; private set; } = new("Mây", "DOG", "FEMALE", 6.25m, "Corgi", true, EstimatedAgeMonths: 18, CoatColor: "Vàng trắng", PreferredContactId: ContactId);
    private List<ContactData> _contacts = [new(ContactId, "Người liên hệ mẫu", "Người thân", "0900000001", "0900000002", "Dữ liệu component synthetic", 1, true),
        new(SecondContactId, "Liên hệ dự phòng mẫu", "Bạn", "0900000003", null, null, 1, true)];
    public ContactList Contacts => new(OwnerId, Version, _contacts);
    public PetData Row => new(PetId, OwnerId, "PET-COMPONENT-ONLY", Input.Name!, Input.Species!, Input.Sex!, Input.WeightKg!.Value, Input.Breed,
        Input.IsNeutered, Input.BirthDate, Input.EstimatedAgeMonths, Input.CoatColor, Input.MicrochipNumber, Input.PreferredContactId, !Archived,
        Version, PetRules.Readiness(!Archived, Input.PreferredContactId, _contacts.Any(c => c.Id == Input.PreferredContactId && c.IsActive)), LiveStay,
        _contacts.SingleOrDefault(c => c.Id == Input.PreferredContactId && c.IsActive));
    private bool Can(PetActor a, Guid? owner = null) => a.UserId == UserId && a.Stamp == "pet-component-stamp"
        && (a.Role == "CUSTOMER" && owner is null || a.Role == "ADMIN" && owner == OwnerId && PetRules.Reason(a));
    public Task<PetResult<PetList>> List(PetActor a, bool archived = false, int page = 1, CancellationToken ct = default) =>
        Task.FromResult(a.Role != "CUSTOMER" || !Can(a) ? new PetResult<PetList>(403)
            : PetResult<PetList>.Ok(new(OwnerId, Version, !Empty && archived == Archived ? [Row] : [], !Empty && archived == Archived ? 1 : 0, page, 12)));
    public Task<PetResult<PetDetail>> Detail(PetActor a, Guid id, Guid? ownerId = null, CancellationToken ct = default) =>
        Task.FromResult(Can(a, ownerId) && id == PetId ? PetResult<PetDetail>.Ok(new(Row, Contacts, false)) : PetResult<PetDetail>.Denied());
    private PetResult<PetData> Save(PetActor a, PetInput i, string version, Guid? owner, bool create)
    {
        if (!Can(a, owner)) return new(403);
        if (FailWrites) return new(503, Message: "Component unavailable state.");
        if (version != Version) return PetResult<PetData>.Conflict();
        var errors = PetRules.Validate(i, new(2026, 11, 6));
        if (errors.Count > 0) return new(422, Message: "Vui lòng kiểm tra thông tin.", Errors: errors);
        Writes++; _version++; Empty = false; Input = i;
        return PetResult<PetData>.Ok(Row, create ? "Đã thêm hồ sơ của bé." : "Đã cập nhật hồ sơ.");
    }
    public Task<PetResult<PetData>> Create(PetActor a, PetInput input, string ownerVersion, Guid? ownerId = null, CancellationToken ct = default) => Task.FromResult(Save(a, input, ownerVersion, ownerId, true));
    public Task<PetResult<PetData>> Update(PetActor a, Guid id, PetInput input, string version, Guid? ownerId = null, CancellationToken ct = default) =>
        Task.FromResult(id == PetId ? Save(a, input, version, ownerId, false) : PetResult<PetData>.Denied());
    public Task<PetResult<PetData>> State(PetActor a, Guid id, bool active, string version, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (!Can(a, ownerId) || id != PetId) return Task.FromResult(PetResult<PetData>.Denied());
        if (version != Version) return Task.FromResult(PetResult<PetData>.Conflict());
        if (LiveStay && !active) return Task.FromResult(new PetResult<PetData>(422, Message: "Bé đang lưu trú; chưa thể lưu trữ."));
        Writes++; _version++; Archived = !active; return Task.FromResult(PetResult<PetData>.Ok(Row));
    }
    public Task<PetResult<ContactList>> ListContacts(PetActor a, Guid? ownerId = null, CancellationToken ct = default) =>
        Task.FromResult(Can(a, ownerId) ? PetResult<ContactList>.Ok(Contacts) : PetResult<ContactList>.Denied());
    public Task<PetResult<ContactList>> CreateContact(PetActor a, ContactInput i, string v, Guid? ownerId = null, CancellationToken ct = default) => ContactSave(a, null, i, v, ownerId);
    public Task<PetResult<ContactList>> UpdateContact(PetActor a, Guid id, ContactInput i, string v, Guid? ownerId = null, CancellationToken ct = default) => ContactSave(a, id, i, v, ownerId);
    private Task<PetResult<ContactList>> ContactSave(PetActor a, Guid? id, ContactInput i, string v, Guid? owner)
    {
        if (!Can(a, owner)) return Task.FromResult(PetResult<ContactList>.Denied());
        if (v != Version) return Task.FromResult(PetResult<ContactList>.Conflict());
        var errors = PetRules.Validate(i);
        if (errors.Count > 0) return Task.FromResult(new PetResult<ContactList>(422, Errors: errors));
        if (id is not null && !_contacts.Any(c => c.Id == id)) return Task.FromResult(PetResult<ContactList>.Denied());
        PetRules.Phone(i.PhoneNumber, true, out var phone); PetRules.Phone(i.AlternatePhone, false, out var alt);
        var current = _contacts.SingleOrDefault(c => c.Id == id);
        var row = new ContactData(id ?? Guid.NewGuid(), i.FullName!.Trim(), i.Relationship!.Trim(), phone!, alt, i.Notes, current?.PriorityOrder ?? 3, current?.IsActive ?? true);
        _contacts.RemoveAll(c => c.Id == id); _contacts.Add(row); Writes++; _version++;
        return Task.FromResult(PetResult<ContactList>.Ok(Contacts));
    }
    public Task<PetResult<ContactList>> ContactState(PetActor a, Guid id, bool active, Guid? replacementId, string version, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (!Can(a, ownerId) || !_contacts.Any(c => c.Id == id)) return Task.FromResult(PetResult<ContactList>.Denied());
        if (version != Version) return Task.FromResult(PetResult<ContactList>.Conflict());
        _contacts = _contacts.Select(c => c.Id == id ? c with { IsActive = active } : c).ToList();
        if (!active && Input.PreferredContactId == id) Input = Input with { PreferredContactId = replacementId };
        Writes++; _version++; return Task.FromResult(PetResult<ContactList>.Ok(Contacts));
    }
    public Task<PetResult<ContactList>> Reorder(PetActor a, IReadOnlyList<Guid> order, string version, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (!Can(a, ownerId)) return Task.FromResult(PetResult<ContactList>.Denied());
        if (version != Version) return Task.FromResult(PetResult<ContactList>.Conflict());
        _contacts = _contacts.Select(c => c with { PriorityOrder = order.ToList().IndexOf(c.Id) + 1 }).OrderBy(c => c.PriorityOrder).ToList();
        Writes++; _version++; return Task.FromResult(PetResult<ContactList>.Ok(Contacts));
    }
    public Task<PetResult<PetData>> Preferred(PetActor a, Guid id, Guid? contactId, string petVersion, string ownerVersion, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (id != PetId || !Can(a, ownerId)) return Task.FromResult(PetResult<PetData>.Denied());
        if (petVersion != Version || ownerVersion != Version) return Task.FromResult(PetResult<PetData>.Conflict());
        if (contactId is not null && !_contacts.Any(c => c.Id == contactId && c.IsActive)) return Task.FromResult(new PetResult<PetData>(422));
        Input = Input with { PreferredContactId = contactId }; Writes++; _version++; return Task.FromResult(PetResult<PetData>.Ok(Row));
    }
    public Task<PetResult<PetList>> Search(PetActor a, SupportSearch search, CancellationToken ct = default) =>
        Task.FromResult(a.Role == "ADMIN" && PetRules.Reason(a) ? PetResult<PetList>.Ok(new(OwnerId, Version, [Row], 1, 1, 12)) : new PetResult<PetList>(403));
    private bool Work(PetActor a, string? code, WorkLink work) => a.Role == "STAFF" && PetRules.Reason(a) && code == Row.PetCode && work.Kind == "SUPPORT" && work.Id == WorkId;
    public Task<PetResult<PetData>> Lookup(PetActor a, string? exactCode, WorkLink link, CancellationToken ct = default) =>
        Task.FromResult(Work(a, exactCode, link) ? PetResult<PetData>.Ok(Row with { MicrochipNumber = null, CoatColor = null, BirthDate = null, EstimatedAgeMonths = null }) : PetResult<PetData>.Denied());
    public Task<PetResult<ContactList>> StaffContactVersion(PetActor a, Guid petId, string? exactCode, WorkLink link, CancellationToken ct = default) =>
        Task.FromResult(Work(a, exactCode, link) && petId == PetId ? PetResult<ContactList>.Ok(new(OwnerId, Version, [])) : PetResult<ContactList>.Denied());
    public Task<PetResult<PetData>> CorrectPhone(PetActor a, Guid petId, string? code, WorkLink link, string? phone, string? alternate, string petVersion, string ownerVersion, CancellationToken ct = default)
    {
        if (!Work(a, code, link) || petId != PetId) return Task.FromResult(PetResult<PetData>.Denied());
        if (petVersion != Version || ownerVersion != Version) return Task.FromResult(PetResult<PetData>.Conflict());
        if (!PetRules.Phone(phone, true, out var normalized) || !PetRules.Phone(alternate, false, out var alt)) return Task.FromResult(new PetResult<PetData>(422));
        _contacts = _contacts.Select(c => c.Id == Input.PreferredContactId ? c with { PhoneNumber = normalized!, AlternatePhone = alt } : c).ToList();
        Writes++; _version++; return Task.FromResult(PetResult<PetData>.Ok(Row));
    }
}
