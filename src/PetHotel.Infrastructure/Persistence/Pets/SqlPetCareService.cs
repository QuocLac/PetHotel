using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Pets;

public sealed class SqlPetCareService(AppDbContext db, SqlServerApplicationLockManager locks, TimeProvider clock,
    IOptions<PetCarePolicy> policy, IPetImageProcessor imageProcessor, IPetMediaStore media)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateOnly Today => PetRules.BusinessDay(clock.GetUtcNow());

    internal async Task<bool> Authorized(PetActor actor, CancellationToken ct)
    {
        if (actor.UserId == Guid.Empty || actor.Role is not ("CUSTOMER" or "STAFF" or "ADMIN")) return false;
        if (actor.Role == "ADMIN" && !PetRules.Reason(actor)) return false;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actor.UserId, ct);
        if (user is null || user.AccountStatus != "ACTIVE" || user.LockoutEnd > clock.GetUtcNow() ||
            !PetRules.SameStamp(user.SecurityStamp, actor.Stamp)) return false;

        var roles = await (from ur in db.UserRoles
            join role in db.Roles on ur.RoleId equals role.Id
            where ur.UserId == actor.UserId
            select role.NormalizedName).ToArrayAsync(ct);
        return roles.Length == 1 && roles[0] == actor.Role &&
            (actor.Role != "STAFF" || await db.StaffProfiles.AnyAsync(s => s.UserId == actor.UserId && s.IsActiveDuty, ct));
    }

    internal record Work(Booking Booking, BookingPetItem Item, Pet Pet);

    internal async Task<Work?> Assigned(PetActor actor, Guid bookingId, Guid itemId, CancellationToken ct, bool includeCheckout = false)
    {
        if (actor.Role is not ("STAFF" or "ADMIN") || !await Authorized(actor, ct)) return null;
        return await (from booking in db.Bookings.AsNoTracking()
            join item in db.BookingPetItems.AsNoTracking() on booking.Id equals item.BookingId
            join pet in db.Pets.AsNoTracking() on item.PetId equals pet.Id
            where booking.Id == bookingId && item.Id == itemId && item.CustomerId == pet.CustomerId &&
                booking.CustomerId == item.CustomerId &&
                (actor.Role == "ADMIN" || booking.ResponsibleStaffUserId == actor.UserId &&
                    ((booking.BookingStatus == "CONFIRMED" || booking.BookingStatus == "CHECKED_IN") &&
                     (item.StayItemStatus == "ALLOCATED" || item.StayItemStatus == "CHECKED_IN") ||
                     includeCheckout && (booking.BookingStatus == "CHECKED_IN" || booking.BookingStatus == "CHECKED_OUT") &&
                     item.StayItemStatus == "CHECKED_OUT"))
            select new Work(booking, item, pet)).SingleOrDefaultAsync(ct);
    }

    private async Task<Pet?> Owned(PetActor actor, Guid petId, CancellationToken ct)
    {
        if (actor.Role != "CUSTOMER" || !await Authorized(actor, ct)) return null;
        return await (from pet in db.Pets.AsNoTracking()
            join owner in db.CustomerProfiles.AsNoTracking() on pet.CustomerId equals owner.Id
            where pet.Id == petId && owner.UserId == actor.UserId
            select pet).SingleOrDefaultAsync(ct);
    }

    private IQueryable<MediaAsset> CertificateAssets(Guid ownerId) => db.MediaAssets.AsNoTracking().Where(a =>
        a.OwnerCustomerId == ownerId && a.AssetCategory == "VACCINE_CERTIFICATE" && a.VisibilityScope == "OWNER_AND_STAFF" &&
        a.LifecycleStatus == "ACTIVE" && a.DeletedAtUtc == null && a.StorageProvider == "LOCAL" &&
        a.MediaKind == "IMAGE" && a.ContentType == "image/jpeg");

    internal async Task<PetCareView> Read(Pet pet, CancellationToken ct)
    {
        var profile = await db.PetHealthProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.PetId == pet.Id, ct);
        var medications = await db.PetMedicationInstructions.AsNoTracking().Where(x => x.PetId == pet.Id)
            .OrderByDescending(x => x.IsActive).ThenBy(x => x.MedicationName).ThenBy(x => x.Id).ToArrayAsync(ct);
        var vaccinations = await db.PetVaccinations.AsNoTracking().Where(x => x.PetId == pet.Id)
            .OrderByDescending(x => x.AdministeredDate).ThenBy(x => x.Id).ToArrayAsync(ct);
        var ids = vaccinations.Select(v => v.CertificateMediaAssetId).OfType<Guid>().Distinct().ToArray();
        var available = await CertificateAssets(pet.CustomerId).Where(a => ids.Contains(a.Id)).Select(a => a.Id).ToArrayAsync(ct);
        return new(pet, profile, medications, vaccinations, available.ToHashSet(), policy.Value.ForSpecies(pet.Species));
    }

    public async Task<PetResult<PetCareView>> Customer(PetActor actor, Guid petId, CancellationToken ct)
    {
        var pet = await Owned(actor, petId, ct);
        return pet is null ? PetResult<PetCareView>.Denied() : PetResult<PetCareView>.Ok(await Read(pet, ct));
    }

    public Task<PetResult<bool>> SaveProfile(PetActor actor, Guid petId, CareProfileInput input, CancellationToken ct) =>
        WriteOwner(actor, petId, async (pet, token) =>
        {
            var feeding = PetCarePolicy.Note(input.FeedingScheduleNote, 1000, true);
            var allergies = PetCarePolicy.Note(input.Allergies, 1000);
            var conditions = PetCarePolicy.Note(input.MedicalConditions, 1000);
            var behavior = PetCarePolicy.Note(input.BehavioralNotes, 1000);
            var special = PetCarePolicy.Note(input.SpecialCareInstructions, 1000);
            var clinic = PetRules.Text(input.VetClinicName, 150);
            if (feeding is null || allergies is null || conditions is null || behavior is null || special is null ||
                clinic is null || !PetRules.Phone(input.VetPhone, false, out var phone))
                return Invalid("Nhập lịch ăn, kiểm tra độ dài của các ghi chú và số điện thoại phòng khám.");

            var profile = await db.PetHealthProfiles.SingleOrDefaultAsync(x => x.PetId == pet.Id, token);
            if (input.Version != (profile?.UpdatedAtUtc.Ticks ?? 0)) return PetResult<bool>.Conflict();
            if (profile is null)
            {
                profile = new() { PetId = pet.Id };
                db.PetHealthProfiles.Add(profile);
            }

            profile.FeedingScheduleNote = feeding;
            profile.Allergies = PetRules.Optional(allergies);
            profile.MedicalConditions = PetRules.Optional(conditions);
            profile.BehavioralNotes = PetRules.Optional(behavior);
            profile.SpecialCareInstructions = PetRules.Optional(special);
            profile.VetClinicName = PetRules.Optional(clinic);
            profile.VetPhone = phone;
            profile.UpdatedByUserId = actor.UserId;
            profile.UpdatedAtUtc = NextVersion(profile.UpdatedAtUtc);
            Audit(actor, "PET_CARE_SAVED", "Pet", pet.Id, "Đã cập nhật hồ sơ chăm sóc.");
            return PetResult<bool>.Ok(true, "Đã lưu hồ sơ chăm sóc.");
        }, ct);

    public Task<PetResult<bool>> SaveMedication(PetActor actor, Guid petId, Guid? medicationId, MedicationInput input, CancellationToken ct) =>
        WriteOwner(actor, petId, async (pet, token) =>
        {
            var name = PetRules.Text(input.MedicationName, 150, true);
            var dosage = PetRules.Text(input.Dosage, 100, true);
            var timing = PetRules.Text(input.FrequencyAndTiming, 150, true);
            var notes = PetCarePolicy.Note(input.Notes, 500);
            if (name is null || dosage is null || timing is null || notes is null || input.EndDate < input.StartDate ||
                input.AdministrationRoute is not ("ORAL" or "TOPICAL" or "EYE_DROPS" or "EAR_DROPS" or "OTHER"))
                return Invalid("Nhập tên thuốc, liều, lịch dùng, cách dùng và kiểm tra lại khoảng ngày.");

            var medication = await db.PetMedicationInstructions.SingleOrDefaultAsync(x => x.PetId == pet.Id && x.Id == medicationId, token);
            if (medicationId.HasValue && medication is null) return PetResult<bool>.Denied();
            if (input.Version != (medication?.UpdatedAtUtc.Ticks ?? 0)) return PetResult<bool>.Conflict();
            if (medication is null)
            {
                medication = new() { Id = Guid.NewGuid(), PetId = pet.Id, CreatedAtUtc = Now };
                db.PetMedicationInstructions.Add(medication);
            }
            else if (!medication.IsActive) return PetResult<bool>.Conflict();

            medication.MedicationName = name;
            medication.Dosage = dosage;
            medication.FrequencyAndTiming = timing;
            medication.AdministrationRoute = input.AdministrationRoute;
            medication.StartDate = input.StartDate;
            medication.EndDate = input.EndDate;
            medication.Notes = PetRules.Optional(notes);
            medication.UpdatedAtUtc = NextVersion(medication.UpdatedAtUtc);
            Audit(actor, "PET_MEDICATION_SAVED", "PetMedicationInstruction", medication.Id, "Đã lưu hướng dẫn thuốc.");
            return PetResult<bool>.Ok(true, "Đã lưu hướng dẫn thuốc.");
        }, ct);

    public Task<PetResult<bool>> StopMedication(PetActor actor, Guid petId, Guid medicationId, long version, CancellationToken ct) =>
        WriteOwner(actor, petId, async (pet, token) =>
        {
            var medication = await db.PetMedicationInstructions.SingleOrDefaultAsync(x => x.PetId == pet.Id && x.Id == medicationId, token);
            if (medication is null) return PetResult<bool>.Denied();
            if (!medication.IsActive) return PetResult<bool>.Ok(true, "Hướng dẫn đã ngừng sử dụng.");
            if (version != medication.UpdatedAtUtc.Ticks) return PetResult<bool>.Conflict();
            medication.IsActive = false;
            medication.UpdatedAtUtc = NextVersion(medication.UpdatedAtUtc);
            Audit(actor, "PET_MEDICATION_STOPPED", "PetMedicationInstruction", medication.Id, "Đã ngừng hướng dẫn thuốc.");
            return PetResult<bool>.Ok(true, "Đã ngừng hướng dẫn thuốc.");
        }, ct);

    public async Task<PetResult<bool>> SaveVaccine(PetActor actor, Guid petId, Guid? vaccineId, VaccineInput input,
        PetPhotoUpload? upload, CancellationToken ct)
    {
        var type = PetCarePolicy.VaccineCode(input.VaccineTypeCode);
        var name = PetRules.Text(input.VaccineName, 150, true);
        var clinic = PetRules.Text(input.ClinicOrVetName, 150);
        var lot = PetRules.Text(input.BatchOrLotNumber, 80);
        if (type is null || name is null || clinic is null || lot is null ||
            input.AdministeredDate is null || input.AdministeredDate > Today || input.ExpiresOnDate < input.AdministeredDate)
            return Invalid("Kiểm tra loại vaccine, tên mũi, ngày tiêm và ngày hết hạn.");

        ProcessedPetPhoto? processed = null;
        if (upload is not null)
        {
            var pet = await Owned(actor, petId, ct);
            if (pet is not { IsActive: true }) return PetResult<bool>.Denied();
            try { processed = await imageProcessor.Process(upload, ct); }
            catch (AvatarInvalidException e) { return Invalid(e.Message); }
            catch (AvatarBusyException) { return new(503, Message: "Đang xử lý ảnh khác. Vui lòng thử lại."); }
        }

        string? newReference = null;
        bool commitAttempted = false;
        try
        {
            return await WriteOwner(actor, petId, async (pet, token) =>
            {
                var vaccine = await db.PetVaccinations.SingleOrDefaultAsync(x => x.PetId == pet.Id && x.Id == vaccineId, token);
                if (vaccineId.HasValue && vaccine is null) return PetResult<bool>.Denied();
                if (input.Version != (vaccine?.UpdatedAtUtc.Ticks ?? 0)) return PetResult<bool>.Conflict();
                if (vaccine?.VerificationStatus == "VERIFIED")
                    return new(409, Message: "Mũi đã xác minh được giữ lịch sử. Hãy thêm mũi mới nếu cần bổ sung.");

                if (vaccine is null)
                {
                    vaccine = new() { Id = Guid.NewGuid(), PetId = pet.Id, CreatedAtUtc = Now };
                    db.PetVaccinations.Add(vaccine);
                }

                if (processed is not null)
                {
                    newReference = await media.Write(processed, token);
                    if (vaccine.CertificateMediaAssetId is Guid previous)
                        await RetireCertificate(pet.CustomerId, previous, token);
                    var asset = new MediaAsset
                    {
                        Id = Guid.NewGuid(), OwnerCustomerId = pet.CustomerId, UploadedByUserId = actor.UserId,
                        AssetCategory = "VACCINE_CERTIFICATE", VisibilityScope = "OWNER_AND_STAFF", MediaKind = "IMAGE",
                        StorageProvider = "LOCAL", StorageObjectKey = newReference, OriginalFileName = "chung-tu.jpg",
                        ContentType = "image/jpeg", SizeBytes = processed.Image.Length,
                        Sha256Checksum = Convert.ToHexString(SHA256.HashData(processed.Image)), LifecycleStatus = "ACTIVE",
                        CreatedAtUtc = Now
                    };
                    db.MediaAssets.Add(asset);
                    vaccine.CertificateMediaAssetId = asset.Id;
                }

                vaccine.VaccineTypeCode = type;
                vaccine.VaccineName = name;
                vaccine.AdministeredDate = input.AdministeredDate.Value;
                vaccine.ExpiresOnDate = input.ExpiresOnDate;
                vaccine.ClinicOrVetName = PetRules.Optional(clinic);
                vaccine.BatchOrLotNumber = PetRules.Optional(lot);
                ResetReview(vaccine);
                vaccine.UpdatedAtUtc = NextVersion(vaccine.UpdatedAtUtc);
                Audit(actor, "PET_VACCINE_SUBMITTED", "PetVaccination", vaccine.Id, "Đã lưu khai báo vaccine để chờ đối chiếu.");
                return PetResult<bool>.Ok(true, "Đã gửi thông tin vaccine để đối chiếu.");
            }, ct, () => commitAttempted = true);
        }
        finally
        {
            // Once Commit starts, SQL may have persisted the pointer even if the client did not receive an acknowledgement.
            if (newReference is not null && !commitAttempted)
            {
                try { await media.Delete(newReference, CancellationToken.None); }
                catch (IOException) { }
            }
        }
    }

    public Task<PetResult<bool>> RemoveCertificate(PetActor actor, Guid petId, Guid vaccineId, long version, CancellationToken ct) =>
        WriteOwner(actor, petId, async (pet, token) =>
        {
            var vaccine = await db.PetVaccinations.SingleOrDefaultAsync(x => x.PetId == pet.Id && x.Id == vaccineId, token);
            if (vaccine is null) return PetResult<bool>.Denied();
            if (version != vaccine.UpdatedAtUtc.Ticks || vaccine.VerificationStatus == "VERIFIED")
                return PetResult<bool>.Conflict();
            if (vaccine.CertificateMediaAssetId is not Guid assetId) return PetResult<bool>.Ok(true);
            await RetireCertificate(pet.CustomerId, assetId, token);
            vaccine.CertificateMediaAssetId = null;
            ResetReview(vaccine);
            vaccine.UpdatedAtUtc = NextVersion(vaccine.UpdatedAtUtc);
            Audit(actor, "PET_VACCINE_CERTIFICATE_REMOVED", "PetVaccination", vaccine.Id, "Đã gỡ chứng từ chưa xác minh.");
            return PetResult<bool>.Ok(true, "Đã gỡ chứng từ.");
        }, ct);

    public Task<PetResult<bool>> DeleteDraftVaccine(PetActor actor, Guid petId, Guid vaccineId, long version, CancellationToken ct) =>
        WriteOwner(actor, petId, async (pet, token) =>
        {
            var vaccine = await db.PetVaccinations.SingleOrDefaultAsync(v => v.Id == vaccineId && v.PetId == pet.Id, token);
            if (vaccine is null) return PetResult<bool>.Denied();
            if (version != vaccine.UpdatedAtUtc.Ticks || vaccine.VerificationStatus == "VERIFIED")
                return PetResult<bool>.Conflict();
            if (vaccine.CertificateMediaAssetId is Guid assetId) await RetireCertificate(pet.CustomerId, assetId, token);
            db.PetVaccinations.Remove(vaccine);
            Audit(actor, "PET_VACCINE_DRAFT_DELETED", "PetVaccination", vaccineId, "Đã xóa mũi khai báo chưa xác minh.");
            return PetResult<bool>.Ok(true, "Đã xóa mũi khai báo.");
        }, ct);

    public async Task<PetResult<byte[]>> Certificate(PetActor actor, Guid resourceId, Guid vaccineId, Guid? itemId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var pet = itemId is Guid item ? (await Assigned(actor, resourceId, item, ct))?.Pet : await Owned(actor, resourceId, ct);
        if (pet is null) return PetResult<byte[]>.Denied();
        var assetId = await db.PetVaccinations.Where(v => v.Id == vaccineId && v.PetId == pet.Id)
            .Select(v => v.CertificateMediaAssetId).SingleOrDefaultAsync(ct);
        var key = await CertificateAssets(pet.CustomerId).Where(a => a.Id == assetId).Select(a => a.StorageObjectKey).SingleOrDefaultAsync(ct);
        if (key is null) return PetResult<byte[]>.Denied();

        byte[]? content;
        try { content = await media.Read(key, false, ct); }
        catch (IOException) { return PetResult<byte[]>.Denied(); }
        if (content is null) return PetResult<byte[]>.Denied();

        if (actor.Role == "ADMIN")
        {
            Audit(actor, "PET_VACCINE_CERTIFICATE_VIEWED", "PetVaccination", vaccineId, "Đã mở chứng từ để hỗ trợ.");
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return PetResult<byte[]>.Ok(content);
    }

    public Task<PetResult<bool>> Review(PetActor actor, Guid bookingId, Guid itemId, Guid vaccineId, VaccineReviewInput input, CancellationToken ct) =>
        OperationalWrite(async token =>
        {
            var work = actor.Role == "STAFF" ? await Assigned(actor, bookingId, itemId, token) : null;
            if (work is null || !work.Pet.IsActive || work.Item.StayItemStatus != "ALLOCATED") return PetResult<bool>.Denied();

            var vaccine = await db.PetVaccinations.SingleOrDefaultAsync(x => x.PetId == work.Pet.Id && x.Id == vaccineId, token);
            if (vaccine is null) return PetResult<bool>.Denied();
            if (input.Version != vaccine.UpdatedAtUtc.Ticks || vaccine.VerificationStatus == "VERIFIED")
                return PetResult<bool>.Conflict();

            var note = PetCarePolicy.Note(input.Note, 500, !input.Approved);
            if (note is null || input.Source is not ("PAPER" or "CERTIFICATE"))
                return Invalid("Chọn nguồn đối chiếu và ghi lý do nếu chứng từ chưa đạt.");
            if (input.Source == "CERTIFICATE" && !await CertificateAssets(work.Pet.CustomerId)
                .AnyAsync(a => a.Id == vaccine.CertificateMediaAssetId, token))
                return Invalid("Mũi này chưa có ảnh chứng từ khả dụng. Hãy bổ sung ảnh hoặc đối chiếu sổ giấy.");

            if (input.Approved)
            {
                if (input.AdministeredDate is null || input.ExpiresOnDate is null ||
                    input.AdministeredDate > Today || input.ExpiresOnDate < input.AdministeredDate)
                    return Invalid("Cần ngày tiêm và ngày hết hạn hợp lệ trên chứng từ.");
                vaccine.AdministeredDate = input.AdministeredDate.Value;
                vaccine.ExpiresOnDate = input.ExpiresOnDate;
            }

            vaccine.VerificationStatus = input.Approved ? "VERIFIED" : "REJECTED";
            vaccine.VerificationSource = input.Source;
            vaccine.VerifiedAtUtc = Now;
            vaccine.VerifiedByStaffUserId = actor.UserId;
            vaccine.VerificationNote = PetRules.Optional(note);
            vaccine.UpdatedAtUtc = NextVersion(vaccine.UpdatedAtUtc);
            Audit(actor, "PET_VACCINE_REVIEWED", "PetVaccination", vaccine.Id,
                input.Approved ? "Đã xác minh chứng từ." : "Chứng từ cần bổ sung.");
            return PetResult<bool>.Ok(true, input.Approved ? "Đã lưu đối chiếu vaccine." : "Đã ghi yêu cầu bổ sung chứng từ.");
        }, ct);

    public Task<PetResult<bool>> RecordPaper(PetActor actor, Guid bookingId, Guid itemId, VaccineInput input, CancellationToken ct) =>
        OperationalWrite(async token =>
        {
            var work = actor.Role == "STAFF" ? await Assigned(actor, bookingId, itemId, token) : null;
            if (work is null || !work.Pet.IsActive || work.Item.StayItemStatus != "ALLOCATED") return PetResult<bool>.Denied();
            var type = PetCarePolicy.VaccineCode(input.VaccineTypeCode);
            var name = PetRules.Text(input.VaccineName, 150, true);
            var clinic = PetRules.Text(input.ClinicOrVetName, 150);
            var lot = PetRules.Text(input.BatchOrLotNumber, 80);
            if (type is null || name is null || clinic is null || lot is null ||
                input.AdministeredDate is null || input.AdministeredDate > Today ||
                input.ExpiresOnDate is null || input.ExpiresOnDate < input.AdministeredDate)
                return Invalid("Nhập loại vaccine, tên mũi, ngày tiêm và ngày hết hạn trên sổ giấy.");

            var existing = await db.PetVaccinations.AsNoTracking().AnyAsync(v => v.PetId == work.Pet.Id &&
                v.VaccineTypeCode == type && v.AdministeredDate == input.AdministeredDate &&
                v.ExpiresOnDate == input.ExpiresOnDate && v.VerificationStatus == "VERIFIED" && v.VerificationSource == "PAPER", token);
            if (existing) return PetResult<bool>.Ok(true, "Mũi từ sổ giấy đã được ghi nhận.");
            var now = Now;
            var vaccine = new PetVaccination
            {
                Id = Guid.NewGuid(), PetId = work.Pet.Id, VaccineTypeCode = type, VaccineName = name,
                ClinicOrVetName = PetRules.Optional(clinic), BatchOrLotNumber = PetRules.Optional(lot),
                AdministeredDate = input.AdministeredDate.Value, ExpiresOnDate = input.ExpiresOnDate,
                VerificationStatus = "VERIFIED", VerificationSource = "PAPER",
                VerifiedAtUtc = now, VerifiedByStaffUserId = actor.UserId,
                CreatedAtUtc = now, UpdatedAtUtc = NextVersion(default)
            };
            db.PetVaccinations.Add(vaccine);
            Audit(actor, "PET_VACCINE_PAPER_RECORDED", "PetVaccination", vaccine.Id, "Đã ghi mũi đã đối chiếu sổ giấy.");
            return PetResult<bool>.Ok(true, "Đã ghi mũi vaccine từ sổ giấy.");
        }, ct);

    private Task<PetResult<bool>> WriteOwner(PetActor actor, Guid petId,
        Func<Pet, CancellationToken, Task<PetResult<bool>>> write, CancellationToken ct, Action? onCommit = null) =>
        OperationalWrite(async token =>
        {
            var pet = await Owned(actor, petId, token);
            if (pet is null) return PetResult<bool>.Denied();
            if (!pet.IsActive) return new(409, Message: "Hồ sơ đã lưu trữ. Hãy khôi phục trước khi chỉnh sửa.");
            return await write(pet, token);
        }, ct, onCommit, lockInventory: false);

    internal async Task<PetResult<bool>> OperationalWrite(Func<CancellationToken, Task<PetResult<bool>>> write,
        CancellationToken ct, Action? onCommit = null, bool lockInventory = true)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (lockInventory)
            {
                var locked = await locks.AcquireForPetIntakeAsync(ct);
                if (!locked.IsAcquired) return new(409, Message: "Lịch phòng đang được cập nhật. Vui lòng thử lại.");
            }

            var result = await write(ct);
            if (!result.Success && !db.ChangeTracker.HasChanges()) return result;
            // A blocked intake may record a hold and audit entry without changing booking or stay status.
            await db.SaveChangesAsync(ct);
            ct.ThrowIfCancellationRequested();
            onCommit?.Invoke();
            await tx.CommitAsync(CancellationToken.None);
            return result;
        }
        catch (DbUpdateConcurrencyException) { return PetResult<bool>.Conflict(); }
        catch (SqlException e) when (e.Number is 1205 or 1222) { return PetResult<bool>.Conflict(); }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 1205 or 1222 or 2601 or 2627 })
        { return PetResult<bool>.Conflict(); }
        catch (Exception e) when (e is DbUpdateException or SqlException or IOException or UnauthorizedAccessException or TimeoutException)
        { return new(503, Message: "Chưa xác nhận được thay đổi. Hãy tải lại trước khi gửi lại."); }
        finally { db.ChangeTracker.Clear(); }
    }

    internal void Audit(PetActor actor, string action, string entity, Guid id, string summary) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actor.UserId, ActorType = "USER", ActorRoleSnapshot = actor.Role, OccurredAtUtc = Now,
            ActionCode = action, EntityType = entity, EntityId = id.ToString("D"), Summary = summary,
            Reason = PetRules.Optional(actor.Reason), CorrelationId = actor.Correlation[..Math.Min(actor.Correlation.Length, 64)]
        });

    private async Task RetireCertificate(Guid ownerId, Guid id, CancellationToken ct)
    {
        var asset = await db.MediaAssets.SingleOrDefaultAsync(a => a.Id == id && a.OwnerCustomerId == ownerId &&
            a.AssetCategory == "VACCINE_CERTIFICATE" && a.LifecycleStatus == "ACTIVE", ct);
        if (asset is null) return;
        asset.LifecycleStatus = "SOFT_DELETED";
        asset.DeletedAtUtc = Now;
    }

    private static void ResetReview(PetVaccination vaccine)
    {
        vaccine.VerificationStatus = "PENDING_REVIEW";
        vaccine.VerificationSource = null;
        vaccine.VerifiedAtUtc = null;
        vaccine.VerifiedByStaffUserId = null;
        vaccine.VerificationNote = null;
    }

    private DateTime NextVersion(DateTime previous)
    {
        var now = Now;
        var millisecond = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
        return millisecond > previous ? millisecond : previous.AddMilliseconds(1);
    }

    internal static PetResult<bool> Invalid(string message) => new(422, Message: message);
}
