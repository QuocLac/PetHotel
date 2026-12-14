using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Infrastructure.Persistence.Reviews;

namespace PetHotel.Infrastructure.Persistence.Bookings;

public sealed class SqlCheckoutService(AppDbContext db, SqlPetCareService care, TimeProvider clock)
{
    public async Task<CheckoutView?> Detail(PetActor actor, Guid bookingId, Guid itemId, CancellationToken ct)
    {
        if (actor.Role != "STAFF") return null;
        var work = await care.Assigned(actor, bookingId, itemId, ct, includeCheckout: true);
        if (work is null) return null;
        var stay = await db.StayRecords.AsNoTracking().SingleOrDefaultAsync(s => s.BookingPetItemId == itemId, ct);
        if (stay is null) return null;

        var room = await db.Rooms.AsNoTracking().SingleAsync(r => r.Id == stay.AssignedRoomId, ct);
        var items = await db.StayBelongingItems.AsNoTracking().Where(x => x.StayRecordId == stay.Id)
            .OrderBy(x => x.ItemName).ThenBy(x => x.Id).ToArrayAsync(ct);
        var notes = stay.IntakeCareSnapshotJson is { } json
            ? JsonSerializer.Deserialize<AdmissionSnapshot>(json)?.MedicationInstructions.Select(m => m.MedicationName).ToArray() : null;
        var now = clock.GetUtcNow();
        var (balance, refundInProgress) = await SqlPaymentService.ReadBookingBalanceAsync(db, work.Booking, now.UtcDateTime, ct);
        var hold = Hold(work.Booking, stay, PetRules.BusinessDay(now), balance, refundInProgress);
        if (stay.CheckedOutAtUtc is null && await BookingOnlineSettlementHold.Exists(db, db.PaymentPolicy, bookingId, now.UtcDateTime, ct))
            hold = "Đang cập nhật thanh toán. Vui lòng kiểm tra lại.";
        else if (stay.CheckedOutAtUtc is null && await GroomingCustodyOpen(itemId, ct))
            hold = "Groomer cần bàn giao bé về đội lưu trú trước khi trả bé cho chủ nuôi.";
        else if (stay.CheckedOutAtUtc is null && await HasPendingServices(itemId, ct))
            hold = "Cập nhật kết quả dịch vụ của bé trong chi tiết ca trước khi bàn giao.";
        else if (stay.CheckedOutAtUtc is null && await TimingBlocksFinalHandover(work.Booking, itemId, ct))
            hold = "Admin cần đối chiếu giờ thực tế và kết luận phụ thu trước khi chốt bàn giao bé cuối.";
        var departure = TimedStay.FromBooking(work.Booking)?.DepartureDate ?? work.Booking.CheckOutDate;
        return new(bookingId, itemId, work.Booking.BookingCode, work.Pet.Name, departure, room.RoomCode,
            balance.Total, balance.NetReceived, balance.Outstanding, balance.Pending, stay.CheckedOutAtUtc is null && hold is null,
            hold, stay, items, notes ?? [])
        {
            PlannedTime = work.Booking.PlannedPickUpTime,
            Overpaid = balance.Overpaid,
            HasUrgentIncident = stay.CheckedOutAtUtc is null && await db.HealthIncidents.AnyAsync(i => i.StayRecordId == stay.Id &&
                (i.Severity == "URGENT" || i.Severity == "CRITICAL_EMERGENCY") &&
                i.IncidentStatus != "RESOLVED" && i.IncidentStatus != "CLOSED", ct)
        };
    }

