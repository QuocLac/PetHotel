using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Infrastructure.Persistence.Pricing;
using PetHotel.Infrastructure.Application.Pricing;

namespace PetHotel.Infrastructure.Persistence.Bookings;

public sealed partial class SqlBookingChanges
{
    private async Task<Proposal?> PriceChange(Booking b, Guid owner, StayChangeInput input, CancellationToken ct)
    {
        if (b.BookingStatus is not ("PENDING" or "CONFIRMED" or "CHECKED_IN")) return null;
        var oldTiming = TimedStay.FromBooking(b);
        if (oldTiming is not null && input.Kind == "TIME_CHANGE") return null;
        var total = b.FinalTotalAmount;
        var original = total;
        var description = "";
        string? block = null;
        StayQuote? quote = null;
        QuotedAddon? addon = null;
        QuotedFee? fee = null;
        StayTimeFeeTerms? feeTerms = null;
        switch (input.Kind)
        {
            case "CANCELLATION":
                description = "Hủy toàn bộ kỳ lưu trú";
                if (b.BookingStatus == "CHECKED_IN") block = "Các bé đã được tiếp nhận. MyPet cần điều phối bàn giao và quyết toán với bạn.";
                break;
            case "DATE_CHANGE":
                if (input.From is not { } from || input.To is not { } departure) return null;
                var timing = oldTiming is null ? null : TimedStay.Parse(from, departure, input.DropOff, input.PickUp);
                var to = timing?.InventoryEnd ?? departure;
                if (oldTiming is not null && (timing is null || timing == oldTiming) ||
                    oldTiming is null && from == b.CheckInDate && to == b.CheckOutDate ||
                    !availability.ValidPeriod(from, to, timing)) return null;
                description = timing is null ? $"Đổi lịch sang {from:dd/MM/yyyy} – {to:dd/MM/yyyy}" :
                    $"Đổi lịch sang {timing.Start:HH:mm dd/MM/yyyy} – {timing.End:HH:mm dd/MM/yyyy} ({timing.DurationText})";
                if (b.BookingStatus == "CHECKED_IN") { block = "Bé đang lưu trú. MyPet cần điều phối trực tiếp."; break; }
                if (await db.BookingChangeRequests.AnyAsync(r => r.BookingId == b.Id && r.RequestType == "TIME_CHANGE" &&
                    r.RequestStatus == "APPROVED", ct))
                { block = "Đơn đã có giờ hẹn riêng. MyPet cần đối chiếu lịch nhận và trả trước khi đổi ngày."; break; }
                var items = await db.BookingPetItems.AsNoTracking().Where(i => i.BookingId == b.Id && i.StayItemStatus != "CANCELLED")
                    .ToArrayAsync(ct);
                if (items.Length == 0 || items.Select(i => i.RequestedRoomTypeId).Distinct().Count() != 1) return null;
                var itemIds = items.Select(i => i.Id).ToArray();
                var oldServices = await db.BookingAddonItems.AsNoTracking().Where(a => itemIds.Contains(a.BookingPetItemId) &&
                    a.FulfillmentStatus != "CANCELLED").ToArrayAsync(ct);
                if (oldServices.Any(s => s.FulfillmentStatus != "SCHEDULED") ||
                    oldServices.GroupBy(s => (s.BookingPetItemId, s.AddonServiceId)).Any(g => g.Count() > 1))
                { block = "Có dịch vụ đã thực hiện hoặc đặt ở nhiều lịch khác nhau. MyPet cần điều phối trực tiếp."; break; }
                var choices = new List<AddonChoice>();
                foreach (var service in oldServices)
                {
                    var day = service.PricingUnitSnapshot != "PER_NIGHT" && service.ScheduledForDate is { } scheduled
                        ? from.AddDays(scheduled.DayNumber - b.CheckInDate.DayNumber) : (DateOnly?)null;
                    if (day >= to || day < from) break;
                    var petId = items.Single(i => i.Id == service.BookingPetItemId).PetId;
                    choices.Add(new(petId, service.AddonServiceId, service.PricingUnitSnapshot == "PER_NIGHT" ? 1 : service.Quantity, day));
                }
                if (choices.Count != oldServices.Length)
                { block = "Ngày dịch vụ cũ không nằm trong lịch mới. MyPet cần thống nhất ngày thực hiện với bạn."; break; }
                var proposal = await availability.Quote(owner, items[0].RequestedRoomTypeId, from, to,
                    items.Select(i => i.PetId).ToArray(), ct, new(choices, b.AppliedPromoCodeSnapshot), b.Id, timing);
                if (proposal.Quote is not { } priced || !proposal.ExtrasValid) { block = proposal.Message; break; }
                if (b.AppliedPromotionCodeId != priced.Promotion?.Id || priced.Addons.Count != oldServices.Length ||
                    oldServices.Any(service => !priced.Addons.Any(a => a.Option.PetId == items.Single(i => i.Id == service.BookingPetItemId).PetId &&
                        a.Option.ServiceId == service.AddonServiceId && a.Option.Unit == service.PricingUnitSnapshot)))
                { block = "Điều kiện ưu đãi hoặc đơn vị tính dịch vụ đã đổi. MyPet cần xác nhận lại với bạn."; break; }
                quote = priced;
                total = priced.Total;
                break;
            case "TIME_CHANGE":
                if ((input.DropOff is null || input.DropOff == b.PlannedDropOffTime) &&
                    (input.PickUp is null || input.PickUp == b.PlannedPickUpTime)) return null;
                if (input.DropOff is not null && b.BookingStatus == "CHECKED_IN") return null;
                description = $"Đổi giờ trong ngày đã đặt · Nhận {Print(input.DropOff ?? b.PlannedDropOffTime)} · Trả {Print(input.PickUp ?? b.PlannedPickUpTime)}";
                var hotel = (await publicInfo.Read(ct)).Hotel;
                if (hotel is null) { block = "Chưa có giờ tiêu chuẩn được công bố. MyPet cần xác nhận với khách."; break; }
                var appliedKeys = new List<string>();
                if (input.DropOff is not null && input.DropOff != b.PlannedDropOffTime) appliedKeys.Add(TimingKey(b.Id, "EARLY_CHECKIN"));
                if (input.PickUp is not null && input.PickUp != b.PlannedPickUpTime) appliedKeys.Add(TimingKey(b.Id, "LATE_CHECKOUT"));
                if (appliedKeys.Count > 0 && await db.BookingChargeLines.AnyAsync(l => l.BookingId == b.Id && l.IsActive &&
                    l.PricingMutationKey != null && appliedKeys.Contains(l.PricingMutationKey), ct))
                { block = "Phụ thu của giờ hẹn hiện tại đã vào quyết toán. MyPet cần điều phối nếu bạn muốn đổi tiếp."; break; }
                var early = input.DropOff is { } drop && drop < hotel.CheckIn;
                var late = input.PickUp is { } pick && pick > hotel.CheckOut;
                if (late && input.PickUp >= hotel.CheckIn || early && input.DropOff < hotel.CheckOut)
                {
                    block = "Giờ đề nghị ảnh hưởng khung quay vòng phòng. MyPet cần điều phối trực tiếp.";
                    break;
                }
                if (early && late) { block = "Gửi từng thay đổi giờ để MyPet xác nhận riêng chi phí."; break; }
                if (early || late)
                {
                    var category = early ? "EARLY_CHECKIN" : "LATE_CHECKOUT";
                    (fee, feeTerms) = await EstimateTimeFee(b, category, early ? input.DropOff!.Value : input.PickUp!.Value,
                        early ? hotel.CheckIn : hotel.CheckOut, ct);
                    if (fee is null) { block = "Chưa có quy tắc phụ thu phù hợp. MyPet cần điều phối và xác nhận."; break; }
                    total += fee.Total;
                    description += $" · Phụ thu dự kiến theo giờ đề nghị: {fee.Total:N0} ₫";
                }
                if (input.DropOff is { } dropTime && b.CheckInDate.ToDateTime(dropTime) < LocalNow ||
                    input.PickUp is { } pickTime && b.CheckOutDate.ToDateTime(pickTime) < LocalNow)
                    block = "Giờ đề nghị đã qua. MyPet cần điều phối trực tiếp.";
                break;
            case "ADDON":
                var petItem = await db.BookingPetItems.AsNoTracking().SingleOrDefaultAsync(i => i.Id == input.ItemId &&
                    i.BookingId == b.Id && i.StayItemStatus != "CANCELLED" && i.StayItemStatus != "CHECKED_OUT", ct);
                if (petItem is null || input.ServiceDate is not DateOnly serviceDay || serviceDay < Today ||
                    serviceDay < b.CheckInDate || serviceDay >= b.CheckOutDate) return null;
                var option = (await AddonOptions(petItem, ct)).SingleOrDefault(x => x.ServiceId == input.AddonId);
                if (option is null || option.Unit == "PER_NIGHT" &&
                    (b.TimedDepartureLocal is not null || serviceDay != b.CheckInDate && b.BookingStatus != "CHECKED_IN") ||
                    BookingExtraRules.Quantity(option.Unit, input.Quantity, b.CheckOutDate.DayNumber - serviceDay.DayNumber) is not int quantity) return null;
                if (option.Unit is "PER_BOOKING_PET" or "PER_NIGHT" && await db.BookingAddonItems.AnyAsync(a =>
                    a.BookingPetItemId == petItem.Id && a.AddonServiceId == option.ServiceId && a.FulfillmentStatus != "CANCELLED", ct))
                    return null;
                var petName = await db.Pets.Where(p => p.Id == petItem.PetId).Select(p => p.Name).SingleAsync(ct);
                var programs = await SqlActivePricePrograms.Read(db, PriceService.Addon, serviceDay, serviceDay, ct);
                var revisions = await SqlCatalogRateRevisions.Read(db, PriceService.Addon, [option.ServiceId], serviceDay, serviceDay, ct);
                var (version, amount) = SqlCatalogRateRevisions.Pick(revisions, option.ServiceId, serviceDay, option.Price);
                var bookingMinutes = TimedStay.FromBooking(b)?.Minutes ?? (b.CheckOutDate.DayNumber - b.CheckInDate.DayNumber) * TimedStay.MinutesPerDay;
                var petsInStay = await db.BookingPetItems.CountAsync(p => p.BookingId == b.Id && p.StayItemStatus != "CANCELLED", ct);
                var rate = PricePrograms.Apply(version, amount, new(PriceService.Addon, option.ServiceId, serviceDay,
                    serviceDay == b.CheckInDate ? b.PlannedDropOffTime : null, petItem.PetSpeciesSnapshot, petItem.PetWeightKgSnapshot,
                    bookingMinutes, petsInStay), programs);
                if (rate is null) return null;
                option = option with { Price = rate.Amount, Rate = rate };
                addon = new(option, quantity, serviceDay);
                total += addon.Total;
                description = option.Unit == "PER_NIGHT"
                    ? $"{option.Name} cho {petName} · {quantity} đêm × {option.Price:N0} ₫/đêm · Từ {serviceDay:dd/MM/yyyy}"
                    : $"{option.Name} cho {petName} · {quantity} × {option.Price:N0} ₫ · {serviceDay:dd/MM/yyyy}";
                break;
            default: return null;
        }
        if (total > 1_000_000_000_000m) return null;
        var priceState = new
        {
            b.Id, b.BookingStatus, b.CheckInDate, b.CheckOutDate, b.PlannedDropOffTime, b.PlannedPickUpTime,
            b.AcceptedTermsSnapshot, input, original, total, quote = quote?.Fingerprint, addon, fee, block
        };
        var fingerprint = Convert.ToHexString(SHA256.HashData(feeTerms is null ? JsonSerializer.SerializeToUtf8Bytes(priceState) :
            JsonSerializer.SerializeToUtf8Bytes(new { priceState, feeTerms })));
        return new(new(b.Id, input, original, total, b.CheckInDate, TimedStay.FromBooking(b)?.DepartureDate ?? b.CheckOutDate,
            b.PlannedDropOffTime, b.PlannedPickUpTime,
            description, block, fingerprint, b.AcceptedTermsSnapshot)
        {
            TimeFee = fee, TimeFeeTerms = feeTerms, RevisedCharges = quote is null ? [] : ChangeCharges(quote)
        }, quote, addon, fee);
    }

