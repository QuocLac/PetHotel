using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Infrastructure.Persistence.Payments;

namespace PetHotel.Infrastructure.Persistence.Pets;

public sealed class SqlAdmissionService(AppDbContext db, SqlPetCareService care, SqlStayAvailabilityService availability, TimeProvider clock)
{
    private const string BlockAction = "CARE_INTAKE_BLOCKED";
    private const string ItemEntity = "BookingPetItem";
    private DateOnly Today => PetRules.BusinessDay(clock.GetUtcNow());

    public async Task<PetResult<AdmissionView>> Detail(PetActor actor, Guid bookingId, Guid itemId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var work = await care.Assigned(actor, bookingId, itemId, ct);
        if (work is null) return PetResult<AdmissionView>.Denied();

        var context = await Load(work, ct);

        var belongings = context.Stay is null ? [] : await db.StayBelongingItems.AsNoTracking()
            .Where(x => x.StayRecordId == context.Stay.Id).OrderBy(x => x.ItemName).ToArrayAsync(ct);
        var snapshot = context.Stay?.IntakeCareSnapshotJson is { } json
            ? JsonSerializer.Deserialize<AdmissionSnapshot>(json) : null;
        var view = new AdmissionView(itemId, work.Booking, context.Care, snapshot?.RoomCode ?? context.Room?.RoomCode,
            context.Vaccines, context.Stay, belongings, snapshot, Version(work, context),
            context.Stay is null ? work.Item.IntakeHoldReason : null,
            context.Stay is null ? work.Item.IntakeObservationOnHold : null);
        if (actor.Role == "ADMIN")
        {
            care.Audit(actor, "CARE_INTAKE_ADMIN_VIEWED", ItemEntity, itemId, "Đã xem hồ sơ tiếp nhận để hỗ trợ.");
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return PetResult<AdmissionView>.Ok(view);
    }

    public Task<PetResult<bool>> Receive(PetActor actor, Guid bookingId, Guid itemId, IntakeInput input, CancellationToken ct) =>
        care.OperationalWrite(async token =>
        {
            var work = actor.Role == "STAFF" ? await care.Assigned(actor, bookingId, itemId, token) : null;
            if (work is null) return PetResult<bool>.Denied();

            var context = await Load(work, token);
            if (context.Stay is not null)
                return PetResult<bool>.Ok(true, "Bé đã được tiếp nhận. Biên nhận đã lưu.");
            if (work.Item.StayItemStatus != "ALLOCATED" || !work.Pet.IsActive) return PetResult<bool>.Denied();
            if (input.Version != Version(work, context)) return PetResult<bool>.Conflict();

            var condition = PetCarePolicy.Note(input.ConditionNote, 1000, true);
            if (input.HealthDecision == "REVIEW")
            {
                if (condition is null) return SqlPetCareService.Invalid("Ghi dấu hiệu quan sát và báo Admin.");
                return Pause(actor, work.Item, "Có dấu hiệu cần xem xét. Ca đã được đánh dấu để Admin điều phối.", condition);
            }
            if (input.HealthDecision != "CLEAR" || condition is null)
                return SqlPetCareService.Invalid("Chọn kết quả quan sát và ghi tình trạng khi nhận.");

            var validAllocation = await ValidAllocation(work, context, token);
            var block = AdmissionRules.Block(Today, work.Booking.CheckInDate, input.HealthDecision, validAllocation,
                context.Care.RequiredVaccines.Count > 0, context.Vaccines.All(v => v.Status == "READY"), true);
            if (block is not null) return Pause(actor, work.Item, block, condition);

            var (balance, refundInProgress) = await SqlPaymentService.ReadBookingBalanceAsync(
                db, work.Booking, clock.GetUtcNow().UtcDateTime, token);
            if (await BookingOnlineSettlementHold.Exists(db, db.PaymentPolicy, bookingId, clock.GetUtcNow().UtcDateTime, token))
                return Pause(actor, work.Item, "Đang cập nhật thanh toán. Vui lòng kiểm tra lại.", condition);
            if (refundInProgress || balance.DepositOutstanding > 0)
                return Pause(actor, work.Item, "Cần xác nhận đủ tiền cọc trước khi nhận bé. Có thể thu cọc tại quầy.", condition);

            var handoff = PetRules.Text(input.HandoffName, 150, true);
            var medicationNote = PetCarePolicy.Note(input.MedicationNote, 1000, context.Medications.Length > 0);
            if (!input.IdentityConfirmed || !AdmissionRules.WeightValid(input.WeightKg) || handoff is null ||
                !PetRules.Phone(input.HandoffPhone, true, out var phone) ||
                medicationNote is null || (context.Medications.Length > 0 && !input.MedicationConfirmed))
                return SqlPetCareService.Invalid("Đối chiếu mã đặt chỗ và bé, nhập cân nặng, người giao, số liên hệ và xác nhận thuốc nếu có.");

            if (!await CompatibleWeight(work, context, input.WeightKg!.Value, token))
                return Pause(actor, work.Item, "Cân nặng vượt sức chứa hoặc đổi bậc giá. Chuyển Admin điều phối.", condition);

            var belongings = new List<StayBelongingItem>();
            if (input.Belongings.Count > 8) return SqlPetCareService.Invalid("Nhập tối đa 8 loại vật dụng.");
            foreach (var inputItem in input.Belongings)
            {
                if (string.IsNullOrWhiteSpace(inputItem.Name) && !inputItem.Quantity.HasValue && string.IsNullOrWhiteSpace(inputItem.Condition)) continue;
                var name = PetRules.Text(inputItem.Name, 150, true);
                var itemCondition = PetCarePolicy.Note(inputItem.Condition, 250);
                if (name is null || inputItem.Quantity is not (>= 1 and <= 100) || itemCondition is null)
                    return SqlPetCareService.Invalid("Mỗi vật dụng cần tên, số lượng từ 1 đến 100 và ghi chú nếu có.");
                belongings.Add(new() { ItemName = name, Quantity = inputItem.Quantity.Value,
                    ConditionOnIntake = PetRules.Optional(itemCondition), ReturnStatus = "IN_CUSTODY" });
            }

            var now = clock.GetUtcNow().UtcDateTime;
            var stay = new StayRecord
            {
                Id = Guid.NewGuid(), BookingPetItemId = itemId, AssignedRoomId = context.Room!.Id,
                StayStatus = "CHECKED_IN", CheckedInAtUtc = now, CheckedInByUserId = actor.UserId,
                CheckInWeightKg = input.WeightKg.Value, VaccineVerifiedAtCheckIn = true,
                VaccineVerificationSummarySnapshot = "Đã đối chiếu các mũi bắt buộc và còn hạn đến ngày trả bé.",
                IntakeHealthConditionNote = condition, HandedOverByPersonName = handoff, HandedOverByPersonPhone = phone,
                IntakeCareSnapshotJson = JsonSerializer.Serialize(new AdmissionSnapshot(1, work.Pet.PetCode, work.Pet.Name,
                    work.Pet.Species, work.Pet.MicrochipNumber, context.Room.RoomCode, work.Booking.CheckInDate, work.Booking.CheckOutDate,
                    context.Care.Profile, context.Medications, PetRules.Optional(medicationNote),
                    context.Vaccines.Select(v => v.Accepted!).ToArray()))
            };
            db.StayRecords.Add(stay);
            foreach (var item in belongings)
            {
                item.StayRecordId = stay.Id;
                db.StayBelongingItems.Add(item);
            }
            db.Attach(work.Item);
            work.Item.StayItemStatus = "CHECKED_IN";
            if (work.Booking.BookingStatus == "CONFIRMED")
            {
                db.Attach(work.Booking);
                work.Booking.BookingStatus = "CHECKED_IN";
                work.Booking.ActualCheckInAtUtc = now;
                work.Booking.UpdatedAtUtc = now;
                db.BookingStatusHistories.Add(new()
                {
                    BookingId = bookingId, ChangedByUserId = actor.UserId, ChangedAtUtc = now,
                    FromStatus = "CONFIRMED", ToStatus = "CHECKED_IN", Note = "Đã tiếp nhận bé đầu tiên."
                });
            }
            care.Audit(actor, "CARE_PET_CHECKED_IN", ItemEntity, itemId, "Đã lưu biên nhận vào phòng được phân.");
            return PetResult<bool>.Ok(true, "Đã tiếp nhận bé và lưu biên nhận.");
        }, ct);

    private PetResult<bool> Pause(PetActor actor, BookingPetItem item, string reason, string observation)
    {
        if (item.IntakeHoldReason != reason || item.IntakeObservationOnHold != observation)
        {
            db.Attach(item);
            item.IntakeHoldReason = reason;
            item.IntakeObservationOnHold = observation;
            care.Audit(actor, BlockAction, ItemEntity, item.Id, reason);
        }

        return new(409, Message: reason);
    }

    private sealed record Context(PetCareView Care, RoomAllocation? Allocation, Room? Room, RoomType? Type,
        StayRecord? Stay, VaccineCheck[] Vaccines, PetMedicationInstruction[] Medications);

    private async Task<Context> Load(SqlPetCareService.Work work, CancellationToken ct)
    {
        var careView = await care.Read(work.Pet, ct);
        var stay = await db.StayRecords.AsNoTracking().SingleOrDefaultAsync(x => x.BookingPetItemId == work.Item.Id, ct);
        var allocation = await db.RoomAllocations.AsNoTracking().SingleOrDefaultAsync(a =>
            a.BookingPetItemId == work.Item.Id && a.PetId == work.Pet.Id && a.AllocationStatus == "ACTIVE", ct);
        var roomId = stay?.AssignedRoomId ?? allocation?.RoomId;
        var room = await db.Rooms.AsNoTracking().SingleOrDefaultAsync(r => r.Id == roomId, ct);
        var type = room is null ? null : await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(r => r.Id == room.RoomTypeId, ct);
        var vaccines = careView.RequiredVaccines.Select(code =>
            PetCarePolicy.Check(code, careView.Vaccinations, careView.Certificates, Today, work.Booking.CheckOutDate)).ToArray();
        var medications = careView.Medications.Where(m =>
            PetCarePolicy.ActiveDuring(m, work.Booking.CheckInDate, work.Booking.CheckOutDate)).ToArray();
        return new(careView, allocation, room, type, stay, vaccines, medications);
    }

    private async Task<bool> ValidAllocation(SqlPetCareService.Work work, Context context, CancellationToken ct)
    {
        var a = context.Allocation;
        var room = context.Room;
        if (a is null || room is not { IsActive: true, OperationalStatus: "AVAILABLE" } || context.Type is not { IsActive: true } ||
            a.AllocatedFromDate != work.Booking.CheckInDate || a.AllocatedToDate != work.Booking.CheckOutDate ||
            a.EffectiveToDate != work.Booking.CheckOutDate || room.RoomTypeId != work.Item.RequestedRoomTypeId ||
            a.SlotNumber < 1 || a.SlotNumber > room.SlotCapacity)
            return false;

        if (TimedStay.FromBooking(work.Booking) is { } timing)
        {
            var now = TimedStay.LocalNow(clock);
            return now >= timing.Start && now < timing.End &&
                !await (from stay in db.StayRecords
                    join item in db.BookingPetItems on stay.BookingPetItemId equals item.Id
                    where stay.AssignedRoomId == room.Id && stay.CheckedOutAtUtc == null &&
                        (stay.StayStatus == "CHECKED_IN" || stay.StayStatus == "INTERRUPTED_MEDICAL") &&
                        item.BookingId != work.Booking.Id
                    select stay.Id).AnyAsync(ct);
        }

        if (await db.StayRecords.AnyAsync(s => s.AssignedRoomId == room.Id && s.CheckedOutAtUtc == null &&
                (s.StayStatus == "CHECKED_IN" || s.StayStatus == "INTERRUPTED_MEDICAL") &&
                !db.BookingPetItems.Any(item => item.Id == s.BookingPetItemId && item.BookingId == work.Booking.Id) &&
                !db.RoomAllocationNights.Any(n => n.RoomId == room.Id && n.StayDate == Today &&
                    db.RoomAllocations.Any(x => x.Id == n.RoomAllocationId && x.BookingPetItemId == s.BookingPetItemId)), ct))
            return false;

        var nights = await (from n in db.RoomAllocationNights.AsNoTracking()
            join owner in db.RoomNightOwnerships.AsNoTracking() on new { n.RoomId, n.StayDate, n.CustomerId }
                equals new { owner.RoomId, owner.StayDate, owner.CustomerId }
            where n.RoomAllocationId == a.Id && n.PetId == work.Pet.Id && n.RoomId == room.Id &&
                n.SlotNumber == a.SlotNumber && n.CustomerId == work.Booking.CustomerId &&
                n.StayDate >= work.Booking.CheckInDate && n.StayDate < work.Booking.CheckOutDate
            select n.StayDate).Distinct().CountAsync(ct);
        return nights == work.Booking.CheckOutDate.DayNumber - work.Booking.CheckInDate.DayNumber;
    }

    private async Task<bool> CompatibleWeight(SqlPetCareService.Work work, Context context, decimal weight, CancellationToken ct)
    {
        var room = context.Room!;
        var type = context.Type!;
        var startDay = work.Booking.CheckInDate;
        var endDay = work.Booking.CheckOutDate;
        var timed = work.Booking.TimedDepartureLocal != null;
        var otherPets = await (from allocation in db.RoomAllocations.AsNoTracking()
            join item in db.BookingPetItems.AsNoTracking() on allocation.BookingPetItemId equals item.Id
            join booking in db.Bookings.AsNoTracking() on item.BookingId equals booking.Id
            join stay in db.StayRecords.AsNoTracking() on item.Id equals stay.BookingPetItemId into stays
            from received in stays.DefaultIfEmpty()
            where allocation.RoomId == room.Id && allocation.BookingPetItemId != work.Item.Id &&
                allocation.AllocationStatus == "ACTIVE" && allocation.AllocatedFromDate < endDay && allocation.EffectiveToDate > startDay &&
                (timed ? item.BookingId == work.Booking.Id : booking.TimedDepartureLocal == null)
            select new
            {
                Start = allocation.AllocatedFromDate, End = allocation.EffectiveToDate,
                Weight = received != null ? received.CheckInWeightKg : item.PetWeightKgSnapshot
            }).ToArrayAsync(ct);

        for (var day = startDay; day < endDay; day = day.AddDays(1))
        {
            var weights = otherPets.Where(o => o.Start <= day && day < o.End).Select(o => o.Weight).ToArray();
            if (!AdmissionRules.CapacityFits(room, type, work.Pet.Species, weight, weights)) return false;
        }

        var (tier, _) = await availability.Price(type, weight, startDay, endDay, ct);
        return tier is not null && tier.Id == work.Item.AppliedPricingTierId;
    }

    private static string Version(SqlPetCareService.Work work, Context context)
    {
        var fingerprint = JsonSerializer.Serialize(new
        {
            work.Booking.RowVersion, work.Item.StayItemStatus, PetVersion = work.Pet.RowVersion,
            Health = context.Care.Profile?.UpdatedAtUtc,
            Medications = context.Care.Medications.Select(m => new { m.Id, m.UpdatedAtUtc }),
            Vaccines = context.Care.Vaccinations.Select(v => new { v.Id, v.UpdatedAtUtc }),
            Required = context.Care.RequiredVaccines,
            Certificates = context.Care.Certificates.Order(),
            Allocation = context.Allocation?.Id, RoomVersion = context.Room?.RowVersion
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint)));
    }
}