    public Task<PetResult<bool>> Complete(PetActor actor, Guid bookingId, Guid itemId, CheckoutInput input, CancellationToken ct) =>
        care.OperationalWrite(async token =>
        {
            var work = actor.Role == "STAFF" ? await care.Assigned(actor, bookingId, itemId, token, includeCheckout: true) : null;
            if (work is null) return PetResult<bool>.Denied();
            var stay = await db.StayRecords.SingleOrDefaultAsync(s => s.BookingPetItemId == itemId, token);
            if (stay is null) return PetResult<bool>.Denied();
            if (stay.CheckedOutAtUtc is not null) return PetResult<bool>.Ok(true, "Biên bản trả bé đã được lưu.");

            var now = clock.GetUtcNow();
            var (balance, refundInProgress) = await SqlPaymentService.ReadBookingBalanceAsync(db, work.Booking, now.UtcDateTime, token);
            var hold = Hold(work.Booking, stay, PetRules.BusinessDay(now), balance, refundInProgress);
            if (await BookingOnlineSettlementHold.Exists(db, db.PaymentPolicy, bookingId, now.UtcDateTime, token))
                hold = "Đang cập nhật thanh toán. Vui lòng kiểm tra lại.";
            else if (await GroomingCustodyOpen(itemId, token))
                hold = "Groomer cần bàn giao bé về đội lưu trú trước khi trả bé cho chủ nuôi.";
            else if (await HasPendingServices(itemId, token))
                hold = "Cập nhật kết quả dịch vụ của bé trong chi tiết ca trước khi bàn giao.";
            else if (await TimingBlocksFinalHandover(work.Booking, itemId, token))
                hold = "Admin cần đối chiếu giờ thực tế và kết luận phụ thu trước khi chốt bàn giao bé cuối.";
            if (hold is not null) return new(409, Message: hold);

            var recipient = PetRules.Text(input.RecipientName, 150, required: true);
            var health = PetCarePolicy.Note(input.HealthNote, 1000, required: true);
            if (!input.RecipientVerified || recipient is null || !PetRules.Phone(input.RecipientPhone, true, out var phone) ||
                health is null || !input.CareExplained || !input.SettlementReviewed)
                return SqlPetCareService.Invalid("Xác minh người nhận, số liên hệ, tình trạng bé và nội dung bàn giao trước khi hoàn tất.");

            var belongings = await db.StayBelongingItems.Where(x => x.StayRecordId == stay.Id).ToArrayAsync(token);
            if (input.Belongings.Count != belongings.Length ||
                input.Belongings.Select(x => x.Id).Distinct().Count() != belongings.Length)
                return SqlPetCareService.Invalid("Kiểm tra lại từng vật dụng đã nhận khi gửi bé.");
            var decisions = input.Belongings.ToDictionary(x => x.Id);
            foreach (var item in belongings)
            {
                if (!decisions.TryGetValue(item.Id, out var decision) ||
                    decision.Status is not ("RETURNED" or "CONSUMED" or "MISSING_OR_DAMAGED") ||
                    PetCarePolicy.Note(decision.Note, 250, decision.Status != "RETURNED") is null ||
                    item.ReturnStatus != "IN_CUSTODY" && item.ReturnStatus != decision.Status)
                    return SqlPetCareService.Invalid("Ghi kết quả cho từng vật dụng và lý do khi đồ đã dùng hết, thất lạc hoặc hư hỏng.");
            }

            var allocations = await db.RoomAllocations.Where(x => x.BookingPetItemId == itemId &&
                x.AllocationStatus == "ACTIVE").ToArrayAsync(token);
            if (allocations.Length == 0 || work.Booking.TimedDepartureLocal is null &&
                allocations.Any(x => x.EffectiveToDate > PetRules.BusinessDay(now)))
                return new(409, Message: "Ca còn lịch phòng cần điều chỉnh trước khi đóng biên bản.");
            var remaining = await db.BookingPetItems.AnyAsync(x => x.BookingId == bookingId && x.Id != itemId &&
                x.StayItemStatus != "CHECKED_OUT" && x.StayItemStatus != "CANCELLED", token);
            var room = await db.Rooms.SingleAsync(r => r.Id == stay.AssignedRoomId, token);
            var liveOccupant = await db.StayRecords.Where(x => x.Id != stay.Id && x.AssignedRoomId == room.Id &&
                x.CheckedOutAtUtc == null && (x.StayStatus == "CHECKED_IN" || x.StayStatus == "INTERRUPTED_MEDICAL"))
                .OrderBy(x => x.Id).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(token);

            foreach (var item in belongings)
            {
                var decision = decisions[item.Id];
                item.ReturnStatus = decision.Status;
                if (item.ReturnNote is null || !string.IsNullOrWhiteSpace(decision.Note))
                    item.ReturnNote = PetRules.Optional(decision.Note);
            }
            foreach (var allocation in allocations) allocation.AllocationStatus = "COMPLETED";
            stay.StayStatus = "CHECKED_OUT";
            stay.CheckedOutAtUtc = now.UtcDateTime;
            stay.CheckedOutByUserId = actor.UserId;
            stay.ReceivedByPersonName = recipient;
            stay.ReceivedByPersonPhone = phone;
            stay.CheckoutHealthConditionNote = health;
            stay.BelongingsReturnedConfirmed = belongings.All(x => x.ReturnStatus is "RETURNED" or "CONSUMED");
            stay.SettlementConfirmedAtCheckout = true;
            db.Attach(work.Item);
            work.Item.StayItemStatus = "CHECKED_OUT";
            if (!remaining)
            {
                db.Attach(work.Booking);
                work.Booking.BookingStatus = "CHECKED_OUT";
                work.Booking.PaymentStatus = balance.Status;
                work.Booking.ActualCheckOutAtUtc = now.UtcDateTime;
                work.Booking.UpdatedAtUtc = now.UtcDateTime;
                db.BookingStatusHistories.Add(new()
                {
                    BookingId = bookingId, FromStatus = "CHECKED_IN", ToStatus = "CHECKED_OUT",
                    ChangedByUserId = actor.UserId, ChangedAtUtc = now.UtcDateTime, Note = "Đã bàn giao tất cả bé và đối chiếu quyết toán."
                });
                await SqlReviewInvitations.StayCompleted(db, work.Booking, work.Item, stay, now.UtcDateTime, token);
            }
            if (liveOccupant is Guid liveStay)
            {
                db.CareLogs.Add(new()
                {
                    StayRecordId = liveStay, CareType = "HYGIENE_GROOMING",
                    SummaryNote = "Đã ghi nhận nhu cầu vệ sinh khay và ổ sau khi trả một bé. Phòng còn bé lưu trú.",
                    IsVisibleToCustomer = false, PerformedByUserId = actor.UserId,
                    PerformedAtUtc = now.UtcDateTime, CreatedAtUtc = now.UtcDateTime
                });
            }
            else if (room.OperationalStatus == "AVAILABLE")
            {
                room.OperationalStatus = "CLEANING";
                room.UpdatedAtUtc = now.UtcDateTime;
            }
            care.Audit(actor, "CARE_PET_CHECKED_OUT", "StayRecord", stay.Id, "Đã xác minh người nhận, ghi biên bản trả bé và đối chiếu quyết toán.");
            await SqlStayNotifications.Owner(db, work.Booking, "STAY_CHECKED_OUT", stay.Id, itemId,
                remaining ? "Một bé đã được bàn giao" : "Đã hoàn tất bàn giao kỳ lưu trú",
                "Mở kỳ lưu trú để xem trạng thái và các cập nhật được chia sẻ.", now.UtcDateTime, token);
            return PetResult<bool>.Ok(true, "Đã lưu biên bản bàn giao.");
        }, ct);