    internal static StayChargeRow[] ChangeCharges(StayQuote quote)
    {
        var rows = quote.Lines.Select(x => new StayChargeRow(x.Shared ? "Phần ở chung" : "Giá phòng", x.PetName,
            quote.Timing is null ? quote.Nights : 1, quote.Timing is null ? x.ChargedNightlyRate : quote.LineAmount(x),
            quote.LineAmount(x), "ROOM") { IsTimed = quote.Timing is not null }).ToList();
        rows.AddRange(quote.Addons.Select(x => new StayChargeRow(x.Date is { } day ? $"{x.Option.Name} · {day:dd/MM/yyyy}" : x.Option.Name,
            quote.Lines.Single(p => p.PetId == x.Option.PetId).PetName, x.Quantity, x.Option.Price, x.Total, "ADDON_SERVICE")));
        rows.AddRange(quote.Fees.Select(x => new StayChargeRow(x.Name, null, x.Quantity, x.UnitAmount, x.Total, x.Category)));
        if (quote.Promotion is { } promo) rows.Add(new($"Ưu đãi {promo.Code}", null, 1, -promo.Discount, -promo.Discount, "PROMO_DISCOUNT"));
        return rows.ToArray();
    }

    private static string Print(TimeOnly? time) => time?.ToString("HH:mm") ?? "chờ xác nhận";

