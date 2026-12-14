using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Pets;

public sealed class SqlStayCareService(AppDbContext db, SqlPetCareService care, TimeProvider clock,
    IPetImageProcessor images, IPetMediaStore media, ILogger<SqlStayCareService> logger)
{
    private sealed record Visit(Booking Booking, BookingPetItem Item, Pet Pet, StayRecord Stay)
    {
        public bool Active => Stay.CheckedOutAtUtc is null && Stay.StayStatus == "CHECKED_IN" &&
            Item.StayItemStatus == "CHECKED_IN" && Booking.BookingStatus == "CHECKED_IN";
    }

    private async Task<Visit?> Find(PetActor actor, Guid bookingId, Guid itemId, CancellationToken ct)
    {
        if (actor.Role != "CUSTOMER")
        {
            var assigned = await care.Assigned(actor, bookingId, itemId, ct, includeCheckout: true);
            if (assigned is null) return null;
            var stay = await db.StayRecords.AsNoTracking().SingleOrDefaultAsync(s => s.BookingPetItemId == itemId, ct);
            return stay is null ? null : new(assigned.Booking, assigned.Item, assigned.Pet, stay);
        }
        if (!await care.Authorized(actor, ct)) return null;
        return await (from booking in db.Bookings.AsNoTracking()
            join owner in db.CustomerProfiles.AsNoTracking() on booking.CustomerId equals owner.Id
            join item in db.BookingPetItems.AsNoTracking() on booking.Id equals item.BookingId
            join pet in db.Pets.AsNoTracking() on item.PetId equals pet.Id
            join stay in db.StayRecords.AsNoTracking() on item.Id equals stay.BookingPetItemId
            where owner.UserId == actor.UserId && booking.Id == bookingId && item.Id == itemId &&
                item.CustomerId == owner.Id && pet.CustomerId == owner.Id
            select new Visit(booking, item, pet, stay)).SingleOrDefaultAsync(ct);
    }

    private static IReadOnlyList<PetMedicationInstruction> Instructions(StayRecord stay)
    {
        if (string.IsNullOrWhiteSpace(stay.IntakeCareSnapshotJson)) return [];
        try
        {
            var snapshot = JsonSerializer.Deserialize<AdmissionSnapshot>(stay.IntakeCareSnapshotJson);
            return snapshot is { Schema: 1, MedicationInstructions: not null } ? snapshot.MedicationInstructions : [];
        }
        catch (JsonException) { return []; }
    }

    public async Task<StayCarePage?> Detail(PetActor actor, Guid bookingId, Guid itemId, int page, CancellationToken ct)
    {
        var visit = await Find(actor, bookingId, itemId, ct);
        if (visit is null) return null;
        var customer = actor.Role == "CUSTOMER";
        var entries = db.CareLogs.AsNoTracking().Where(e => e.StayRecordId == visit.Stay.Id &&
            (!customer || e.IsVisibleToCustomer));
        const int size = 20;
        var pages = Math.Max(1, (await entries.CountAsync(ct) - 1) / size + 1);
        page = Math.Clamp(page, 1, pages);
        var notes = await (from entry in entries
            join author in db.Users on entry.PerformedByUserId equals author.Id
            orderby entry.PerformedAtUtc descending, entry.Id
            select new { Entry = entry, Author = customer ? null : author.FullName })
            .Skip((page - 1) * size).Take(size).ToArrayAsync(ct);
        var medication = customer ? [] : Instructions(visit.Stay);
        var timeline = notes.Select(x => new CareEntry(x.Entry.Id, x.Entry.CareType, x.Entry.SummaryNote,
            x.Entry.AppetiteOrMoodLevel, medication.FirstOrDefault(m => m.Id == x.Entry.MedicationInstructionId)?.MedicationName,
            x.Author, x.Entry.PerformedAtUtc, x.Entry.IsVisibleToCustomer)).ToArray();
        var photos = await Media(visit, customer).OrderByDescending(x => x.Attachment.CreatedAtUtc)
            .ThenBy(x => x.Attachment.Id).Select(x => new StayPhoto(x.Attachment.Id, x.Attachment.Caption,
                x.Attachment.CreatedAtUtc, x.Attachment.IsSharedWithOwner)).ToArrayAsync(ct);
        var incidents = customer ? [] : await Incidents(visit.Stay.Id, ct);
        string? staff = null;
        if (!customer && visit.Booking.ResponsibleStaffUserId is { } assignee)
            staff = await db.Users.Where(u => u.Id == assignee).Select(u => u.FullName).SingleOrDefaultAsync(ct);
        if (actor.Role == "ADMIN")
        {
            care.Audit(actor, "CARE_STAY_INSPECTED", "StayRecord", visit.Stay.Id, "Đã mở hồ sơ chăm sóc trong kỳ lưu trú.");
            await db.SaveChangesAsync(ct);
        }
        return new(bookingId, itemId, visit.Booking.BookingCode, visit.Pet.Name, staff,
            actor.Role == "STAFF" && visit.Active, !customer, timeline, page, pages, photos, incidents, medication)
        {
            Contacts = customer ? [] : await Contacts(visit, ct)
        };
    }

    private async Task<IReadOnlyList<StayContact>> Contacts(Visit visit, CancellationToken ct)
    {
        var owner = await (from profile in db.CustomerProfiles.AsNoTracking()
            join user in db.Users.AsNoTracking() on profile.UserId equals user.Id
            where profile.Id == visit.Booking.CustomerId && user.PhoneNumber != null && user.PhoneNumber != ""
            select new StayContact("Chủ nuôi", user.FullName, user.PhoneNumber!)).SingleOrDefaultAsync(ct);
        var emergency = await db.EmergencyContacts.AsNoTracking()
            .Where(c => c.CustomerId == visit.Booking.CustomerId && c.IsActive)
            .OrderByDescending(c => c.Id == visit.Pet.PreferredEmergencyContactId)
            .ThenBy(c => c.PriorityOrder).ThenBy(c => c.Id)
            .Select(c => new StayContact("Liên hệ khẩn cấp", c.FullName, c.PhoneNumber)).ToArrayAsync(ct);
        return owner is null ? emergency : [owner, .. emergency];
    }

    private async Task<IncidentEntry[]> Incidents(Guid stay, CancellationToken ct)
    {
        var items = await (from incident in db.HealthIncidents.AsNoTracking()
            join author in db.Users on incident.ReportedByUserId equals author.Id
            where incident.StayRecordId == stay
            orderby (incident.IncidentStatus == "RESOLVED" || incident.IncidentStatus == "CLOSED"),
                (incident.Severity == "CRITICAL_EMERGENCY" || incident.Severity == "URGENT") descending,
                incident.DetectedAtUtc descending, incident.Id
            select new { Incident = incident, author.FullName }).ToArrayAsync(ct);
        var actions = await (from action in db.HealthIncidentActionLogs.AsNoTracking()
            join incident in db.HealthIncidents on action.HealthIncidentId equals incident.Id
            join author in db.Users on action.PerformedByUserId equals author.Id
            where incident.StayRecordId == stay
            orderby action.PerformedAtUtc, action.Id
            select new { action.HealthIncidentId, Action = new IncidentAction(action.ActionType, action.ContactTargetSnapshot,
                action.ContactOutcome, action.ActionDetail, author.FullName, action.PerformedAtUtc) }).ToArrayAsync(ct);
        var history = actions.ToLookup(x => x.HealthIncidentId, x => x.Action);
        return items.Select(x => new IncidentEntry(x.Incident.Id, x.Incident.IncidentCode, x.Incident.Severity,
            x.Incident.IncidentStatus, x.Incident.SymptomsAndDescription, x.Incident.ImmediateFirstAidTaken,
            x.FullName, x.Incident.ResolutionSummary, x.Incident.DetectedAtUtc, history[x.Incident.Id].ToArray())).ToArray();
    }

    public Task<PetResult<bool>> Record(PetActor actor, Guid bookingId, Guid itemId, StayCareInput input, CancellationToken ct) =>
        care.OperationalWrite(async token =>
        {
            var visit = actor.Role == "STAFF" ? await Find(actor, bookingId, itemId, token) : null;
            if (visit is null) return PetResult<bool>.Denied();
            if (await db.CareLogs.AnyAsync(x => x.Id == input.RequestId && x.StayRecordId == visit.Stay.Id &&
                x.PerformedByUserId == actor.UserId, token)) return PetResult<bool>.Ok(true, "Bản ghi đã được lưu.");
            if (!visit.Active) return ClosedStay();
            var note = PetCarePolicy.Note(input.Note, 1000, true);
            var now = clock.GetUtcNow();
            var time = StayCareRules.EventTime(input.LocalTime, now, visit.Stay.CheckedInAtUtc);
            if (input.RequestId == Guid.Empty || input.Type is not { } type || !StayCareRules.CareTypes.Contains(type) ||
                note is null || time is null || input.Mood is not null && !StayCareRules.Moods.Contains(input.Mood))
                return SqlPetCareService.Invalid("Kiểm tra loại chăm sóc, ghi chú và giờ thực hiện trong thời gian bé lưu trú.");
            if (type == "MEDICATION")
            {
                var day = PetRules.BusinessDay(new DateTimeOffset(time.Value, TimeSpan.Zero));
                var permitted = Instructions(visit.Stay).Any(m => m.Id == input.MedicationId && m.PetId == visit.Pet.Id &&
                    (m.StartDate is null || m.StartDate <= day) && (m.EndDate is null || m.EndDate >= day));
                if (!input.MedicationGiven || !permitted)
                    return SqlPetCareService.Invalid("Chọn đúng thuốc có trong biên nhận và xác nhận đã thực hiện theo hướng dẫn.");
            }
            else if (input.MedicationId is not null || input.MedicationGiven)
                return SqlPetCareService.Invalid("Thông tin thuốc chỉ dùng cho mục Thực hiện thuốc.");
            db.CareLogs.Add(new()
            {
                Id = input.RequestId, StayRecordId = visit.Stay.Id, CareType = type, MedicationInstructionId = input.MedicationId,
                PerformedAtUtc = time.Value, PerformedByUserId = actor.UserId, AppetiteOrMoodLevel = input.Mood,
                SummaryNote = note, IsVisibleToCustomer = input.Shared, CreatedAtUtc = now.UtcDateTime
            });
            if (input.Shared)
                await SqlStayNotifications.Owner(db, visit.Booking, "CARE_SHARED", input.RequestId, itemId,
                    "Có cập nhật chăm sóc mới", "Mở kỳ lưu trú để xem nhật ký của bé.", now.UtcDateTime, token);
            return PetResult<bool>.Ok(true, "Đã lưu nhật ký chăm sóc.");
        }, ct);

    public Task<PetResult<bool>> Report(PetActor actor, Guid bookingId, Guid itemId, IncidentInput input, CancellationToken ct) =>
        care.OperationalWrite(async token =>
        {
            var visit = actor.Role == "STAFF" ? await Find(actor, bookingId, itemId, token) : null;
            if (visit is null) return PetResult<bool>.Denied();
            if (await db.HealthIncidents.AnyAsync(x => x.Id == input.RequestId && x.StayRecordId == visit.Stay.Id &&
                x.ReportedByUserId == actor.UserId, token)) return PetResult<bool>.Ok(true, "Sự cố đã được ghi nhận.");
            if (!visit.Active) return ClosedStay();
            var symptoms = PetCarePolicy.Note(input.Symptoms, 1500, true);
            var firstAid = PetCarePolicy.Note(input.FirstAid, 1000);
            var now = clock.GetUtcNow();
            var time = StayCareRules.EventTime(input.LocalTime, now, visit.Stay.CheckedInAtUtc);
            if (input.RequestId == Guid.Empty || input.Severity is not { } severity || !StayCareRules.Severities.Contains(severity) ||
                symptoms is null || firstAid is null || time is null)
                return SqlPetCareService.Invalid("Kiểm tra mức độ, mô tả biểu hiện và thời điểm phát hiện.");
            db.HealthIncidents.Add(new()
            {
                Id = input.RequestId, StayRecordId = visit.Stay.Id, Severity = severity, IncidentStatus = "OPEN",
                DetectedAtUtc = time.Value, ReportedByUserId = actor.UserId, SymptomsAndDescription = symptoms,
                ImmediateFirstAidTaken = PetRules.Optional(firstAid), CreatedAtUtc = now.UtcDateTime, UpdatedAtUtc = now.UtcDateTime
            });
            if (firstAid.Length > 0)
                db.HealthIncidentActionLogs.Add(new()
                {
                    HealthIncidentId = input.RequestId, ActionType = "FIRST_AID", ActionDetail = firstAid,
                    PerformedAtUtc = time.Value, PerformedByUserId = actor.UserId
                });
            care.Audit(actor, "CARE_INCIDENT_REPORTED", "HealthIncident", input.RequestId, "Đã ghi nhận sự cố trong ca được giao.");
            if (StayCareRules.IsUrgent(severity))
            {
                var admins = await (from user in db.Users join role in db.UserRoles on user.Id equals role.UserId
                    join kind in db.Roles on role.RoleId equals kind.Id
                    where kind.NormalizedName == "ADMIN" && user.AccountStatus == "ACTIVE" && (user.LockoutEnd == null || user.LockoutEnd <= now)
                    select user.Id).Distinct().ToArrayAsync(token);
                foreach (var admin in admins)
                    SqlStayNotifications.Add(db, admin, "STAY_INCIDENT", input.RequestId, bookingId, itemId,
                        "Sự cố sức khỏe cần điều phối", "Mở ca lưu trú để xem thông tin và ghi nhận hướng xử lý.", now.UtcDateTime,
                        severity == "CRITICAL_EMERGENCY" ? "CRITICAL_ALERT" : "HIGH");
            }
            return PetResult<bool>.Ok(true, "Đã tạo hồ sơ sự cố.");
        }, ct);

    public Task<PetResult<bool>> FollowUp(PetActor actor, Guid bookingId, Guid itemId, Guid incidentId,
        IncidentActionInput input, CancellationToken ct) =>
        care.OperationalWrite(async token =>
        {
            var visit = actor.Role == "CUSTOMER" ? null : await Find(actor, bookingId, itemId, token);
            if (visit is null) return PetResult<bool>.Denied();
            var incident = await db.HealthIncidents.SingleOrDefaultAsync(x => x.Id == incidentId && x.StayRecordId == visit.Stay.Id, token);
            if (incident is null) return PetResult<bool>.Denied();
            if (await db.HealthIncidentActionLogs.AnyAsync(x => x.Id == input.RequestId && x.HealthIncidentId == incidentId &&
                x.PerformedByUserId == actor.UserId, token)) return PetResult<bool>.Ok(true, "Diễn biến đã được lưu.");
            if (!StayCareRules.IsOpen(incident.IncidentStatus))
                return new(409, Message: "Sự cố đã giải quyết. Lịch sử xử lý được giữ để đối chiếu.");
            var detail = PetCarePolicy.Note(input.Detail, 1000, true);
            if (input.RequestId == Guid.Empty || input.Kind is not { } kind || !StayCareRules.Actions.Contains(kind) || detail is null)
                return SqlPetCareService.Invalid("Chọn loại diễn biến và ghi nội dung thực tế.");
            var contact = StayCareRules.IsContact(kind);
            var target = PetRules.Text(input.Target, 150, contact);
            if (contact && (target is null || input.Outcome is null || !StayCareRules.Outcomes.Contains(input.Outcome)) ||
                !contact && (input.Outcome is not null || !string.IsNullOrWhiteSpace(input.Target)))
                return SqlPetCareService.Invalid("Với lần liên hệ, nhập người được gọi và kết quả liên hệ.");
            var now = clock.GetUtcNow().UtcDateTime;
            incident.IncidentStatus = StayCareRules.NextIncidentStatus(incident.IncidentStatus, kind);
            incident.UpdatedAtUtc = now;
            if (kind == "CALL_EMERGENCY_CONTACT") incident.EmergencyContactAttempted = true;
            if (kind == "VET_TRANSFER") incident.VetEscalationRequired = true;
            if (kind == "RESOLVE")
            {
                incident.ResolutionSummary = detail;
                incident.ResolvedAtUtc = now;
            }
            db.HealthIncidentActionLogs.Add(new()
            {
                Id = input.RequestId, HealthIncidentId = incidentId, ActionType = kind == "RESOLVE" ? "STATUS_UPDATE" : kind,
                ActionDetail = detail, ContactTargetSnapshot = contact ? target : null, ContactOutcome = input.Outcome,
                PerformedAtUtc = now, PerformedByUserId = actor.UserId
            });
            care.Audit(actor, "CARE_INCIDENT_FOLLOW_UP", "HealthIncident", incidentId, "Đã ghi diễn biến xử lý sự cố.");
            return PetResult<bool>.Ok(true, "Đã lưu diễn biến sự cố.");
        }, ct);

    private sealed class StayAsset
    {
        public required StayMediaAttachment Attachment { get; init; }
        public required MediaAsset Asset { get; init; }
    }

    private IQueryable<StayAsset> Media(Visit visit, bool customer) =>
        from photo in db.StayMediaAttachments.AsNoTracking()
        join asset in db.MediaAssets.AsNoTracking() on photo.MediaAssetId equals asset.Id
        where photo.StayRecordId == visit.Stay.Id && asset.OwnerCustomerId == visit.Pet.CustomerId &&
            asset.AssetCategory == "STAY_CARE_UPDATE" && asset.StorageProvider == "LOCAL" && asset.LifecycleStatus == "ACTIVE" &&
            asset.MediaKind == "IMAGE" && asset.ContentType == "image/jpeg" && asset.DeletedAtUtc == null &&
            (asset.VisibilityScope == "OWNER_AND_STAFF" || asset.VisibilityScope == "STAFF_ONLY") &&
            (!customer || (photo.IsSharedWithOwner && photo.HealthIncidentId == null && asset.VisibilityScope == "OWNER_AND_STAFF" &&
                (photo.CareLogId == null || db.CareLogs.Any(x => x.Id == photo.CareLogId &&
                    x.StayRecordId == photo.StayRecordId && x.IsVisibleToCustomer))))
        select new StayAsset { Attachment = photo, Asset = asset };

    public async Task<PetResult<bool>> Upload(PetActor actor, Guid bookingId, Guid itemId, Guid requestId,
        PetPhotoUpload file, string? caption, bool shared, CancellationToken ct)
    {
        var visit = actor.Role == "STAFF" ? await Find(actor, bookingId, itemId, ct) : null;
        if (visit is null) return PetResult<bool>.Denied();
        if (await AlreadyUploaded(visit, actor, requestId, ct)) return PetResult<bool>.Ok(true, "Ảnh đã được lưu.");
        if (!visit.Active) return ClosedStay();
        var note = PetCarePolicy.Note(caption, 300);
        if (requestId == Guid.Empty || note is null) return SqlPetCareService.Invalid("Chú thích tối đa 300 ký tự.");
        ProcessedPetPhoto photo;
        try { photo = await images.Process(file, ct); }
        catch (AvatarInvalidException e) { return SqlPetCareService.Invalid(e.Message); }
        catch (AvatarBusyException) { return new(503, Message: "Đang xử lý ảnh khác. Vui lòng thử lại."); }
        string? reference = null;
        var committing = false;
        try
        {
            return await care.OperationalWrite(async token =>
            {
                var current = await Find(actor, bookingId, itemId, token);
                if (current is null) return PetResult<bool>.Denied();
                if (await AlreadyUploaded(current, actor, requestId, token)) return PetResult<bool>.Ok(true, "Ảnh đã được lưu.");
                if (!current.Active) return ClosedStay();
                if (await Media(current, false).CountAsync(token) >= 50)
                    return SqlPetCareService.Invalid("Mỗi bé có tối đa 50 ảnh trong một kỳ lưu trú.");
                reference = await media.Write(photo, token);
                var now = clock.GetUtcNow().UtcDateTime;
                var asset = new MediaAsset
                {
                    Id = Guid.NewGuid(), OwnerCustomerId = current.Pet.CustomerId, UploadedByUserId = actor.UserId,
                    AssetCategory = "STAY_CARE_UPDATE", VisibilityScope = shared ? "OWNER_AND_STAFF" : "STAFF_ONLY",
                    MediaKind = "IMAGE", StorageProvider = "LOCAL", StorageObjectKey = reference, OriginalFileName = "stay-photo.jpg",
                    ContentType = "image/jpeg", SizeBytes = photo.Image.Length, Sha256Checksum = Convert.ToHexString(SHA256.HashData(photo.Image)),
                    LifecycleStatus = "ACTIVE", CreatedAtUtc = now
                };
                db.MediaAssets.Add(asset);
                db.StayMediaAttachments.Add(new()
                {
                    Id = requestId, StayRecordId = current.Stay.Id, MediaAssetId = asset.Id,
                    Caption = PetRules.Optional(note), IsSharedWithOwner = shared, CreatedAtUtc = now
                });
                if (shared)
                    await SqlStayNotifications.Owner(db, current.Booking, "STAY_PHOTO_SHARED", requestId, itemId,
                        "Có ảnh mới trong kỳ lưu trú", "Mở kỳ lưu trú để xem ảnh của bé.", now, token);
                return PetResult<bool>.Ok(true, "Đã lưu ảnh cho kỳ lưu trú.");
            }, ct, () => committing = true);
        }
        finally
        {
            if (!committing && reference is not null)
                try { await media.Delete(reference, CancellationToken.None); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                { logger.LogWarning("STAY_MEDIA_FILE_CLEANUP_DEFERRED"); }
        }
    }

    private Task<bool> AlreadyUploaded(Visit visit, PetActor actor, Guid id, CancellationToken ct) =>
        Media(visit, false).AnyAsync(x => x.Attachment.Id == id && x.Asset.UploadedByUserId == actor.UserId, ct);

    public async Task<byte[]?> Photo(PetActor actor, Guid bookingId, Guid itemId, Guid id, bool thumbnail, CancellationToken ct)
    {
        var visit = await Find(actor, bookingId, itemId, ct);
        if (visit is null) return null;
        var key = await Media(visit, actor.Role == "CUSTOMER").Where(x => x.Attachment.Id == id)
            .Select(x => x.Asset.StorageObjectKey).SingleOrDefaultAsync(ct);
        if (key is null) return null;
        if (actor.Role == "ADMIN")
        {
            care.Audit(actor, "CARE_STAY_IMAGE_INSPECTED", "StayMediaAttachment", id, "Đã mở ảnh thuộc kỳ lưu trú.");
            await db.SaveChangesAsync(ct);
        }
        return await media.Read(key, thumbnail, ct);
    }

    private static PetResult<bool> ClosedStay() => new(409, Message: "Chỉ ghi cập nhật khi bé đang lưu trú.");
}