    private Task<bool> HasPendingServices(Guid itemId, CancellationToken ct) =>
        db.BookingAddonItems.AnyAsync(x => x.BookingPetItemId == itemId &&
            (x.FulfillmentStatus == "SCHEDULED" || x.FulfillmentStatus == "IN_PROGRESS"), ct);

    private Task<bool> GroomingCustodyOpen(Guid itemId, CancellationToken ct) =>
        db.Set<GroomingAppointment>().AnyAsync(x => x.BookingPetItemId == itemId &&
            x.HandedOverAtUtc == null && (x.CheckedInAtUtc != null || x.Status == GroomingStatus.ReadyForPickup ||
                x.Status == GroomingStatus.Interrupted), ct);

    private async Task<bool> TimingBlocksFinalHandover(Booking booking, Guid itemId, CancellationToken ct) =>
        !await db.BookingPetItems.AnyAsync(x => x.BookingId == booking.Id && x.Id != itemId &&
            x.StayItemStatus != "CHECKED_OUT" && x.StayItemStatus != "CANCELLED", ct) &&
        await SqlBookingChanges.HasOpenTimingItems(db, booking, ct);

    private static string? Hold(Booking booking, StayRecord stay, DateOnly today, PaymentBalance balance, bool refundInProgress)
    {
        if (stay.CheckedOutAtUtc is not null) return null;
        if (booking.BookingStatus != "CHECKED_IN" || stay.StayStatus is not ("CHECKED_IN" or "INTERRUPTED_MEDICAL"))
            return "Ca lưu trú cần được kiểm tra lại.";
        if (booking.TimedDepartureLocal is null && today < booking.CheckOutDate)
            return "Bé đang trả sớm. Báo Admin điều chỉnh lịch và chi phí trước khi chốt biên bản.";
        if (balance.Overpaid > 0 || refundInProgress)
            return "Nhờ Admin đối chiếu khoản thu dư và xác nhận phần cần hoàn đã được thực chi trước khi bàn giao.";
        if (balance.Outstanding > 0 || balance.Pending > 0)
            return "Đối chiếu và hoàn tất khoản còn phải thu trước khi chốt biên bản.";
        return null;
    }
}