    private async Task<(QuotedFee? Fee, StayTimeFeeTerms? Terms)> EstimateTimeFee(Booking b, string category, TimeOnly time,
        TimeOnly standard, CancellationToken ct)
    {
        var day = category == "EARLY_CHECKIN" ? b.CheckInDate : b.CheckOutDate;
        var rules = await db.SurchargeRules.AsNoTracking().Where(r => r.IsActive && r.IsPubliclyListed &&
            r.RuleCategory == category && (r.AppliesFromDate == null || r.AppliesFromDate <= day) &&
            (r.AppliesToDate == null || r.AppliesToDate >= day) &&
            (r.TriggerTimeStart == null || r.TriggerTimeStart <= time) &&
            (r.TriggerTimeEnd == null || time < r.TriggerTimeEnd)).Take(2).ToArrayAsync(ct);
        if (rules.Length != 1) return (null, null);
        var rule = rules[0];
        var quantity = rule.CalculationMethod == "PER_HOUR" ? decimal.Ceiling((decimal)Math.Abs((time - standard).TotalMinutes) / 60) : 1;
        var unit = rule.CalculationMethod == "PERCENT_OF_BASE_NIGHT"
            ? decimal.Ceiling(b.SubtotalRoomAmount / Math.Max(1, b.NightsCount) * rule.RatePercent!.Value / 100)
            : rule.FlatAmountVnd!.Value;
        return (new(rule.Id, rule.Name, category, quantity, unit),
            new(rule.CalculationMethod, standard, rule.TriggerTimeStart, rule.TriggerTimeEnd));
    }

