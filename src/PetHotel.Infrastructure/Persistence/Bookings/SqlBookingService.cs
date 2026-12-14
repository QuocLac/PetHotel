using System.Data;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Catalog;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Pets;

namespace PetHotel.Infrastructure.Persistence.Bookings;

/// <summary>Booking write lifecycle, owner/assignee reads and transactional room-night confirmation.</summary>
public sealed class SqlBookingService(
    AppDbContext db, SqlStayAvailabilityService availability, IApplicationLockManager locks, TimeProvider clock)
{
    private DateTime UtcNow => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<Pet>> OwnPets(Guid userId, CancellationToken ct = default)
    {
        var owner = await db.CustomerProfiles.AsNoTracking().Where(x => x.UserId == userId).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);
        return owner is null ? [] : await db.Pets.AsNoTracking().Where(p => p.CustomerId == owner && p.IsActive)
            .OrderBy(p => p.Name).Take(50).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> OwnPetPortraits(Guid userId, CancellationToken ct)
    {
        var photos = SqlPetMediaService.VisiblePetPhotos(db);
        var rows = await (from pet in db.Pets.AsNoTracking()
            join owner in db.CustomerProfiles.AsNoTracking() on pet.CustomerId equals owner.Id
            where owner.UserId == userId && pet.IsActive
            select new {
                pet.Id,
                PhotoId = photos.Where(photo => photo.PetId == pet.Id)
                    .OrderByDescending(photo => photo.MediaAssetId == pet.AvatarMediaAssetId)
                    .ThenBy(photo => photo.CreatedAtUtc).ThenBy(photo => photo.MediaAssetId)
                    .Select(photo => (Guid?)photo.MediaAssetId).FirstOrDefault()
            }).ToArrayAsync(ct);
        return rows.Where(row => row.PhotoId.HasValue).ToDictionary(row => row.Id, row => row.PhotoId!.Value);
    }

    public async Task<BookingOutcome> Submit(Guid userId, BookingSubmission request, CancellationToken ct = default)
    {
        if (!availability.ValidPeriod(request.From, request.To, request.Timing) || request.PetIds is null ||
            request.Note?.Length > 1000 || request.SubmissionKey.Length != 24 ||
            !request.SubmissionKey.All(Uri.IsHexDigit) || request.ExpectedQuoteFingerprint.Length != 64) return new(422, "Ngày, thú cưng hoặc biểu mẫu không hợp lệ.");
        var owner = await db.CustomerProfiles.AsNoTracking().Where(x => x.UserId == userId).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (owner is null) return new(403, "Không có hồ sơ khách hàng.");
        var submissionKey = request.SubmissionKey.ToUpperInvariant();
        var legacyCode = "BKO-" + submissionKey;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var locked = await locks.AcquireAsync(ApplicationLockResource.Inventory, cancellationToken: ct);
        if (!locked.IsAcquired) return new(409, "Lịch lưu trú đang thay đổi. Vui lòng thử lại.");
        var existing = await db.Bookings.AsNoTracking()
            .Where(x => x.CustomerId == owner && (x.SubmissionKey == submissionKey || x.BookingCode == legacyCode))
            .Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);
        if (existing is not null) return new(200, "Yêu cầu đã được ghi nhận.", existing);
        var quoted = await availability.Quote(userId, request.RoomTypeId, request.From, request.To,
            request.PetIds, ct, request.Options, timing: request.Timing);
        if (quoted.Quote is not { } quote || !quoted.ExtrasValid) return new(quoted.Status, quoted.Message);
        if (!string.Equals(request.ExpectedQuoteFingerprint, quote.Fingerprint, StringComparison.Ordinal))
            return new(409, "Giá hoặc thông tin của các bé đã đổi. Xem lại tổng tiền trước khi gửi.");
        var nights = quote.Nights;
        var total = quote.Total;
        var now = UtcNow;
        var booking = new Booking {
            Id = Guid.NewGuid(), SubmissionKey = submissionKey, CustomerId = owner.Value, CheckInDate = request.From,
            CheckOutDate = request.To, BookingStatus = "PENDING", PaymentStatus = "UNPAID",
            CurrencyCode = "VND", CustomerNote = request.Note?.Trim(), SubtotalRoomAmount = quote.RoomAmount,
            SubtotalAddonAmount = quote.Addons.Sum(a => a.Total), SubtotalSurchargeAmount = quote.Fees.Sum(f => f.Total),
            DiscountAmount = quote.Promotion?.Discount ?? 0, AppliedPromotionCodeId = quote.Promotion?.Id,
            AppliedPromoCodeSnapshot = quote.Promotion?.Code, PlannedDropOffTime = quote.Timing?.DropOff ?? quote.Terms?.DropOff,
            PlannedPickUpTime = quote.Timing?.PickUp ?? quote.Terms?.PickUp, TimedDepartureLocal = quote.Timing?.End,
            AcceptedTermsSnapshot = SqlBookingChanges.SnapshotTerms(quote, now),
            FinalTotalAmount = total, RequiredDepositAmount = quote.RequiredDeposit, SubmittedAtUtc = now, UpdatedAtUtc = now
        };
        db.Bookings.Add(booking);
        foreach (var price in quote.Lines)
        {
            var item = new BookingPetItem {
                Id = Guid.NewGuid(), BookingId = booking.Id, CustomerId = owner.Value, PetId = price.PetId,
                RequestedRoomTypeId = quote.RoomTypeId, PetSpeciesSnapshot = price.Species,
                PetWeightKgSnapshot = price.WeightKg, AppliedPricingTierId = price.TierId,
                RoomShareGroupNo = 1, QuotedBaseNightlyRate = price.BaseNightlyRate,
                QuotedSharedNightlyRate = price.Shared ? price.ChargedNightlyRate : null,
                StayItemStatus = "PENDING"
            };
            db.BookingPetItems.Add(item);
            foreach (var addon in quote.Addons.Where(a => a.Option.PetId == item.PetId))
                AddBookingAddon(db, booking.Id, item.Id, addon, "AT_BOOKING", userId, now);
            db.BookingChargeLines.Add(new BookingChargeLine {
                Id = Guid.NewGuid(), BookingId = booking.Id, BookingPetItemId = item.Id,
                LineType = price.Shared ? "ROOM_SHARED_PET" : "ROOM_BASE", Description = "Giá phòng đã xem cho " + price.PetName,
                SourceRuleId = price.TierId, PriceSnapshot = quote.PriceSnapshot(price),
                Quantity = quote.Timing is null ? nights : 1,
                UnitAmount = quote.Timing is null ? price.ChargedNightlyRate : quote.LineAmount(price),
                LineAmount = quote.LineAmount(price),
                CreatedStage = "INITIAL_QUOTE", IsActive = true, CreatedAtUtc = now
            });
        }
        foreach (var fee in quote.Fees)
            db.BookingChargeLines.Add(new()
            {
                BookingId = booking.Id, LineType = fee.Category, SourceRuleId = fee.Id, Description = fee.Name,
                Quantity = fee.Quantity, UnitAmount = fee.UnitAmount, LineAmount = fee.Total,
                CreatedStage = "INITIAL_QUOTE", CreatedByUserId = userId, CreatedAtUtc = now
            });
        if (quote.Promotion is { } promo)
        {
            db.PromotionRedemptions.Add(new()
            {
                BookingId = booking.Id, CustomerId = booking.CustomerId, PromotionCodeId = promo.Id,
                RedemptionStatus = "RESERVED_ON_QUOTE", DiscountAmountSnapshot = promo.Discount, RedeemedAtUtc = now
            });
            db.BookingChargeLines.Add(new()
            {
                BookingId = booking.Id, LineType = "PROMO_DISCOUNT", SourceRuleId = promo.Id, Description = $"Ưu đãi {promo.Code}",
                Quantity = 1, UnitAmount = -promo.Discount, LineAmount = -promo.Discount,
                CreatedStage = "INITIAL_QUOTE", CreatedByUserId = userId, CreatedAtUtc = now
            });
        }
        db.BookingStatusHistories.Add(new BookingStatusHistory {
            BookingId = booking.Id, ToStatus = "PENDING", ChangedByUserId = userId,
            ChangedAtUtc = now, Note = "Yêu cầu chưa giữ phòng; hồ sơ y tế sẽ kiểm tra trước nhận bé."
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(201, "Yêu cầu đang chờ duyệt, chưa giữ phòng hoặc thanh toán.", booking.Id);
    }

    internal static void AddBookingAddon(AppDbContext db, Guid booking, Guid item, QuotedAddon addon,
        string stage, Guid user, DateTime now, string? chargeStage = null)
    {
        var id = Guid.NewGuid();
        db.BookingAddonItems.Add(new()
        {
            Id = id, BookingPetItemId = item, AddonServiceId = addon.Option.ServiceId, AddedStage = stage,
            ScheduledForDate = addon.Date, Quantity = addon.Quantity, ServiceNameSnapshot = addon.Option.Name,
            PricingUnitSnapshot = addon.Option.Unit, UnitPriceSnapshot = addon.Option.Price, LineTotalAmount = addon.Total
        });
        db.BookingChargeLines.Add(new()
        {
            BookingId = booking, BookingPetItemId = item, LineType = "ADDON_SERVICE",
            Description = addon.Option.Name, Quantity = addon.Quantity, UnitAmount = addon.Option.Price, LineAmount = addon.Total,
            SourceRuleId = addon.Option.Rate?.BaseVersion, PriceSnapshot = addon.Option.Rate?.Snapshot(),
            PricingMutationKey = $"ADDON:{id:N}", CreatedStage = chargeStage ?? (stage == "AT_BOOKING" ? "INITIAL_QUOTE" : "MODIFICATION"),
            CreatedByUserId = user, CreatedAtUtc = now
        });
    }

    public async Task<BookingListPage> List(string role, Guid userId, BookingListQuery query, CancellationToken ct = default)
    {
        query = query with
        {
            Q = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim(),
            Page = Math.Max(1, query.Page),
            PageSize = BookingListQuery.PageSizes.Contains(query.PageSize) ? query.PageSize : BookingListQuery.DefaultPageSize,
            Sort = role == "CUSTOMER" && query.Sort is "oldest" or "arrival" ? query.Sort : null
        };
        var allowedStatuses = role == "STAFF" ? BookingListQuery.StaffStatuses : BookingListQuery.StayStatuses;
        var attentionOnly = role == "ADMIN" && query.Status == BookingListQuery.NeedsAttention;
        if (query.From > query.To)
            return new(query, [], 0, "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        if (query.Q?.Length > BookingListQuery.SearchLimit)
            return new(query, [], 0, "Từ khóa tìm kiếm tối đa 100 ký tự.");
        if ((query.Status is not null && !attentionOnly && !allowedStatuses.Contains(query.Status)) ||
            (query.Payment is not null && !BookingListQuery.PaymentStatuses.Contains(query.Payment)))
            return new(query, [], 0, "Vui lòng chọn trạng thái từ danh sách bộ lọc.");
        if (role == "STAFF" && !await ActiveStaff(userId, ct))
            return new(query with { Page = 1 }, [], 0);

        var bookings = VisibleBookings(role, userId);
        if (query.Q is { } keyword)
        {
            var name = keyword.Replace('đ', 'd').Replace('Đ', 'D');
            bookings = bookings.Where(booking =>
                EF.Functions.Collate(booking.BookingCode, "Latin1_General_100_CI_AI").Contains(keyword) ||
                (from item in db.BookingPetItems
                 join pet in db.Pets on item.PetId equals pet.Id
                 where item.BookingId == booking.Id && pet.CustomerId == booking.CustomerId &&
                     EF.Functions.Collate(pet.Name.Replace("đ", "d").Replace("Đ", "D"),
                         "Latin1_General_100_CI_AI").Contains(name)
                 select item.Id).Any());
        }
        var heldBookings = db.BookingPetItems.Where(i => i.StayItemStatus == "ALLOCATED" && i.IntakeHoldReason != null)
            .Select(i => i.BookingId);
        if (attentionOnly)
            bookings = bookings.Where(b => heldBookings.Contains(b.Id));
        else if (query.Status is { } status)
            bookings = bookings.Where(b => b.BookingStatus == status);
        if (query.Payment is { } payment)
            bookings = bookings.Where(b => b.PaymentStatus == payment);
        if (query.From is { } from)
        {
            var start = from.ToDateTime(TimeOnly.MinValue);
            bookings = bookings.Where(b => b.TimedDepartureLocal != null ? b.TimedDepartureLocal > start : b.CheckOutDate > from);
        }
        if (query.To is { } to)
            bookings = bookings.Where(b => b.CheckInDate <= to);

        var total = await bookings.CountAsync(ct);
        query = query with { Page = Math.Min(query.Page, BookingListPage.CountPages(total, query.PageSize)) };
        if (total == 0) return new(query, [], total);

        var ordered = role switch
        {
            "ADMIN" => bookings
                .OrderBy(b => heldBookings.Contains(b.Id) ? 0 : b.BookingStatus == "PENDING" ? 1 :
                    b.BookingStatus == "CONFIRMED" ? 2 : b.BookingStatus == "CHECKED_IN" ? 3 : 4)
                .ThenBy(b => heldBookings.Contains(b.Id) || b.BookingStatus == "PENDING" || b.BookingStatus == "CONFIRMED"
                    ? b.CheckInDate : b.BookingStatus == "CHECKED_IN"
                        ? b.TimedDepartureLocal.HasValue ? DateOnly.FromDateTime(b.TimedDepartureLocal.Value) : b.CheckOutDate
                        : (DateOnly?)null)
                .ThenBy(b => b.BookingStatus == "CHECKED_IN" ? b.PlannedPickUpTime : b.PlannedDropOffTime)
                .ThenByDescending(b => b.SubmittedAtUtc),
            "STAFF" => bookings.OrderBy(b => b.CheckInDate).ThenBy(b => b.PlannedDropOffTime).ThenBy(b => b.CheckOutDate),
            _ when query.Sort == "arrival" => bookings.OrderBy(b => b.CheckInDate)
                .ThenBy(b => b.PlannedDropOffTime).ThenByDescending(b => b.SubmittedAtUtc),
            _ when query.Sort == "oldest" => bookings.OrderBy(b => b.SubmittedAtUtc),
            _ => bookings.OrderByDescending(b => b.SubmittedAtUtc)
        };
        var page = ordered.ThenBy(b => b.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        return new(query, await ReadViews(page, role, ct), total);
    }

    public async Task<BookingView?> Detail(string role, Guid userId, Guid id, CancellationToken ct = default)
    {
        if (role == "STAFF" && !await ActiveStaff(userId, ct)) return null;
        var items = await ReadViews(VisibleBookings(role, userId).Where(b => b.Id == id), role, ct);
        return items.SingleOrDefault();
    }

    public async Task<BookingCareJourney?> CareJourney(string role, Guid userId, Guid id, CancellationToken ct)
    {
        var booking = await Detail(role, userId, id, ct);
        if (booking is null || !BookingCareJourney.IsTrackable(booking.Status)) return null;
        return new(booking, await ReadCarePets(booking.PetPreviews, role, ct));
    }

    private async Task<IReadOnlyList<BookingCarePet>> ReadCarePets(IReadOnlyList<BookingPetPreview> pets, string role,
        CancellationToken ct)
    {
        var ids = pets.Where(p => p.StayItemStatus != "CANCELLED").Select(p => p.ItemId).ToArray();
        if (ids.Length == 0) return [];
        var stays = await db.StayRecords.AsNoTracking().Where(s => ids.Contains(s.BookingPetItemId))
            .Select(s => new { s.Id, s.BookingPetItemId, s.CheckedInAtUtc, s.CheckedOutAtUtc, s.StayStatus,
                Updates = db.CareLogs.AsNoTracking().Where(e => role != "ADMIN" && e.StayRecordId == s.Id &&
                        (role == "STAFF" || e.IsVisibleToCustomer))
                    .OrderByDescending(e => e.PerformedAtUtc).ThenByDescending(e => e.Id).Take(4)
                    .Select(e => new BookingCareUpdate(e.CareType, e.SummaryNote, e.PerformedAtUtc, e.IsVisibleToCustomer)).ToArray()
            }).ToDictionaryAsync(s => s.BookingPetItemId, ct);

        return pets.Where(p => p.StayItemStatus != "CANCELLED").Select(p =>
        {
            var stay = stays.GetValueOrDefault(p.ItemId);
            return new BookingCarePet(p, stay?.CheckedInAtUtc, stay?.CheckedOutAtUtc, stay?.StayStatus, stay?.Updates ?? []);
        }).ToArray();
    }

    private IQueryable<Booking> VisibleBookings(string role, Guid userId)
    {
        var bookings = db.Bookings.AsNoTracking();
        return role switch
        {
            "CUSTOMER" => bookings.Where(b => db.CustomerProfiles.Any(c => c.Id == b.CustomerId && c.UserId == userId)),
            "STAFF" => bookings.Where(b => b.ResponsibleStaffUserId == userId &&
                (b.BookingStatus == "CONFIRMED" || b.BookingStatus == "CHECKED_IN" || b.BookingStatus == "CHECKED_OUT")),
            "ADMIN" => bookings,
            _ => bookings.Where(_ => false)
        };
    }

    private async Task<BookingView[]> ReadViews(IQueryable<Booking> bookings, string role, CancellationToken ct)
    {
        var rows = await bookings.Select(booking => new
        {
            booking.Id, booking.BookingCode, booking.CustomerId, booking.BookingStatus, booking.CheckInDate,
            booking.CheckOutDate, booking.TimedDepartureLocal, booking.FinalTotalAmount, booking.PaymentStatus,
            booking.ResponsibleStaffUserId, booking.RejectionReason, booking.SubmittedAtUtc,
            booking.ActualCheckOutAtUtc, booking.PlannedDropOffTime, booking.PlannedPickUpTime
        }).ToArrayAsync(ct);
        if (rows.Length == 0) return [];

        var ids = rows.Select(row => row.Id).ToArray();
        var photos = SqlPetMediaService.VisiblePetPhotos(db);
        var previews = await (from item in db.BookingPetItems.AsNoTracking()
            join pet in db.Pets.AsNoTracking() on new { item.PetId, item.CustomerId } equals new { PetId = pet.Id, pet.CustomerId }
            where ids.Contains(item.BookingId)
            orderby pet.Name, pet.Id
            select new { item.BookingId, Pet = new BookingPetPreview(pet.Id, pet.Name, pet.Species,
                role == "ADMIN" ? null : photos.Where(photo => photo.PetId == pet.Id)
                    .OrderByDescending(photo => photo.MediaAssetId == pet.AvatarMediaAssetId)
                    .ThenBy(photo => photo.CreatedAtUtc).ThenBy(photo => photo.MediaAssetId)
                    .Select(photo => (Guid?)photo.MediaAssetId).FirstOrDefault())
                {
                    ItemId = item.Id, StayItemStatus = item.StayItemStatus,
                    NeedsIntakeAttention = role != "CUSTOMER" && item.StayItemStatus == "ALLOCATED" && item.IntakeHoldReason != null
                }
            }).ToArrayAsync(ct);
        var petsByBooking = previews.ToLookup(row => row.BookingId, row => row.Pet);
        var roomDetails = await db.Bookings.AsNoTracking().Where(booking => ids.Contains(booking.Id)).Select(booking => new
        {
            booking.Id,
            RoomCode = (from item in db.BookingPetItems
            join allocation in db.RoomAllocations.AsNoTracking() on item.Id equals allocation.BookingPetItemId
            join r in db.Rooms.AsNoTracking() on allocation.RoomId equals r.Id
            where item.BookingId == booking.Id && (allocation.AllocationStatus == "ACTIVE" ||
                booking.BookingStatus == "CHECKED_OUT" && allocation.AllocationStatus == "COMPLETED")
            orderby r.RoomCode, item.Id
                select r.RoomCode).FirstOrDefault(),
            PhotoId = role == "ADMIN" ? (from item in db.BookingPetItems
                join type in db.RoomTypes.AsNoTracking() on item.RequestedRoomTypeId equals type.Id
                join media in db.RoomTypeMedias.AsNoTracking() on type.Id equals media.RoomTypeId
                join asset in CatalogQueries.Assets(db).AsNoTracking() on media.MediaAssetId equals asset.Id
                where item.BookingId == booking.Id && type.IsActive && type.IsPublished &&
                    media.Caption != null && (media.Caption.StartsWith("[ACTUAL] ") || media.Caption.StartsWith("[ILLUSTRATION] "))
                orderby media.IsPrimary descending, media.SortOrder, media.MediaAssetId
                select (Guid?)asset.Id).FirstOrDefault() : null
        }).ToDictionaryAsync(row => row.Id, ct);

        return rows.Select(row =>
        {
            var pets = petsByBooking[row.Id].ToArray();
            var room = roomDetails.GetValueOrDefault(row.Id);
            var timing = row.TimedDepartureLocal is { } end && row.PlannedDropOffTime is { } dropOff
                ? new TimedStay(row.CheckInDate.ToDateTime(dropOff), end) : null;
            return new BookingView(row.Id, row.BookingCode, row.CustomerId, row.BookingStatus, row.CheckInDate,
                timing?.DepartureDate ?? row.CheckOutDate, row.FinalTotalAmount, row.PaymentStatus, row.ResponsibleStaffUserId,
                row.RejectionReason, room?.RoomCode, pets.Select(pet => pet.Name).ToArray(), row.SubmittedAtUtc)
            {
                PetPreviews = pets, RoomPhotoId = room?.PhotoId, ActualCheckOutAtUtc = row.ActualCheckOutAtUtc,
                DropOff = row.PlannedDropOffTime, PickUp = row.PlannedPickUpTime, Timing = timing
            };
        }).ToArray();
    }

    private async Task<bool> ActiveStaff(Guid id, CancellationToken ct) =>
        await (from p in db.StaffProfiles.AsNoTracking() join u in db.Users.AsNoTracking() on p.UserId equals u.Id
            join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where u.Id == id && p.IsActiveDuty && u.AccountStatus == "ACTIVE" && r.NormalizedName == "STAFF"
            select u.Id).AnyAsync(ct);

    public async Task<IReadOnlyList<StaffChoice>> Staff(CancellationToken ct) =>
        await (from p in db.StaffProfiles.AsNoTracking() join u in db.Users.AsNoTracking() on p.UserId equals u.Id
            join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
            join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where p.IsActiveDuty && u.AccountStatus == "ACTIVE" && r.NormalizedName == "STAFF"
            orderby u.FullName select new StaffChoice(u.Id, u.FullName)).Distinct().ToArrayAsync(ct);

    public async Task<IReadOnlyList<RoomChoice>> RoomsFor(Guid bookingId, CancellationToken ct)
    {
        var b = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == bookingId && x.BookingStatus == "PENDING", ct);
        if (b is null) return [];
        var items = await db.BookingPetItems.AsNoTracking().Where(x => x.BookingId == b.Id).ToArrayAsync(ct);
        if (items.Length == 0 || items.Select(x => x.RequestedRoomTypeId).Distinct().Count() != 1) return [];
        var type = await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == items[0].RequestedRoomTypeId, ct);
        if (type is null) return [];
        var rooms = await availability.VacantRooms(type, b.CheckInDate, b.CheckOutDate, items.Length, ct,
            timing: TimedStay.FromBooking(b));
        return rooms.Select(x => new RoomChoice(x.Id, x.RoomCode)).ToArray();
    }

    public async Task<BookingOutcome> Confirm(Guid adminId, Guid bookingId, Guid roomId, Guid staffId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var lockResult = await locks.AcquireMultipleAsync([ApplicationLockResource.Inventory, ApplicationLockResource.AdminInvariant],
            cancellationToken: ct);
        if (!lockResult.IsAcquired) return new(409, "Không thể khóa lịch phòng, vui lòng thử lại.");
        var b = await db.Bookings.FromSqlInterpolated($"SELECT * FROM dbo.Booking WITH (UPDLOCK) WHERE Id={bookingId}").SingleOrDefaultAsync(ct);
        if (b is null) return new(404, "Không có booking.");
        if (b.BookingStatus != "PENDING") return new(409, "Booking không còn chờ duyệt.");
        if (await db.BookingChangeRequests.AnyAsync(x => x.BookingId == b.Id && x.RequestStatus == "PENDING", ct))
            return new(409, "Xử lý yêu cầu thay đổi của khách trước khi xác nhận phòng.");
        var timing = TimedStay.FromBooking(b);
        if (!availability.ValidPeriod(b.CheckInDate, b.CheckOutDate, timing) || !await ActiveStaff(staffId, ct))
            return new(422, "Ngày nhận hoặc nhân viên không còn hợp lệ.");
        var items = await db.BookingPetItems.Where(x => x.BookingId == b.Id).OrderBy(x => x.PetId).ToArrayAsync(ct);
        if (items.Length == 0 || items.Select(x => x.RequestedRoomTypeId).Distinct().Count() != 1)
            return new(422, "Yêu cầu không phù hợp phân phòng đơn.");
        var itemPetIds = items.Select(i => i.PetId).ToArray();
        var conflicts = availability.Conflicts(itemPetIds, b.CheckInDate, b.CheckOutDate, timing).Where(x => x.Id != b.Id);
        if (await conflicts.AnyAsync(x => x.BookingStatus != "PENDING", ct))
            return new(409, "Có bé đã được xác nhận hoặc vẫn đang lưu trú trong khoảng ngày này.");
        var otherRequests = await db.Bookings.Where(x => x.BookingStatus == "PENDING" &&
            conflicts.Any(conflict => conflict.Id == x.Id)).AsTracking().ToArrayAsync(ct);
        var conflictingIds = otherRequests.Select(x => x.Id).ToArray();
        if (conflictingIds.Length > 0 && await db.PaymentTransactions.AnyAsync(p => conflictingIds.Contains(p.BookingId), ct))
            return new(409, "Có yêu cầu trùng lịch đã phát sinh giao dịch. Cần đối soát trước khi xác nhận phòng.");
        var currentPets = await db.Pets.AsNoTracking().Where(x => itemPetIds.Contains(x.Id)).ToArrayAsync(ct);
        if (currentPets.Length != items.Length || items.Any(i => !currentPets.Any(p =>
            p.Id == i.PetId && p.CustomerId == b.CustomerId && p.IsActive &&
            p.Species == i.PetSpeciesSnapshot && p.WeightKg == i.PetWeightKgSnapshot)))
            return new(409, "Hồ sơ thú cưng đã thay đổi, cần khách gửi lại yêu cầu.");
        var type = await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == items[0].RequestedRoomTypeId && x.IsPublished && x.IsActive, ct);
        var room = await db.Rooms.AsNoTracking().SingleOrDefaultAsync(x => x.Id == roomId, ct);
        if (type is null || room is null || room.RoomTypeId != type.Id || !StayPricing.Fits(type, currentPets))
            return new(422, "Loại phòng hoặc vật nuôi không còn phù hợp.");
        if (!(await availability.VacantRooms(type, b.CheckInDate, b.CheckOutDate, items.Length, ct,
            timing: timing)).Any(x => x.Id == room.Id))
            return new(409, "Phòng đã kín hoặc có lịch bảo trì.");

        var originalQuoteLines = await db.BookingChargeLines.Where(x =>
            x.BookingId == b.Id && x.IsActive && x.CreatedStage == "INITIAL_QUOTE" &&
            (x.LineType == "ROOM_BASE" || x.LineType == "ROOM_SHARED_PET")).ToArrayAsync(ct);
        if (originalQuoteLines.Length != items.Length || originalQuoteLines.Any(line => line.BookingPetItemId is null) ||
            originalQuoteLines.Select(line => line.BookingPetItemId).Distinct().Count() != items.Length)
            return new(409, "Bảng kê đã chấp thuận thiếu dòng giá hoặc cần đối chiếu.");
        var initial = originalQuoteLines.ToDictionary(line => line.BookingPetItemId!.Value);
        if (items.Any(item => !initial.ContainsKey(item.Id)))
            return new(409, "Bảng kê giá không khớp với các bé trong đơn.");
        decimal current = 0;
        var legacyTimedPrice = timing is not null &&
            SqlBookingChanges.ReadTerms(b.AcceptedTermsSnapshot)?.RoomPricingVersion != TimedStay.ProratedPricingVersion;
        var roomCharges = new Dictionary<Guid, decimal>();
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var agreed = initial[item.Id];
            if (agreed.PriceSnapshot is not null)
            {
                var qty = timing is null ? b.CheckOutDate.DayNumber - b.CheckInDate.DayNumber : 1;
                if (agreed.SourceRuleId != item.AppliedPricingTierId || agreed.Quantity != qty ||
                    agreed.LineAmount != agreed.UnitAmount * qty || agreed.LineType != (i == 0 ? "ROOM_BASE" : "ROOM_SHARED_PET") ||
                    (timing is null && agreed.UnitAmount != (i == 0 ? item.QuotedBaseNightlyRate : item.QuotedSharedNightlyRate)))
                    return new(409, "Chi tiết giá đã chấp thuận cần được đối chiếu.");
                roomCharges.Add(item.Id, agreed.LineAmount);
                current += agreed.LineAmount;
                continue;
            }
            var (tier, baseRate) = await availability.Price(type, item.PetWeightKgSnapshot,
                b.CheckInDate, b.CheckOutDate, ct);
            if (tier is null || baseRate != item.QuotedBaseNightlyRate || tier.Id != item.AppliedPricingTierId)
                return new(409, "Bảng giá đã đổi; cần khách chấp thuận lại trước khi xác nhận.");
            var nightly = StayPricing.Nightly(baseRate, tier.AdditionalPetPricePerNightVnd, i > 0);
            if ((i == 0 && item.QuotedSharedNightlyRate is not null) ||
                (i > 0 && item.QuotedSharedNightlyRate != nightly))
                return new(409, "Giá bé thứ hai hoặc cơ cấu báo giá đã đổi.");
            if (legacyTimedPrice && tier.PricePerHourVnd is null)
                return new(409, "Biểu giá theo giờ đã đổi. Cần khách xác nhận lại trước khi duyệt.");
            var hourly = TimedStay.HourlyForPet(TimedStay.HourlyRate(baseRate, tier.PricePerHourVnd), baseRate, nightly);
            var charge = timing is null ? nightly * (b.CheckOutDate.DayNumber - b.CheckInDate.DayNumber)
                : legacyTimedPrice ? timing.LegacyPrice(nightly, hourly) : timing.Price(nightly, hourly);
            roomCharges.Add(item.Id, charge);
            current += charge;
        }
        if (current != b.SubtotalRoomAmount ||
            current + b.SubtotalAddonAmount + b.SubtotalSurchargeAmount - b.DiscountAmount != b.FinalTotalAmount)
            return new(409, "Giá hiện tại khác tổng tiền khách đã duyệt.");
        if (originalQuoteLines.Any(line => roomCharges[line.BookingPetItemId!.Value] != line.LineAmount) ||
            originalQuoteLines.Sum(x => x.LineAmount) != current)
            return new(409, "Dòng phí ban đầu không nhất quán, không thể xác nhận an toàn.");
        var nonRoomTotal = await db.BookingChargeLines.Where(x => x.BookingId == b.Id && x.IsActive &&
            x.LineType != "ROOM_BASE" && x.LineType != "ROOM_SHARED_PET").SumAsync(x => x.LineAmount, ct);
        if (current + nonRoomTotal != b.FinalTotalAmount)
            return new(409, "Cần đối chiếu bảng kê chi phí trước khi xác nhận.");

        var now = UtcNow;
        if (b.AppliedPromotionCodeId is not null)
        {
            var reservation = await db.PromotionRedemptions.SingleOrDefaultAsync(x => x.BookingId == b.Id &&
                x.RedemptionStatus == "RESERVED_ON_QUOTE", ct);
            if (reservation is null || reservation.DiscountAmountSnapshot != b.DiscountAmount ||
                reservation.PromotionCodeId != b.AppliedPromotionCodeId)
                return new(409, "Ưu đãi đã chấp thuận cần được đối chiếu trước khi xác nhận.");
            reservation.RedemptionStatus = "APPLIED";
        }
        // Initial quote rows become inactive before confirmation rows become active.
        // Total is a snapshot, not the sum of both charge stages.
        foreach (var line in originalQuoteLines) { line.IsActive = false; line.SupersededAtUtc = now; }
        if (timing is null)
            for (var date = b.CheckInDate; date < b.CheckOutDate; date = date.AddDays(1))
                db.RoomNightOwnerships.Add(new RoomNightOwnership { RoomId = room.Id, StayDate = date, CustomerId = b.CustomerId, ClaimedAtUtc = now });
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i]; item.StayItemStatus = "ALLOCATED";
            var allocation = new RoomAllocation {
                Id = Guid.NewGuid(), BookingPetItemId = item.Id, PetId = item.PetId, RoomId = room.Id,
                SlotNumber = i + 1, AllocatedFromDate = b.CheckInDate, AllocatedToDate = b.CheckOutDate,
                EffectiveToDate = b.CheckOutDate, AllocationStatus = "ACTIVE", AllocatedByUserId = adminId,
                AllocatedAtUtc = now
            };
            db.RoomAllocations.Add(allocation);
            var agreed = initial[item.Id];
            if (timing is not null)
            {
                var charge = roomCharges[item.Id];
                db.BookingChargeLines.Add(new()
                {
                    BookingId = b.Id, BookingPetItemId = item.Id, PhysicalRoomId = room.Id,
                    LineType = i == 0 ? "ROOM_BASE" : "ROOM_SHARED_PET",
                    Description = $"Phòng {room.RoomCode} · {timing.DurationText}",
                    SourceRuleId = agreed.SourceRuleId ?? item.AppliedPricingTierId, PriceSnapshot = agreed.PriceSnapshot,
                    SupersedesChargeLineId = agreed.Id, Quantity = 1, UnitAmount = charge, LineAmount = charge, IsActive = true,
                    CreatedStage = "CONFIRMATION", CreatedByUserId = adminId, CreatedAtUtc = now
                });
                continue;
            }
            for (var date = b.CheckInDate; date < b.CheckOutDate; date = date.AddDays(1))
            {
                db.RoomAllocationNights.Add(new RoomAllocationNight {
                    RoomAllocationId = allocation.Id, RoomId = room.Id, SlotNumber = i + 1,
                    PetId = item.PetId, CustomerId = b.CustomerId,
                    AllocatedFromDate = b.CheckInDate, AllocatedToDate = b.CheckOutDate, StayDate = date
                });
                db.BookingChargeLines.Add(new BookingChargeLine {
                    Id = Guid.NewGuid(), BookingId = b.Id, BookingPetItemId = item.Id, PhysicalRoomId = room.Id,
                    StayDate = date, LineType = i == 0 ? "ROOM_BASE" : "ROOM_SHARED_PET",
                    Description = "Phòng " + room.RoomCode + " · " + date.ToString("yyyy-MM-dd"),
                    SourceRuleId = agreed.SourceRuleId ?? item.AppliedPricingTierId, PriceSnapshot = agreed.PriceSnapshot,
                    SupersedesChargeLineId = agreed.Id, Quantity = 1, UnitAmount = agreed.UnitAmount,
                    LineAmount = agreed.UnitAmount, IsActive = true, CreatedStage = "CONFIRMATION",
                    CreatedByUserId = adminId, CreatedAtUtc = now
                });
            }
        }
        b.BookingStatus = "CONFIRMED"; b.ResponsibleStaffUserId = staffId; b.ReviewedByUserId = adminId;
        b.ReviewedAtUtc = now; b.UpdatedAtUtc = now;
        if (b.RequiredDepositAmount == 0) b.RequiredDepositAmount = StayPricing.Deposit(b.FinalTotalAmount);
        b.PaymentStatus = b.FinalTotalAmount == 0 ? "PAID_IN_FULL" : "DEPOSIT_PENDING";
        // Cash or verified transfer must cover the deposit by physical check-in.

        if (conflictingIds.Length > 0)
        {
            var pendingItems = await db.BookingPetItems.Where(x => conflictingIds.Contains(x.BookingId) &&
                x.StayItemStatus == "PENDING").ToArrayAsync(ct);
            foreach (var pendingItem in pendingItems) pendingItem.StayItemStatus = "CANCELLED";
            foreach (var request in otherRequests)
                await RejectPending(request, adminId, now,
                    $"Có bé trùng lịch với đơn {b.BookingCode} đã được xác nhận. Có thể gửi yêu cầu mới cho các bé còn lại.", ct);
        }
        db.BookingStatusHistories.Add(new BookingStatusHistory {
            BookingId = b.Id, FromStatus = "PENDING", ToStatus = "CONFIRMED", ChangedByUserId = adminId,
            ChangedAtUtc = now, Note = "Phân phòng " + room.RoomCode + " và giao ca cho nhân viên phụ trách."
        });
        await SqlStayNotifications.Owner(db, b, "BOOKING_CONFIRMED", b.Id, null, "Đã xác nhận kỳ lưu trú",
            "Xem lịch nhận bé, phòng và thông tin tiền cọc trong chi tiết đơn.", now, ct);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            var message = otherRequests.Length == 0 ? "Đã xác nhận phòng và phân công nhân viên."
                : $"Đã xác nhận phòng và đóng {otherRequests.Length} yêu cầu trùng lịch.";
            return new(200, message, b.Id);
        }
        catch (DbUpdateException) { return new(409, "Lịch phòng đã thay đổi, không xác nhận trùng."); }
    }

    public async Task<BookingOutcome> Reject(Guid adminId, Guid bookingId, string reason, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500) return new(422, "Nhập lý do từ chối.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var locked = await locks.AcquireAsync(ApplicationLockResource.Inventory, cancellationToken: ct);
        if (!locked.IsAcquired) return new(409, "Lịch lưu trú đang thay đổi. Vui lòng thử lại.");
        var b = await db.Bookings.FromSqlInterpolated($"SELECT * FROM dbo.Booking WITH (UPDLOCK) WHERE Id={bookingId}").SingleOrDefaultAsync(ct);
        if (b is null) return new(404, "Không có booking.");
        if (b.BookingStatus != "PENDING") return new(409, "Booking đã được xử lý.");
        var items = await db.BookingPetItems.Where(x => x.BookingId == b.Id && x.StayItemStatus == "PENDING").ToArrayAsync(ct);
        foreach (var item in items) item.StayItemStatus = "CANCELLED";
        await RejectPending(b, adminId, UtcNow, reason.Trim(), ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return new(200, "Đã từ chối yêu cầu.", b.Id);
    }

    private async Task RejectPending(Booking booking, Guid adminId, DateTime now, string reason, CancellationToken ct)
    {
        booking.BookingStatus = "REJECTED";
        booking.RejectionReason = reason;
        booking.ReviewedByUserId = adminId;
        booking.ReviewedAtUtc = now;
        booking.UpdatedAtUtc = now;
        db.BookingStatusHistories.Add(new()
        {
            BookingId = booking.Id, FromStatus = "PENDING", ToStatus = "REJECTED",
            ChangedByUserId = adminId, ChangedAtUtc = now, Note = reason
        });
        var change = await db.BookingChangeRequests.SingleOrDefaultAsync(r => r.BookingId == booking.Id && r.RequestStatus == "PENDING", ct);
        if (change is not null)
        {
            change.RequestStatus = "REJECTED";
            change.ReviewedByUserId = adminId;
            change.ReviewedAtUtc = now;
            change.StaffDecisionNote = reason;
            await SqlStayNotifications.Owner(db, booking, "BOOKING_CHANGE_REVIEWED", change.Id, null,
                "Đã cập nhật yêu cầu thay đổi", "Mở chi tiết kỳ lưu trú để xem lý do.", now, ct);
        }
        var reservation = await db.PromotionRedemptions.SingleOrDefaultAsync(r => r.BookingId == booking.Id &&
            r.RedemptionStatus == "RESERVED_ON_QUOTE", ct);
        if (reservation is not null)
        {
            reservation.RedemptionStatus = "RELEASED";
            reservation.ReleasedAtUtc = now;
            reservation.ReleaseReason = "Yêu cầu đặt chỗ đã bị từ chối.";
        }
        var extras = await db.BookingAddonItems.Where(a => a.FulfillmentStatus == "SCHEDULED" &&
            db.BookingPetItems.Any(i => i.Id == a.BookingPetItemId && i.BookingId == booking.Id)).ToArrayAsync(ct);
        foreach (var addon in extras) addon.FulfillmentStatus = "CANCELLED";
    }

    public async Task<BookingOutcome> Reassign(Guid adminId, Guid bookingId, Guid staffId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var locked = await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
        if (!locked.IsAcquired) return new(409, "Phân công đang được cập nhật. Vui lòng thử lại.");
        if (!await ActiveStaff(staffId, ct)) return new(422, "Nhân viên chưa hoạt động.");
        var b = await db.Bookings.FromSqlInterpolated($"SELECT * FROM dbo.Booking WITH (UPDLOCK) WHERE Id={bookingId}").SingleOrDefaultAsync(ct);
        if (b is null) return new(404, "Không có booking.");
        if (b.BookingStatus != "CONFIRMED") return new(409, "Chỉ đổi phân công cho booking đã xác nhận.");
        var old = b.ResponsibleStaffUserId;
        if (old == staffId) return new(200, "Không có thay đổi.", b.Id);
        var now = UtcNow; b.ResponsibleStaffUserId = staffId; b.UpdatedAtUtc = now;
        db.BookingStatusHistories.Add(new BookingStatusHistory {
            BookingId = b.Id, FromStatus = b.BookingStatus, ToStatus = b.BookingStatus,
            ChangedByUserId = adminId, ChangedAtUtc = now, Note = "Phân công Staff: " + old + " → " + staffId
        });
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
        return new(200, "Đã đổi người phụ trách; nhân viên cũ bị thu hồi quyền xem booking.", b.Id);
    }
}
