using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Pets;

public sealed class SqlPetMediaService(IServiceScopeFactory scopes, IPetMediaStore store, IPetImageProcessor images,
    TimeProvider time, IPetCommitObserver observer, ILogger<SqlPetMediaService> log)
    : IPetMediaService, IAssignedPetPortraitReader
{
    private async Task<bool> Fresh(AppDbContext db, PetActor actor, bool locked, CancellationToken ct, string requiredRole = "CUSTOMER")
    {
        if (actor.Role != requiredRole || actor.UserId == Guid.Empty) return false;
        var users = locked ? db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK,HOLDLOCK) WHERE Id={actor.UserId}") : db.Users.AsNoTracking();
        var user = await users.SingleOrDefaultAsync(u => u.Id == actor.UserId, ct);
        if (user is null || user.AccountStatus != "ACTIVE" || user.LockoutEnd > time.GetUtcNow() || !PetRules.SameStamp(user.SecurityStamp, actor.Stamp)) return false;
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == actor.UserId select r.NormalizedName).ToArrayAsync(ct);
        return roles.Length == 1 && roles[0] == requiredRole;
    }
    private static async Task<Pet?> Owned(AppDbContext db, PetActor actor, Guid petId, bool locked, CancellationToken ct)
    {
        var owner = await db.CustomerProfiles.Where(p => p.UserId == actor.UserId).Select(p => (Guid?)p.Id).SingleOrDefaultAsync(ct);
        if (owner is null) return null;
        var pets = locked ? db.Pets.FromSqlInterpolated($"SELECT * FROM dbo.Pet WITH(UPDLOCK,HOLDLOCK) WHERE Id={petId}") : db.Pets.AsNoTracking();
        return await pets.SingleOrDefaultAsync(p => p.Id == petId && p.CustomerId == owner, ct);
    }
    private static IQueryable<MediaAsset> ActivePhotos(AppDbContext db) =>
        db.MediaAssets.Where(asset => asset.LifecycleStatus == "ACTIVE" &&
            (asset.AssetCategory == "PET_AVATAR" || asset.AssetCategory == "PET_ALBUM") &&
            asset.VisibilityScope == "OWNER_AND_STAFF" && asset.MediaKind == "IMAGE" &&
            asset.StorageProvider == "LOCAL_PRIVATE_PET");

    private static IQueryable<MediaAsset> Assets(AppDbContext db, Pet pet) =>
        from photo in db.Set<PetPhoto>() join asset in ActivePhotos(db) on photo.MediaAssetId equals asset.Id
        where photo.PetId == pet.Id && asset.OwnerCustomerId == pet.CustomerId
        select asset;

    internal static IQueryable<PetPhoto> VisiblePetPhotos(AppDbContext db) =>
        from photo in db.Set<PetPhoto>()
        join asset in ActivePhotos(db) on photo.MediaAssetId equals asset.Id
        join pet in db.Pets on photo.PetId equals pet.Id
        where asset.OwnerCustomerId == pet.CustomerId
        select photo;
    private static bool StorageFailure(Exception e) => e is SqlException or DbUpdateException or IOException or UnauthorizedAccessException or TimeoutException;
    public async Task<PetResult<PetPhotoPage>> List(PetActor actor, Guid petId, int page = 1, CancellationToken ct = default)
    {
        if (page is < 1 or > 1000) return new(400);
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            if (!await Fresh(db, actor, false, ct)) return new(403);
            var pet = await Owned(db, actor, petId, false, ct); if (pet is null) return PetResult<PetPhotoPage>.Denied();
            var query = from photo in db.Set<PetPhoto>().AsNoTracking() join asset in Assets(db, pet) on photo.MediaAssetId equals asset.Id select photo;
            var count = await query.CountAsync(ct); page = Math.Min(page, Math.Max(1, (count + 7) / 8));
            var rows = await query.OrderBy(p => p.CreatedAtUtc).ThenBy(p => p.MediaAssetId).Skip((page - 1) * 8).Take(8)
                .Select(p => new PetPhotoData(p.MediaAssetId, p.Caption, p.CreatedAtUtc, p.MediaAssetId == pet.AvatarMediaAssetId)).ToArrayAsync(ct);
            return PetResult<PetPhotoPage>.Ok(new(rows, count, page, PetRules.Version(pet.RowVersion)));
        }
        catch (Exception e) when (StorageFailure(e)) { return new(503, Message: "Album tạm thời chưa sẵn sàng. Bạn có thể tải lại để thử tiếp."); }
    }
    public async Task<PetResult<byte[]>> Image(PetActor actor, Guid petId, Guid photoId, bool thumbnail, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            if (!await Fresh(db, actor, false, ct)) return new(403);
            var pet = await Owned(db, actor, petId, false, ct); if (pet is null) return PetResult<byte[]>.Denied();
            var key = await Assets(db, pet).Where(a => a.Id == photoId).Select(a => a.StorageObjectKey).SingleOrDefaultAsync(ct);
            if (key is null) return PetResult<byte[]>.Denied();
            var bytes = await store.Read(key, thumbnail, ct);
            return bytes is null ? new(503) : PetResult<byte[]>.Ok(bytes);
        }
        catch (Exception e) when (StorageFailure(e)) { return new(503); }
    }

    public async Task<PetResult<byte[]>> Portrait(PetActor actor, Guid petId, WorkLink work, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            if (!await Fresh(db, actor, false, ct, "STAFF")) return new(403);
            var pet = await db.Pets.AsNoTracking().SingleOrDefaultAsync(item => item.Id == petId, ct);
            if (pet is null || !await SqlPetService.Work(db, actor, pet, work, ct))
                return PetResult<byte[]>.Denied();

            var key = await Assets(db, pet)
                .OrderByDescending(asset => asset.Id == pet.AvatarMediaAssetId)
                .ThenBy(asset => asset.CreatedAtUtc).ThenBy(asset => asset.Id)
                .Select(asset => asset.StorageObjectKey).FirstOrDefaultAsync(ct);
            if (key is null) return PetResult<byte[]>.Denied();
            var bytes = await store.Read(key, thumbnail: true, ct);
            return bytes is null ? new(503) : PetResult<byte[]>.Ok(bytes);
        }
        catch (Exception e) when (StorageFailure(e)) { return new(503); }
    }

    private void Audit(AppDbContext db, PetActor actor, Pet pet, string action)
    {
        db.AuditLogs.Add(new AuditLog { OccurredAtUtc = time.GetUtcNow().UtcDateTime, ActorUserId = actor.UserId,
            ActorType = "USER", ActorRoleSnapshot = "CUSTOMER", ActionCode = action, EntityType = "Pet", EntityId = pet.Id.ToString("D"),
            Summary = "Updated private pet media", CorrelationId = actor.Correlation[..Math.Min(actor.Correlation.Length,64)] });
    }
    private async Task Cleanup(IEnumerable<string> references)
    {
        foreach (var reference in references)
            try { await store.Delete(reference, CancellationToken.None); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log.LogWarning("PET_MEDIA_FILE_CLEANUP_DEFERRED"); }
    }
    private async Task<PetResult<bool>> Change(PetActor actor, Guid petId, string version,
        Func<AppDbContext, Pet, List<string>, List<string>, CancellationToken, Task<PetResult<bool>>> mutation, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var added = new List<string>(); var removed = new List<string>(); bool committing = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await Fresh(db, actor, true, ct)) return new(403);
            var pet = await Owned(db, actor, petId, true, ct); if (pet is null) return PetResult<bool>.Denied();
            if (!PetRules.SameVersion(version, pet.RowVersion)) return PetResult<bool>.Conflict();
            if (!pet.IsActive) return new(422, Message: "Nhật ký đã lưu trữ. Hãy khôi phục trước khi đổi ảnh.");
            var result = await mutation(db, pet, added, removed, ct);
            if (!result.Success) return result;
            pet.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;
            db.Entry(pet).Property(p => p.UpdatedAtUtc).IsModified = true;
            await db.SaveChangesAsync(ct); await observer.AfterFlush(ct); ct.ThrowIfCancellationRequested();
            committing = true; await tx.CommitAsync(CancellationToken.None);
            await Cleanup(removed); return result;
        }
        catch (DbUpdateConcurrencyException) when (!committing) { return PetResult<bool>.Conflict(); }
        catch (OperationCanceledException) when (!committing) { return new(499, Message: "Yêu cầu đã hủy; ảnh chưa được lưu."); }
        catch (Exception e) when (StorageFailure(e) || e is OperationCanceledException)
        {
            if (committing) log.LogWarning("PET_MEDIA_COMMIT_UNKNOWN_FILES_RETAINED");
            return new(503, Message: committing ? "Chưa xác nhận được kết quả. Hãy tải lại album trước khi gửi lại." : "Chưa thể lưu ảnh. Vui lòng thử lại.");
        }
        finally { if (!committing) await Cleanup(added); db.ChangeTracker.Clear(); }
    }
    public async Task<PetResult<bool>> Upload(PetActor actor, Guid petId, string version, IReadOnlyList<PetPhotoUpload> files, string? caption, bool avatar, CancellationToken ct = default)
    {
        if (files.Count is < 1 or > PetMediaRules.MaxFiles || avatar && files.Count != 1 || !PetMediaRules.ValidCaption(caption))
            return new(422, Message: "Chọn 1–5 ảnh JPEG/PNG; ảnh bìa chỉ chọn một. Chú thích tối đa 500 ký tự.");
        var permitted = await List(actor, petId, ct: ct); if (!permitted.Success) return new(permitted.Status, Message: permitted.Message);
        if (!PetRules.SameStamp(permitted.Data!.Version, version)) return PetResult<bool>.Conflict();
        var processed = new List<ProcessedPetPhoto>();
        try { foreach (var file in files) processed.Add(await images.Process(file, ct)); }
        catch (AvatarInvalidException e) { return new(422, Message: e.Message); }
        catch (AvatarBusyException) { return new(503, Message: "Đang xử lý ảnh. Hãy thử lại sau giây lát."); }
        return await Change(actor, petId, version, async (db, pet, added, removed, token) =>
        {
            if (await Assets(db, pet).CountAsync(token) + processed.Count > PetMediaRules.MaxPhotos) return new(422, Message: "Mỗi bé tối đa 200 ảnh đang dùng. Hãy xóa ảnh không cần trước khi thêm.");
            foreach (var photo in processed)
            {
                var reference = await store.Write(photo, token); added.Add(reference);
                var asset = new MediaAsset { Id = Guid.NewGuid(), OwnerCustomerId = pet.CustomerId, UploadedByUserId = actor.UserId,
                    AssetCategory = "PET_ALBUM", VisibilityScope = "OWNER_AND_STAFF", MediaKind = "IMAGE", StorageProvider = "LOCAL_PRIVATE_PET",
                    StorageObjectKey = reference, OriginalFileName = "pet-photo.jpg", ContentType = "image/jpeg", SizeBytes = photo.Image.Length,
                    Sha256Checksum = Convert.ToHexString(SHA256.HashData(photo.Image)), LifecycleStatus = "ACTIVE", CreatedAtUtc = time.GetUtcNow().UtcDateTime };
                db.MediaAssets.Add(asset); db.Set<PetPhoto>().Add(new() { MediaAssetId = asset.Id, PetId = pet.Id, Caption = caption?.Trim(), CreatedAtUtc = asset.CreatedAtUtc });
                if (avatar) pet.AvatarMediaAssetId = asset.Id;
            }
            Audit(db, actor, pet, avatar ? "PET_AVATAR_UPLOADED" : "PET_PHOTOS_UPLOADED");
            return PetResult<bool>.Ok(true, avatar ? "Đã lưu ảnh bìa của bé." : "Đã thêm ảnh vào album.");
        }, ct);
    }
    public Task<PetResult<bool>> SelectAvatar(PetActor actor, Guid petId, Guid? photoId, string version, CancellationToken ct = default) =>
        Change(actor, petId, version, async (db, pet, added, removed, token) =>
        {
            if (photoId is { } id && !await Assets(db, pet).AnyAsync(a => a.Id == id, token)) return PetResult<bool>.Denied();
            pet.AvatarMediaAssetId = photoId; Audit(db, actor, pet, photoId is null ? "PET_AVATAR_CLEARED" : "PET_AVATAR_SELECTED");
            return PetResult<bool>.Ok(true, photoId is null ? "Đã gỡ ảnh bìa; ảnh vẫn được giữ trong album." : "Đã chọn ảnh bìa.");
        }, ct);
    public Task<PetResult<bool>> Remove(PetActor actor, Guid petId, Guid photoId, string version, CancellationToken ct = default) =>
        Change(actor, petId, version, async (db, pet, added, removed, token) =>
        {
            var asset = await Assets(db, pet).SingleOrDefaultAsync(a => a.Id == photoId, token); if (asset is null) return PetResult<bool>.Denied();
            asset.LifecycleStatus = "SOFT_DELETED"; asset.DeletedAtUtc = time.GetUtcNow().UtcDateTime;
            if (pet.AvatarMediaAssetId == photoId) pet.AvatarMediaAssetId = null;
            removed.Add(asset.StorageObjectKey); Audit(db, actor, pet, "PET_PHOTO_REMOVED");
            return PetResult<bool>.Ok(true, "Đã xóa ảnh khỏi album.");
        }, ct);
}