    private async Task<string?> Apply(Booking b, Proposal change, Guid user, string reason, CancellationToken ct)
    {
        var input = change.Preview.Input;
        var now = Now;
        var previous = b.BookingStatus;
        switch (input.Kind)
        {
            case "CANCELLATION":
                await ReleaseRoom(b.Id, reason, now, ct);
                var pets = await db.BookingPetItems.Where(i => i.BookingId == b.Id).ToArrayAsync(ct);
                var ids = pets.Select(p => p.Id).ToArray();
                foreach (var pet in pets) pet.StayItemStatus = "CANCELLED";
                var cancelledServices = await db.BookingAddonItems.Where(a =>
                    ids.Contains(a.BookingPetItemId) && a.FulfillmentStatus == "SCHEDULED").ToArrayAsync(ct);
                await GroomingHotelLinks.ReleaseAppointments(db, cancelledServices, user, now, reschedule: false, ct);
                foreach (var service in cancelledServices)
                    service.FulfillmentStatus = "CANCELLED";
                var redemptions = await db.PromotionRedemptions.Where(x => x.BookingId == b.Id &&
                    x.RedemptionStatus == "RESERVED_ON_QUOTE").ToArrayAsync(ct);
                foreach (var redemption in redemptions)
                {
                    redemption.RedemptionStatus = "RELEASED";
                    redemption.ReleasedAtUtc = now;
                    redemption.ReleaseReason = "Booking đã hủy.";
                }
                b.BookingStatus = "CANCELLED";
                b.CancelledAtUtc = now;
                b.CancellationReason = reason;
                break;
            case "DATE_CHANGE":
                if (change.Quote is not { } quote) return "Chưa tính được báo giá mới.";
                var problem = await ReplaceDates(b, quote, user, reason, now, ct);
                if (problem is not null) return problem;
                break;
            case "TIME_CHANGE":
                if (input.DropOff is { } drop) b.PlannedDropOffTime = drop;
                if (input.PickUp is { } pick) b.PlannedPickUpTime = pick;
                break;
            case "ADDON":
                if (change.Addon is not { } addon || input.ItemId is not Guid item) return "Không tìm thấy dịch vụ.";
                SqlBookingService.AddBookingAddon(db, b.Id, item, addon, "DURING_STAY", user, now);
                b.SubtotalAddonAmount += addon.Total;
                b.FinalTotalAmount += addon.Total;
                break;
        }
        if (b.BookingStatus == "PENDING") b.RequiredDepositAmount = StayPricing.Deposit(b.FinalTotalAmount);
        var (balance, _) = await SqlPaymentService.ReadBookingBalanceAsync(db, b, now, ct);
        if (b.BookingStatus == "CANCELLED") b.PaymentStatus = balance.NetReceived > 0 ? "PARTIALLY_PAID" : "UNPAID";
        else if (b.BookingStatus != "PENDING") b.PaymentStatus = balance.Status;
        b.UpdatedAtUtc = now;
        var note = $"Duyệt {change.Preview.Description}. {reason}";
        db.BookingStatusHistories.Add(new()
        {
            BookingId = b.Id, FromStatus = previous, ToStatus = b.BookingStatus, ChangedByUserId = user, ChangedAtUtc = now,
            Note = note[..Math.Min(500, note.Length)]
        });
        return null;
    }

