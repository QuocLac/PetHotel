using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Grooming;

internal static class GroomingHotelLinks
{
    internal static async Task ReleaseAppointments(AppDbContext db, IReadOnlyCollection<BookingAddonItem> cancelled,
        Guid actor, DateTime now, bool reschedule, CancellationToken ct)
    {
        if (cancelled.Count == 0) return;
        var ids = cancelled.Select(x => x.Id).ToArray();
        var appointments = await db.Set<GroomingAppointment>().Where(x => x.BookingAddonItemId != null &&
            ids.Contains(x.BookingAddonItemId.Value) &&
            (x.Status == GroomingStatus.Confirmed || x.Status == GroomingStatus.Pending))
            .Join(db.CustomerProfiles, x => x.CustomerId, owner => owner.Id, (appointment, owner) => new { appointment, owner.UserId })
            .ToArrayAsync(ct);

        foreach (var item in appointments)
        {
            var a = item.appointment;
            a.CloseWithoutCare(GroomingStatus.Cancelled, now);
            var message = reschedule
                ? "Kỳ lưu trú đã đổi ngày. MyPet sẽ xác nhận lịch Grooming mới nếu dịch vụ vẫn được đặt."
                : "Lịch Grooming đã được hủy cùng kỳ lưu trú.";
            var update = Guid.NewGuid();
            db.Add(new GroomingEvent { Id = update, AppointmentId = a.Id, ActorUserId = actor, OccurredAtUtc = now,
                Kind = GroomingEventKind.Cancelled, Note = message, VisibleToCustomer = true });
            db.InAppNotifications.Add(new() { RecipientUserId = item.UserId, NotificationType = "GROOMING_UPDATE",
                Title = "Lịch hẹn Spa & Grooming", MessageBody = message, TargetEntityType = "GROOMING",
                TargetEntityId = a.Id.ToString("D"), DeduplicationKey = $"groom:{update:N}", CreatedAtUtc = now });
        }
    }
}
