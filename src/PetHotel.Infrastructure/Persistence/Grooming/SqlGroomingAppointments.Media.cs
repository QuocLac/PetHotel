using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Grooming;

public sealed partial class SqlGroomingAppointments
{
    public async Task<byte[]?> Photo(GroomingActor actor, Guid appointmentId, Guid id, IPetMediaStore store, CancellationToken ct)
    {
        var key = await Visible(actor).Where(a => a.Id == appointmentId).SelectMany(a => a.Photos)
            .Where(p => p.Id == id).Select(p => p.StorageKey).SingleOrDefaultAsync(ct);
        return key is null ? null : await store.Read(key, thumbnail: false, ct);
    }

    public async Task<GroomingResult> UploadPhoto(GroomingActor actor, Guid appointmentId, string stage, PetPhotoUpload upload,
        IPetImageProcessor processor, IPetMediaStore store, CancellationToken ct)
    {
        if (actor.Role is not ("ADMIN" or "STAFF") || stage is not ("BEFORE" or "AFTER"))
            return GroomingResult.Missing();
        if (!await Visible(actor).AnyAsync(a => a.Id == appointmentId, ct)) return GroomingResult.Missing();

        string key;
        try { key = await store.Write(await processor.Process(upload, ct), ct); }
        catch (AvatarBusyException) { return GroomingResult.Conflict("MyPet đang xử lý ảnh khác. Vui lòng thử lại."); }
        catch (AvatarInvalidException e) { return GroomingResult.Invalid(e.Message); }
        catch (InvalidOperationException) { return GroomingResult.Conflict("Kho ảnh chưa sẵn sàng."); }
        catch (ArgumentException) { return GroomingResult.Invalid("Ảnh không đúng định dạng hoặc kích thước."); }
        catch (InvalidDataException) { return GroomingResult.Invalid("Ảnh không đúng định dạng hoặc kích thước."); }
        catch (IOException) { return GroomingResult.Conflict("Không thể lưu ảnh. Vui lòng thử lại."); }

        var result = await Write(actor, appointmentId, async row =>
        {
            if (row.CheckedInAtUtc is null || row.HandedOverAtUtc is not null ||
                stage == "AFTER" && row.StartedAtUtc is null)
                return GroomingResult.Conflict("Chỉ chia sẻ ảnh trong quá trình chăm sóc của lịch hẹn.");
            if (await db.Set<GroomingPhoto>().CountAsync(p => p.AppointmentId == appointmentId, ct) >= 12)
                return GroomingResult.Invalid("Lịch đã đủ 12 ảnh.");
            db.Add(new GroomingPhoto { AppointmentId = appointmentId, Stage = stage, StorageKey = key,
                UploadedByUserId = actor.UserId, UploadedAtUtc = Now });
            await Record(row, actor.UserId, GroomingEventKind.PhotoShared, "MyPet đã chia sẻ ảnh của bé.", ct);
            return GroomingResult.Saved(appointmentId);
        }, ct);

        if (!result.Succeeded)
        {
            try { await store.Delete(key, CancellationToken.None); }
            catch (IOException) { }
        }
        return result;
    }
}