    private async Task ReleaseRoom(Guid booking, string reason, DateTime now, CancellationToken ct)
    {
        var allocations = await db.RoomAllocations.Where(a => a.AllocationStatus == "ACTIVE" &&
            db.BookingPetItems.Any(i => i.Id == a.BookingPetItemId && i.BookingId == booking)).ToArrayAsync(ct);
        if (allocations.Length == 0) return;
        var ids = allocations.Select(a => a.Id).ToArray();
        var nights = await db.RoomAllocationNights.Where(n => ids.Contains(n.RoomAllocationId))
            .Select(n => new { n.RoomId, n.StayDate }).Distinct().ToArrayAsync(ct);
        await db.RoomAllocationNights.Where(n => ids.Contains(n.RoomAllocationId)).ExecuteDeleteAsync(ct);
        foreach (var night in nights)
            await db.RoomNightOwnerships.Where(o => o.RoomId == night.RoomId && o.StayDate == night.StayDate &&
                !db.RoomAllocationNights.Any(n => n.RoomId == o.RoomId && n.StayDate == o.StayDate)).ExecuteDeleteAsync(ct);
        foreach (var allocation in allocations)
        {
            allocation.AllocationStatus = "RELEASED";
            allocation.EffectiveToDate = allocation.AllocatedFromDate;
            allocation.ReleasedAtUtc = now;
            allocation.ReleaseReason = reason[..Math.Min(300, reason.Length)];
        }
    }

