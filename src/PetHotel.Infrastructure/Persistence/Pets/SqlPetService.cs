using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Pets;

public sealed class SqlPetService(IServiceScopeFactory scopes, TimeProvider time, IPetCommitObserver observer)
    : IPetProfileService, IEmergencyContactService, IPetSupportService
{
    private const string StayNotice = "Đã lưu. Bé đang lưu trú; thông tin liên hệ dùng chung đã thay đổi. Hãy báo cho nhân viên chăm sóc.";

    private async Task<bool> Authorized(AppDbContext db, PetActor actor, bool locked, CancellationToken ct)
    {
        if (actor.UserId == Guid.Empty || actor.Role is not ("CUSTOMER" or "STAFF" or "ADMIN")) return false;
        if (actor.Role != "CUSTOMER" && !PetRules.Reason(actor)) return false;
        var users = locked ? db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH (UPDLOCK,HOLDLOCK) WHERE Id={actor.UserId}") : db.Users.AsNoTracking();
        var user = await users.SingleOrDefaultAsync(x => x.Id == actor.UserId, ct);
        if (user is null || user.AccountStatus != "ACTIVE" || user.LockoutEnd > time.GetUtcNow() || !PetRules.SameStamp(user.SecurityStamp, actor.Stamp)) return false;
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == actor.UserId select r.NormalizedName).ToListAsync(ct);
        return roles.Count == 1 && roles[0] == actor.Role;
    }
    private static async Task<CustomerProfile?> Owner(AppDbContext db, PetActor actor, Guid? ownerId, bool locked, CancellationToken ct)
    {
        if (actor.Role == "STAFF" || actor.Role == "ADMIN" && ownerId is null || actor.Role == "CUSTOMER" && ownerId is not null) return null;
        var rows = locked ? db.CustomerProfiles.FromSqlRaw("SELECT * FROM dbo.CustomerProfile WITH (UPDLOCK,HOLDLOCK)") : db.CustomerProfiles.AsNoTracking();
        return actor.Role == "CUSTOMER" ? await rows.SingleOrDefaultAsync(p => p.UserId == actor.UserId, ct) : await rows.SingleOrDefaultAsync(p => p.Id == ownerId, ct);
    }
    private async Task<PetResult<T>> Transaction<T>(PetActor actor, Guid? ownerId,
        Func<AppDbContext, CustomerProfile, CancellationToken, Task<PetResult<T>>> operation, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(actor.Reason) && !PetRules.Reason(actor)) return new(422, Message: "Lý do tối đa 500 ký tự, không chứa ký tự điều khiển.");
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        bool commitAttempted = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await Authorized(db, actor, true, ct)) return new(403, Message: "Phiên đăng nhập không còn hợp lệ hoặc thiếu lý do hỗ trợ.");
            var owner = await Owner(db, actor, ownerId, true, ct);
            if (owner is null) return PetResult<T>.Denied();
            var result = await operation(db, owner, ct);
            if (!result.Success) return result;
            await db.SaveChangesAsync(ct);
            await observer.AfterFlush(ct);
            ct.ThrowIfCancellationRequested();
            commitAttempted = true;
            await tx.CommitAsync(CancellationToken.None);
            return result;
        }
        catch (DbUpdateConcurrencyException) when (!commitAttempted) { return PetResult<T>.Conflict(); }
        catch (OperationCanceledException) when (!commitAttempted) { return new(499, Message: "Yêu cầu đã hủy; thay đổi chưa được lưu."); }
        catch (Exception e) when (e is SqlException or DbUpdateException or IOException or TimeoutException or OperationCanceledException)
        { return new(503, Message: commitAttempted ? "Chưa xác nhận được kết quả. Hãy tải lại để kiểm tra trước khi gửi lại." : "Tạm thời chưa thể xử lý hồ sơ. Vui lòng thử lại sau."); }
        finally { db.ChangeTracker.Clear(); }
    }
    private void Audit(AppDbContext db, PetActor actor, string action, string entity, Guid id, string summary)
    {
        db.AuditLogs.Add(new AuditLog { OccurredAtUtc = time.GetUtcNow().UtcDateTime, ActorUserId = actor.UserId,
            ActorType = "USER", ActorRoleSnapshot = actor.Role, ActionCode = action, EntityType = entity, EntityId = id.ToString("D"),
            Summary = summary, Reason = PetRules.Optional(actor.Reason), CorrelationId = actor.Correlation[..Math.Min(actor.Correlation.Length, 64)] });
    }
    private static ContactData Contact(EmergencyContact c, bool minimal = false) => new(c.Id, c.FullName, c.Relationship, c.PhoneNumber, c.AlternatePhone, minimal ? null : c.Notes, c.PriorityOrder, c.IsActive);
    private static async Task<ContactList> Contacts(AppDbContext db, CustomerProfile owner, CancellationToken ct)
    {
        var rows = await db.EmergencyContacts.AsNoTracking().Where(x => x.CustomerId == owner.Id)
            .OrderByDescending(x => x.IsActive).ThenBy(x => x.PriorityOrder).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        return new(owner.Id, PetRules.Version(owner.RowVersion), rows.Select(x => Contact(x)).ToArray());
    }
    private static IQueryable<StayRecord> Stays(AppDbContext db, Guid petId) =>
        from s in db.StayRecords join i in db.BookingPetItems on s.BookingPetItemId equals i.Id where i.PetId == petId select s;
    private static Task<bool> ActiveStay(AppDbContext db, Guid petId, CancellationToken ct) =>
        Stays(db, petId).AnyAsync(s => s.CheckedOutAtUtc == null || s.StayStatus == "CHECKED_IN" || s.SettlementConfirmedAtCheckout != true, ct);
    private static async Task<bool> Live(AppDbContext db, Guid petId, CancellationToken ct) =>
        await (from i in db.BookingPetItems join b in db.Bookings on i.BookingId equals b.Id
               where i.PetId == petId && (b.BookingStatus == "PENDING" || b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN") select i.Id).AnyAsync(ct)
        || await ActiveStay(db, petId, ct);
    private static async Task<bool> ValidContact(AppDbContext db, Guid owner, Guid? contact, CancellationToken ct) =>
        contact is null || await db.EmergencyContacts.AnyAsync(x => x.Id == contact && x.CustomerId == owner && x.IsActive, ct);
    private static async Task<PetData> Data(AppDbContext db, Pet pet, CancellationToken ct, bool minimal = false)
    {
        var contact = pet.PreferredEmergencyContactId is { } id ? await db.EmergencyContacts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.CustomerId == pet.CustomerId && c.IsActive, ct) : null;
        return new(pet.Id, pet.CustomerId, pet.PetCode, pet.Name, pet.Species, pet.Sex, pet.WeightKg,
            minimal ? null : pet.Breed, minimal ? null : pet.IsNeutered, minimal ? null : pet.BirthDate, minimal ? null : pet.EstimatedAgeMonths,
            minimal ? null : pet.CoatColor, minimal ? null : pet.MicrochipNumber, pet.PreferredEmergencyContactId, pet.IsActive,
            PetRules.Version(pet.RowVersion), PetRules.Readiness(pet.IsActive, pet.PreferredEmergencyContactId, contact is not null),
            await ActiveStay(db, pet.Id, ct), contact is null ? null : Contact(contact, minimal), minimal ? null : pet.AvatarMediaAssetId);
    }
    private static PetResult<T> Invalid<T>(IReadOnlyDictionary<string, string> errors) => new(422, Message: "Vui lòng kiểm tra thông tin đã nhập.", Errors: errors);
    private static PetResult<T> Blocked<T>(string message) => new(422, Message: message);
    private void Touch(AppDbContext db, CustomerProfile owner)
    {
        owner.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
        // Force a real UPDATE even under a frozen clock or within the same datetime2(3) tick.
        db.Entry(owner).Property(x => x.UpdatedAtUtc).IsModified = true;
    }

    public async Task<PetResult<PetList>> List(PetActor actor, bool archived = false, int page = 1, CancellationToken ct = default)
    {
        if (actor.Role != "CUSTOMER") return new(403);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await Authorized(db, actor, false, ct)) return new(403);
        var owner = await Owner(db, actor, null, false, ct);
        if (owner is null) return new(503, Message: "Hồ sơ khách hàng chưa sẵn sàng. Vui lòng liên hệ MyPet để được hỗ trợ.");
        page = Math.Clamp(page, 1, 10000);
        var query = db.Pets.AsNoTracking().Where(x => x.CustomerId == owner.Id && x.IsActive == !archived);
        var total = await query.CountAsync(ct);
        var pets = await query.OrderBy(x => x.Name).ThenBy(x => x.Id).Skip((page - 1) * 12).Take(12).ToListAsync(ct);
        var items = new List<PetData>();
        foreach (var pet in pets) items.Add(await Data(db, pet, ct));
        return PetResult<PetList>.Ok(new(owner.Id, PetRules.Version(owner.RowVersion), items, total, page, 12));
    }
    public async Task<PetResult<PetDetail>> Detail(PetActor actor, Guid petId, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (actor.Role == "ADMIN") return await Transaction(actor, ownerId, async (db, owner, token) =>
        {
            var pet = await db.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId && p.CustomerId == owner.Id, token);
            if (pet is null) return PetResult<PetDetail>.Denied();
            Audit(db, actor, "PET_SUPPORT_VIEWED", "Pet", pet.Id, "Viewed PET support fields.");
            return await DetailData(db, owner, pet, token);
        }, ct);
        if (actor.Role != "CUSTOMER" || ownerId is not null) return new(403);
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await Authorized(context, actor, false, ct)) return new(403);
        var own = await Owner(context, actor, null, false, ct);
        var found = own is null ? null : await context.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId && p.CustomerId == own.Id, ct);
        return found is null ? PetResult<PetDetail>.Denied() : await DetailData(context, own!, found, ct);
    }
    private static async Task<PetResult<PetDetail>> DetailData(AppDbContext db, CustomerProfile owner, Pet pet, CancellationToken ct) =>
        PetResult<PetDetail>.Ok(new(await Data(db, pet, ct), await Contacts(db, owner, ct),
            await db.Pets.AnyAsync(x => x.CustomerId == owner.Id && x.Id != pet.Id && x.NormalizedName == pet.NormalizedName, ct)));

    public async Task<PetResult<PetData>> Create(PetActor actor, PetInput input, string ownerVersion, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (actor.Role is not ("CUSTOMER" or "ADMIN")) return new(403);
        var errors = PetRules.Validate(input, PetRules.BusinessDay(time.GetUtcNow()));
        if (errors.Count > 0) return Invalid<PetData>(errors);
        return await Transaction(actor, ownerId, async (db, owner, token) =>
        {
            if (!PetRules.SameVersion(ownerVersion, owner.RowVersion)) return PetResult<PetData>.Conflict();
            if (!await ValidContact(db, owner.Id, input.PreferredContactId, token))
                return Blocked<PetData>("Chọn người liên hệ đang hoạt động thuộc hồ sơ của bạn.");
            var now = time.GetUtcNow().UtcDateTime;
            var pet = new Pet { CustomerId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now, IsActive = true };
            Apply(pet, input);
            db.Pets.Add(pet);
            Touch(db, owner);
            Audit(db, actor, "PET_CREATED", "Pet", pet.Id, "Created pet profile using approved fields.");
            await db.SaveChangesAsync(token);
            return PetResult<PetData>.Ok(await Data(db, pet, token), await db.Pets.AnyAsync(p =>
                p.CustomerId == owner.Id && p.Id != pet.Id && p.NormalizedName == pet.NormalizedName, token)
                ? "Đã lưu. Có bé cùng tên trong hồ sơ; bạn có thể phân biệt bằng mã thú cưng." : "Đã thêm hồ sơ của bé.");
        }, ct);
    }

    private static void Apply(Pet pet, PetInput input)
    {
        pet.Name = input.Name!.Trim(); pet.NormalizedName = PetRules.NormalizedName(pet.Name); pet.Species = input.Species!;
        pet.Sex = input.Sex!; pet.WeightKg = input.WeightKg!.Value; pet.Breed = PetRules.Optional(input.Breed);
        pet.IsNeutered = input.IsNeutered; pet.BirthDate = input.BirthDate; pet.EstimatedAgeMonths = input.EstimatedAgeMonths;
        pet.CoatColor = PetRules.Optional(input.CoatColor); pet.MicrochipNumber = PetRules.Optional(input.MicrochipNumber);
        pet.PreferredEmergencyContactId = input.PreferredContactId;
    }
    public Task<PetResult<PetData>> Update(PetActor actor, Guid petId, PetInput input, string version, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (actor.Role is not ("CUSTOMER" or "ADMIN")) return Task.FromResult(new PetResult<PetData>(403));
        var errors = PetRules.Validate(input, PetRules.BusinessDay(time.GetUtcNow()));
        if (errors.Count > 0) return Task.FromResult(Invalid<PetData>(errors));
        return Transaction(actor, ownerId, async (db, owner, token) =>
        {
            var pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == petId && p.CustomerId == owner.Id, token);
            if (pet is null) return PetResult<PetData>.Denied();
            if (!PetRules.SameVersion(version, pet.RowVersion)) return PetResult<PetData>.Conflict();
            if (!pet.IsActive) return Blocked<PetData>("Hồ sơ đã lưu trữ. Hãy khôi phục trước khi chỉnh sửa.");
            if (await ActiveStay(db, pet.Id, token)) return Blocked<PetData>("Bé đang có kỳ lưu trú chưa hoàn tất. Chỉ có thể cập nhật liên hệ bằng thao tác riêng, kèm lý do.");
            if (!await ValidContact(db, owner.Id, input.PreferredContactId, token)) return Blocked<PetData>("Người liên hệ phải đang hoạt động và thuộc cùng chủ.");
            Apply(pet, input); pet.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
            Audit(db, actor, "PET_UPDATED", "Pet", pet.Id, "Updated approved pet identity, physical and preference fields.");
            await db.SaveChangesAsync(token);
            return PetResult<PetData>.Ok(await Data(db, pet, token), "Đã cập nhật hồ sơ của bé.");
        }, ct);
    }
    public Task<PetResult<PetData>> State(PetActor actor, Guid petId, bool active, string version, Guid? ownerId = null, CancellationToken ct = default) =>
        Transaction(actor, ownerId, async (db, owner, token) =>
        {
            var pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == petId && p.CustomerId == owner.Id, token);
            if (pet is null) return PetResult<PetData>.Denied();
            if (!PetRules.SameVersion(version, pet.RowVersion)) return PetResult<PetData>.Conflict();
            if (pet.IsActive == active) return Blocked<PetData>("Trạng thái đã thay đổi. Hãy tải lại hồ sơ.");
            if (!active && await Live(db, pet.Id, token)) return Blocked<PetData>("Chưa thể lưu trữ: bé còn đặt phòng hoặc kỳ lưu trú chưa hoàn tất.");
            pet.IsActive = active; pet.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
            Audit(db, actor, active ? "PET_RESTORED" : "PET_ARCHIVED", "Pet", pet.Id, active ? "Restored retained pet profile." : "Archived pet profile; history retained.");
            await db.SaveChangesAsync(token);
            return PetResult<PetData>.Ok(await Data(db, pet, token), active ? "Đã khôi phục hồ sơ." : "Đã lưu trữ hồ sơ. Lịch sử vẫn được giữ.");
        }, ct);

    public async Task<PetResult<ContactList>> ListContacts(PetActor actor, Guid? ownerId = null, CancellationToken ct = default)
    {
        if (actor.Role == "ADMIN") return await Transaction(actor, ownerId, async (db, owner, token) =>
        {
            Audit(db, actor, "PET_CONTACTS_VIEWED", "CustomerProfile", owner.Id, "Viewed identified owner's contact list for support.");
            return PetResult<ContactList>.Ok(await Contacts(db, owner, token));
        }, ct);
        if (actor.Role != "CUSTOMER" || ownerId is not null) return new(403);
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await Authorized(context, actor, false, ct)) return new(403);
        var own = await Owner(context, actor, null, false, ct);
        return own is null ? new(503, Message: "Hồ sơ khách hàng chưa sẵn sàng. Vui lòng liên hệ MyPet.") : PetResult<ContactList>.Ok(await Contacts(context, own, ct));
    }
    public Task<PetResult<ContactList>> CreateContact(PetActor actor, ContactInput input, string version, Guid? ownerId = null, CancellationToken ct = default) =>
        WriteContact(actor, null, input, version, ownerId, ct);
    public Task<PetResult<ContactList>> UpdateContact(PetActor actor, Guid contactId, ContactInput input, string version, Guid? ownerId = null, CancellationToken ct = default) =>
        WriteContact(actor, contactId, input, version, ownerId, ct);
    private Task<PetResult<ContactList>> WriteContact(PetActor actor, Guid? id, ContactInput input, string version, Guid? ownerId, CancellationToken ct)
    {
        if (actor.Role is not ("CUSTOMER" or "ADMIN")) return Task.FromResult(new PetResult<ContactList>(403));
        var errors = PetRules.Validate(input);
        if (errors.Count > 0) return Task.FromResult(Invalid<ContactList>(errors));
        return Transaction(actor, ownerId, async (db, owner, token) =>
        {
            if (!PetRules.SameVersion(version, owner.RowVersion)) return PetResult<ContactList>.Conflict();
            EmergencyContact? contact;
            var now = time.GetUtcNow().UtcDateTime;
            if (id is null)
            {
                var max = await db.EmergencyContacts.Where(x => x.CustomerId == owner.Id).Select(x => (int?)x.PriorityOrder).MaxAsync(token) ?? 0;
                if (max == int.MaxValue) return Blocked<ContactList>("Hãy sắp xếp lại danh sách trước khi thêm liên hệ.");
                contact = new() { CustomerId = owner.Id, IsActive = true, PriorityOrder = max + 1, CreatedAtUtc = now };
                db.EmergencyContacts.Add(contact);
            }
            else contact = await db.EmergencyContacts.SingleOrDefaultAsync(x => x.Id == id && x.CustomerId == owner.Id, token);
            if (contact is null) return PetResult<ContactList>.Denied();
            var linked = await db.Pets.Where(p => p.CustomerId == owner.Id && p.PreferredEmergencyContactId == contact.Id).ToListAsync(token);
            bool liveStay = false;
            foreach (var pet in linked) liveStay |= await ActiveStay(db, pet.Id, token);
            if (liveStay && !PetRules.Reason(actor)) return Blocked<ContactList>("Bé đang lưu trú. Cần nêu lý do thay đổi liên hệ và báo cho nhân viên.");
            if (liveStay && (contact.FullName != input.FullName!.Trim() || contact.Relationship != input.Relationship!.Trim() || contact.Notes != PetRules.Optional(input.Notes)))
                return Blocked<ContactList>("Trong kỳ lưu trú chỉ sửa số liên hệ; hãy giữ nguyên họ tên, mối quan hệ và ghi chú.");
            PetRules.Phone(input.PhoneNumber, true, out var phone); PetRules.Phone(input.AlternatePhone, false, out var alternate);
            contact.FullName = input.FullName!.Trim(); contact.Relationship = input.Relationship!.Trim(); contact.PhoneNumber = phone!;
            contact.AlternatePhone = alternate; contact.Notes = PetRules.Optional(input.Notes); contact.UpdatedAtUtc = now;
            Touch(db, owner);
            Audit(db, actor, id is null ? "CONTACT_CREATED" : "CONTACT_UPDATED", "EmergencyContact", contact.Id, "Updated approved shared-contact fields; no contact values recorded.");
            await db.SaveChangesAsync(token);
            return PetResult<ContactList>.Ok(await Contacts(db, owner, token), liveStay ? StayNotice : "Đã lưu người liên hệ. Thay đổi dùng chung cho các bé có liên quan.");
        }, ct);
    }
    public Task<PetResult<ContactList>> ContactState(PetActor actor, Guid contactId, bool active, Guid? replacementId, string version, Guid? ownerId = null, CancellationToken ct = default) =>
        Transaction(actor, ownerId, async (db, owner, token) =>
        {
            if (!PetRules.SameVersion(version, owner.RowVersion)) return PetResult<ContactList>.Conflict();
            var contact = await db.EmergencyContacts.SingleOrDefaultAsync(x => x.Id == contactId && x.CustomerId == owner.Id, token);
            if (contact is null) return PetResult<ContactList>.Denied();
            if (contact.IsActive == active) return Blocked<ContactList>("Trạng thái đã thay đổi. Hãy tải lại danh sách.");
            if (active && replacementId is not null) return Blocked<ContactList>("Khôi phục liên hệ không thay đổi người ưu tiên.");
            if (!active && replacementId is not null && (replacementId == contactId || !await ValidContact(db, owner.Id, replacementId, token)))
                return Blocked<ContactList>("Người thay thế phải là liên hệ khác đang hoạt động của cùng chủ.");
            var pets = await db.Pets.Where(p => p.CustomerId == owner.Id && p.PreferredEmergencyContactId == contactId).OrderBy(p => p.Id).ToListAsync(token);
            bool live = false;
            if (!active)
            {
                foreach (var pet in pets) live |= await Live(db, pet.Id, token);
                if (live && (replacementId is null || !PetRules.Reason(actor))) return Blocked<ContactList>("Liên hệ đang dùng cho đặt phòng/lưu trú. Hãy chọn liên hệ thay thế đang hoạt động và nêu lý do trong cùng thao tác.");
                foreach (var pet in pets) { pet.PreferredEmergencyContactId = replacementId; pet.UpdatedAtUtc = time.GetUtcNow().UtcDateTime; }
            }
            contact.IsActive = active; contact.UpdatedAtUtc = time.GetUtcNow().UtcDateTime; Touch(db, owner);
            Audit(db, actor, active ? "CONTACT_REACTIVATED" : "CONTACT_DEACTIVATED", "EmergencyContact", contact.Id,
                "Changed contact state and affected preferences atomically; no automatic replacement.");
            await db.SaveChangesAsync(token);
            return PetResult<ContactList>.Ok(await Contacts(db, owner, token), live ? StayNotice : "Đã cập nhật trạng thái người liên hệ.");
        }, ct);
    public Task<PetResult<ContactList>> Reorder(PetActor actor, IReadOnlyList<Guid> order, string version, Guid? ownerId = null, CancellationToken ct = default) =>
        Transaction(actor, ownerId, async (db, owner, token) =>
        {
            if (!PetRules.SameVersion(version, owner.RowVersion)) return PetResult<ContactList>.Conflict();
            var contacts = await db.EmergencyContacts.Where(x => x.CustomerId == owner.Id && x.IsActive).ToListAsync(token);
            if (order.Count != contacts.Count || order.Distinct().Count() != order.Count || order.Any(id => contacts.All(x => x.Id != id)))
                return Blocked<ContactList>("Danh sách thứ tự phải gồm đúng một lần mỗi liên hệ đang hoạt động.");
            for (int i = 0; i < order.Count; i++) { var contact = contacts.Single(x => x.Id == order[i]); contact.PriorityOrder = i + 1; contact.UpdatedAtUtc = time.GetUtcNow().UtcDateTime; }
            Touch(db, owner); Audit(db, actor, "CONTACT_REORDERED", "CustomerProfile", owner.Id, "Normalized active contact order to contiguous priorities.");
            await db.SaveChangesAsync(token);
            return PetResult<ContactList>.Ok(await Contacts(db, owner, token), "Đã sắp xếp người liên hệ.");
        }, ct);
    public Task<PetResult<PetData>> Preferred(PetActor actor, Guid petId, Guid? contactId, string petVersion, string ownerVersion, Guid? ownerId = null, CancellationToken ct = default) =>
        Transaction(actor, ownerId, async (db, owner, token) =>
        {
            if (!PetRules.SameVersion(ownerVersion, owner.RowVersion)) return PetResult<PetData>.Conflict();
            var pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == petId && p.CustomerId == owner.Id, token);
            if (pet is null) return PetResult<PetData>.Denied();
            if (!PetRules.SameVersion(petVersion, pet.RowVersion)) return PetResult<PetData>.Conflict();
            if (!pet.IsActive) return Blocked<PetData>("Hồ sơ đã lưu trữ và chỉ có thể xem.");
            if (!await ValidContact(db, owner.Id, contactId, token)) return Blocked<PetData>("Người liên hệ phải đang hoạt động và thuộc cùng chủ.");
            var stay = await ActiveStay(db, pet.Id, token);
            if (stay && (contactId is null || !PetRules.Reason(actor))) return Blocked<PetData>("Bé đang lưu trú. Cần chọn liên hệ thay thế đang hoạt động và nêu lý do.");
            pet.PreferredEmergencyContactId = contactId; pet.UpdatedAtUtc = time.GetUtcNow().UtcDateTime; Touch(db, owner);
            Audit(db, actor, "PREFERENCE_CHANGED", "Pet", pet.Id, "Changed preferred emergency contact explicitly; no pickup authority granted.");
            await db.SaveChangesAsync(token);
            return PetResult<PetData>.Ok(await Data(db, pet, token), stay ? StayNotice : "Đã cập nhật người liên hệ ưu tiên.");
        }, ct);

    public async Task<PetResult<PetList>> Search(PetActor actor, SupportSearch search, CancellationToken ct = default)
    {
        if (actor.Role != "ADMIN" || !PetRules.Reason(actor)) return new(403);
        var queryText = PetRules.Text(search.Query, 150, true);
        if (queryText is null) return Blocked<PetList>("Nhập mã thú cưng, tên bé hoặc tên chủ cần hỗ trợ.");
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        bool commitAttempted = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await Authorized(db, actor, true, ct)) return new(403);
            var query = from p in db.Pets.AsNoTracking() join c in db.CustomerProfiles on p.CustomerId equals c.Id join u in db.Users on c.UserId equals u.Id
                    where p.PetCode == queryText || p.Name.Contains(queryText) || u.FullName.Contains(queryText) select p;
        var page = Math.Clamp(search.Page, 1, 10000);
        var total = await query.CountAsync(ct);
        var pets = await query.OrderBy(p => p.PetCode).Skip((page - 1) * 12).Take(12).ToListAsync(ct);
        var items = new List<PetData>();
        foreach (var pet in pets) items.Add(await Data(db, pet, ct, true));
        Audit(db, actor, "PET_SUPPORT_SEARCHED", "ApplicationUser", actor.UserId, "Performed bounded PET support search; search text omitted.");
        await db.SaveChangesAsync(ct); await observer.AfterFlush(ct); ct.ThrowIfCancellationRequested(); commitAttempted = true; await tx.CommitAsync(CancellationToken.None);
        return PetResult<PetList>.Ok(new(Guid.Empty, "", items, total, page, 12));
        }
        catch (OperationCanceledException) when (!commitAttempted) { return new(499, Message: "Yêu cầu đã hủy; dữ liệu hỗ trợ chưa được trả về."); }
        catch (Exception e) when (e is SqlException or DbUpdateException or IOException or TimeoutException or OperationCanceledException)
        { return new(503, Message: "Tạm thời chưa thể tra cứu an toàn. Vui lòng thử lại sau."); }
        finally { db.ChangeTracker.Clear(); }
    }
    internal static async Task<bool> Work(AppDbContext db, PetActor actor, Pet pet, WorkLink link, CancellationToken ct)
    {
        if (link.Id is null || link.Id == Guid.Empty || !pet.IsActive) return false;
        return link.Kind switch
        {
            "BOOKING" => await (from b in db.Bookings join i in db.BookingPetItems on b.Id equals i.BookingId
                where b.Id == link.Id && b.CustomerId == pet.CustomerId && i.PetId == pet.Id &&
                    (b.ResponsibleStaffUserId ?? b.ReviewedByUserId) == actor.UserId &&
                    (b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN") select b.Id).AnyAsync(ct),
            "STAY" => await Stays(db, pet.Id).AnyAsync(s => s.Id == link.Id && s.CheckedInByUserId == actor.UserId && s.CheckedOutAtUtc == null, ct),
            "SUPPORT" => await db.SupportRequests.AnyAsync(s => !s.TicketCode.StartsWith("HLP-") && s.Id == link.Id && s.CustomerId == pet.CustomerId && s.AssignedStaffUserId == actor.UserId && (s.Status == "OPEN" || s.Status == "IN_PROGRESS"), ct),
            _ => false
        };
    }
    private async Task<PetResult<T>> StaffOperation<T>(PetActor actor, Guid? petId, string? exactCode, WorkLink link,
        Func<AppDbContext, CustomerProfile, Pet, CancellationToken, Task<PetResult<T>>> action, CancellationToken ct)
    {
        if (actor.Role != "STAFF" || !PetRules.Reason(actor) || !PetRules.ExactCode(exactCode)) return new(404, Message: "Không có hồ sơ trong phạm vi công việc hợp lệ.");
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        bool commitAttempted = false;
        try
        {
            // Discovery is outside the serializable transaction: never hold a Pet read lock
            // while waiting for its owner row. Ownership is immutable and rechecked below.
            var candidate = await db.Pets.AsNoTracking().SingleOrDefaultAsync(x => x.PetCode == exactCode && (petId == null || x.Id == petId), ct);
            if (candidate is null || !string.Equals(candidate.PetCode, exactCode, StringComparison.OrdinalIgnoreCase)) return PetResult<T>.Denied();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await Authorized(db, actor, true, ct)) return new(403);
            var owner = await db.CustomerProfiles.FromSqlInterpolated($"SELECT * FROM dbo.CustomerProfile WITH(UPDLOCK,HOLDLOCK) WHERE Id={candidate.CustomerId}").SingleAsync(ct);
            var pet = await db.Pets.SingleAsync(p => p.Id == candidate.Id, ct);
            if (pet.CustomerId != owner.Id || !string.Equals(pet.PetCode, exactCode, StringComparison.OrdinalIgnoreCase)) return PetResult<T>.Denied();
            if (!await Work(db, actor, pet, link, ct)) return PetResult<T>.Denied();
            var result = await action(db, owner, pet, ct);
            if (!result.Success) return result;
            await db.SaveChangesAsync(ct); await observer.AfterFlush(ct); ct.ThrowIfCancellationRequested();
            commitAttempted = true; await tx.CommitAsync(CancellationToken.None);
            return result;
        }
        catch (DbUpdateConcurrencyException) when (!commitAttempted) { return PetResult<T>.Conflict(); }
        catch (OperationCanceledException) when (!commitAttempted) { return new(499, Message: "Yêu cầu đã hủy; thay đổi chưa được lưu."); }
        catch (Exception e) when (e is SqlException or DbUpdateException or IOException or TimeoutException or OperationCanceledException)
        { return new(503, Message: commitAttempted ? "Hãy tra cứu lại để kiểm tra kết quả trước khi gửi lại." : "Tạm thời chưa thể truy cập hồ sơ. Vui lòng thử lại sau."); }
        finally { db.ChangeTracker.Clear(); }
    }
    public Task<PetResult<PetData>> Lookup(PetActor actor, string? exactCode, WorkLink link, CancellationToken ct = default) =>
        StaffOperation(actor, null, exactCode, link, async (db, owner, pet, token) =>
        {
            Audit(db, actor, "PET_STAFF_VIEWED", "Pet", pet.Id, "Viewed minimal PET data through a verified current work link.");
            return PetResult<PetData>.Ok(await Data(db, pet, token, true));
        }, ct);
    public Task<PetResult<ContactList>> StaffContactVersion(PetActor actor, Guid petId, string? exactCode, WorkLink link, CancellationToken ct = default) =>
        StaffOperation(actor, petId, exactCode, link, (db, owner, pet, token) =>
        {
            Audit(db, actor, "PET_STAFF_VERSION_READ", "Pet", pet.Id, "Read owner-list concurrency version in verified work scope; no contact list disclosed.");
            return Task.FromResult(PetResult<ContactList>.Ok(new(owner.Id, PetRules.Version(owner.RowVersion), [])));
        }, ct);
    public Task<PetResult<PetData>> CorrectPhone(PetActor actor, Guid petId, string? exactCode, WorkLink link, string? phone, string? alternatePhone,
        string petVersion, string ownerVersion, CancellationToken ct = default)
    {
        if (!PetRules.Phone(phone, true, out var normalized) || !PetRules.Phone(alternatePhone, false, out var alternate))
            return Task.FromResult(Blocked<PetData>("Số liên hệ gồm 8–15 chữ số, có thể bắt đầu bằng +."));
        return StaffOperation(actor, petId, exactCode, link, async (db, owner, pet, token) =>
        {
            if (!PetRules.SameVersion(petVersion, pet.RowVersion) || !PetRules.SameVersion(ownerVersion, owner.RowVersion)) return PetResult<PetData>.Conflict();
            var contact = await db.EmergencyContacts.SingleOrDefaultAsync(c => c.Id == pet.PreferredEmergencyContactId && c.CustomerId == owner.Id && c.IsActive, token);
            if (contact is null) return Blocked<PetData>("Chưa có liên hệ ưu tiên hợp lệ. Hãy nhờ chủ hoặc quản trị viên chọn liên hệ.");
            contact.PhoneNumber = normalized!; contact.AlternatePhone = alternate; contact.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
            Touch(db, owner); Audit(db, actor, "CONTACT_PHONE_CORRECTED", "EmergencyContact", contact.Id, "Corrected preferred shared-contact phone fields only through verified current work link.");
            await db.SaveChangesAsync(token);
            return PetResult<PetData>.Ok(await Data(db, pet, token, true), "Đã sửa số liên hệ dùng chung. Hãy báo cho nhân viên đang chăm sóc bé.");
        }, ct);
    }
}