    private async Task<string?> ReplaceDates(Booking b, StayQuote quote, Guid user, string reason, DateTime now, CancellationToken ct)
    {
        var pets = await db.BookingPetItems.Where(i => i.BookingId == b.Id && i.StayItemStatus != "CANCELLED")
            .OrderBy(i => i.PetId).ToArrayAsync(ct);
        var type = await availability.PublishedRoomType(quote.RoomTypeId, ct);
        if (type is null || pets.Length != quote.Lines.Count) return "Danh sách bé hoặc loại phòng đã đổi.";
        Room? room = null;
        if (b.BookingStatus == "CONFIRMED")
        {
            var available = await availability.VacantRooms(type, quote.From, quote.To, pets.Length, ct, b.Id, quote.Timing);
            room = available.FirstOrDefault();
            if (room is null) return "Không còn phòng hợp lệ cho toàn bộ các bé.";
        }
        var newDeposit = b.BookingStatus == "PENDING" ? StayPricing.Deposit(quote.Total) : Math.Min(b.RequiredDepositAmount, quote.Total);
        var redemption = quote.Promotion is { } offer ? await db.PromotionRedemptions.SingleOrDefaultAsync(r =>
            r.BookingId == b.Id && r.PromotionCodeId == offer.Id && r.RedemptionStatus != "RELEASED", ct) : null;
        if (quote.Promotion is not null && redemption is null) return "Ưu đãi trên đơn cần được đối chiếu trước khi đổi lịch.";
        await ReleaseRoom(b.Id, reason, now, ct);
        var old = await db.BookingChargeLines.Where(x => x.BookingId == b.Id && x.IsActive).ToArrayAsync(ct);
        foreach (var line in old) { line.IsActive = false; line.SupersededAtUtc = now; }
        var petItemIds = pets.Select(x => x.Id).ToArray();
        var scheduled = await db.BookingAddonItems.Where(x => petItemIds.Contains(x.BookingPetItemId) &&
            x.FulfillmentStatus == "SCHEDULED").ToArrayAsync(ct);
        await GroomingHotelLinks.ReleaseAppointments(db, scheduled, user, now, reschedule: true, ct);
        foreach (var service in scheduled) service.FulfillmentStatus = "CANCELLED";
        await db.SaveChangesAsync(ct);
        b.CheckInDate = quote.From;
        b.CheckOutDate = quote.To;
        if (quote.Timing is { } timing)
        {
            b.PlannedDropOffTime = timing.DropOff;
            b.PlannedPickUpTime = timing.PickUp;
            b.TimedDepartureLocal = timing.End;
            b.AcceptedTermsSnapshot = SnapshotTerms(quote, now, ReadTerms(b.AcceptedTermsSnapshot));
        }
        b.SubtotalRoomAmount = quote.RoomAmount;
        b.SubtotalAddonAmount = quote.Addons.Sum(a => a.Total);
        b.SubtotalSurchargeAmount = quote.Fees.Sum(f => f.Total);
        b.DiscountAmount = quote.Promotion?.Discount ?? 0;
        b.FinalTotalAmount = quote.Total;
        b.RequiredDepositAmount = newDeposit;
        if (room is not null && quote.Timing is null)
            for (var night = quote.From; night < quote.To; night = night.AddDays(1))
                db.RoomNightOwnerships.Add(new() { RoomId = room.Id, StayDate = night, CustomerId = b.CustomerId, ClaimedAtUtc = now });
        for (var i = 0; i < pets.Length; i++)
        {
            var pet = pets[i];
            var price = quote.Lines.Single(l => l.PetId == pet.PetId);
            pet.PetWeightKgSnapshot = price.WeightKg;
            pet.AppliedPricingTierId = price.TierId;
            pet.QuotedBaseNightlyRate = price.BaseNightlyRate;
            pet.QuotedSharedNightlyRate = price.Shared ? price.ChargedNightlyRate : null;
            foreach (var addon in quote.Addons.Where(a => a.Option.PetId == pet.PetId))
                SqlBookingService.AddBookingAddon(db, b.Id, pet.Id, addon, "AT_BOOKING", user, now, "MODIFICATION");
            if (room is null) { AddRoomLine(null, quote.Timing is null ? quote.Nights : 1); continue; }
            var allocation = new RoomAllocation
            {
                Id = Guid.NewGuid(), BookingPetItemId = pet.Id, PetId = pet.PetId, RoomId = room.Id, SlotNumber = i + 1,
                AllocatedFromDate = quote.From, AllocatedToDate = quote.To, EffectiveToDate = quote.To, AllocationStatus = "ACTIVE",
                AllocatedByUserId = user, AllocatedAtUtc = now
            };
            db.RoomAllocations.Add(allocation);
            if (quote.Timing is not null) { AddRoomLine(null, 1); continue; }
            for (var date = quote.From; date < quote.To; date = date.AddDays(1))
            {
                db.RoomAllocationNights.Add(new()
                {
                    RoomAllocationId = allocation.Id, RoomId = room.Id, PetId = pet.PetId, CustomerId = b.CustomerId,
                    SlotNumber = allocation.SlotNumber, AllocatedFromDate = quote.From, AllocatedToDate = quote.To, StayDate = date
                });
                AddRoomLine(date, 1);
            }
            void AddRoomLine(DateOnly? date, int count) => db.BookingChargeLines.Add(new()
            {
                BookingId = b.Id, BookingPetItemId = pet.Id, PhysicalRoomId = room?.Id, StayDate = date,
                LineType = price.Shared ? "ROOM_SHARED_PET" : "ROOM_BASE", Description = "Giá phòng theo lịch đã đổi",
                SourceRuleId = price.TierId, PriceSnapshot = quote.PriceSnapshot(price),
                Quantity = count, UnitAmount = quote.Timing is null ? price.ChargedNightlyRate : quote.LineAmount(price),
                LineAmount = quote.Timing is null ? price.ChargedNightlyRate * count : quote.LineAmount(price),
                CreatedStage = room is null ? "INITIAL_QUOTE" : "MODIFICATION", CreatedByUserId = user, CreatedAtUtc = now
            });
        }
        foreach (var fee in quote.Fees)
            db.BookingChargeLines.Add(new()
            {
                BookingId = b.Id, LineType = fee.Category, SourceRuleId = fee.Id, Description = fee.Name,
                Quantity = fee.Quantity, UnitAmount = fee.UnitAmount, LineAmount = fee.Total, CreatedStage = "MODIFICATION",
                CreatedByUserId = user, CreatedAtUtc = now
            });
        if (quote.Promotion is { } promotion && redemption is not null)
        {
            redemption.DiscountAmountSnapshot = promotion.Discount;
            db.BookingChargeLines.Add(new()
            {
                BookingId = b.Id, LineType = "PROMO_DISCOUNT", SourceRuleId = promotion.Id, Description = $"Ưu đãi {promotion.Code}",
                Quantity = 1, UnitAmount = -promotion.Discount, LineAmount = -promotion.Discount, CreatedStage = "MODIFICATION",
                CreatedByUserId = user, CreatedAtUtc = now
            });
        }
        return null;
    }
}
