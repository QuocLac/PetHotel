using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Infrastructure.Persistence.Pets;

namespace PetHotel.Infrastructure.Persistence.Bookings;

public sealed partial class SqlBookingChanges(AppDbContext db, SqlStayAvailabilityService availability,
    IApplicationLockManager locks, TimeProvider clock, IPublicInformationReader publicInfo,
    SandboxPaymentPolicy? sandboxPolicy = null)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private DateTime LocalNow => Now.AddHours(7);
    private DateOnly Today => DateOnly.FromDateTime(LocalNow);
    private const string Pending = "PENDING";
    private static BookingOutcome Invalid(string text) => new(422, text);
    private static BookingOutcome Conflict(string text) => new(409, text);
    private static BookingOutcome Saved(Guid booking, string text) => new(200, text, booking);
    private static BookingOutcome Missing() => new(404, "Không tìm thấy kỳ lưu trú hoặc bạn chưa có quyền.");

    private async Task<bool> Access(PaymentActor actor, Booking booking, CancellationToken ct)
    {
        var valid = await (from u in db.Users join m in db.UserRoles on u.Id equals m.UserId
            join r in db.Roles on m.RoleId equals r.Id
            where u.Id == actor.UserId && u.AccountStatus == "ACTIVE" && r.NormalizedName == actor.Role
            select u.Id).AnyAsync(ct);
        return valid && actor.Role switch
        {
            "ADMIN" => true,
            "CUSTOMER" => await db.CustomerProfiles.AnyAsync(c => c.Id == booking.CustomerId && c.UserId == actor.UserId, ct),
            "STAFF" => actor.UserId == booking.ResponsibleStaffUserId &&
                await db.StaffProfiles.AnyAsync(s => s.UserId == actor.UserId && s.IsActiveDuty, ct),
            _ => false
        };
    }

    private async Task<BookingOutcome> Write(PaymentActor actor, Guid id,
        Func<Booking, Task<BookingOutcome>> action, CancellationToken ct)
    {
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var gate = await locks.AcquireMultipleAsync([ApplicationLockResource.Inventory, ApplicationLockResource.AdminInvariant],
                cancellationToken: ct);
            if (!gate.IsAcquired) return Conflict("Lịch hoặc giao dịch đang được cập nhật. Hãy thử lại.");
            var booking = await db.Bookings.FromSqlInterpolated($"SELECT * FROM dbo.Booking WITH (UPDLOCK,HOLDLOCK) WHERE Id={id}")
                .SingleOrDefaultAsync(ct);
            if (booking is null || !await Access(actor, booking, ct)) return Missing();
            var result = await action(booking);
            if (result.Status != 200) return result;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException) { return Conflict("Kỳ lưu trú vừa thay đổi. Hãy tải lại."); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { return Conflict("Dữ liệu vừa được thay đổi. Hãy kiểm tra lại lịch hoặc giao dịch."); }
        catch (SqlException ex) when (ex.Number is 1205 or 1222) { return Conflict("Kỳ lưu trú đang được cập nhật. Hãy thử lại."); }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task<StayChangePanel?> Read(PaymentActor actor, Guid id, CancellationToken ct)
    {
        var b = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (b is null || !await Access(actor, b, ct)) return null;
        var (balance, _) = await SqlPaymentService.ReadBookingBalanceAsync(db, b, Now, ct);
        var history = actor.Role == "STAFF" ? [] : await db.BookingChangeRequests.AsNoTracking()
            .Where(x => x.BookingId == id).OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id).Take(30).ToArrayAsync(ct);
        var items = (from i in db.BookingPetItems.AsNoTracking() join p in db.Pets on i.PetId equals p.Id
            where i.BookingId == id select new { Item = i, Pet = p });
        var addons = await (from item in items join a in db.BookingAddonItems.AsNoTracking() on item.Item.Id equals a.BookingPetItemId
            orderby a.ScheduledForDate, a.Id select new StayAddonRow(a, item.Pet.Name)).ToArrayAsync(ct);
        var names = await items.ToDictionaryAsync(x => x.Item.Id, x => x.Pet.Name, ct);
        var lines = await db.BookingChargeLines.AsNoTracking().Where(c => c.BookingId == id && c.IsActive).ToArrayAsync(ct);
        var charges = lines.GroupBy(c => new { Name = c.LineType == "ROOM_BASE" ? "Tiền phòng" :
                c.LineType == "ROOM_SHARED_PET" ? "Tiền phòng (ở chung)" : c.Description,
                Pet = c.BookingPetItemId is { } itemId ? names.GetValueOrDefault(itemId) : null, c.UnitAmount, c.LineType })
            .OrderBy(g => g.Key.LineType.StartsWith("ROOM", StringComparison.Ordinal) ? 0 : g.Key.LineType == "PROMO_DISCOUNT" ? 2 : 1)
            .ThenBy(g => g.Key.Pet).ThenBy(g => g.Key.Name)
            .Select(g => new StayChargeRow(g.Key.Name, g.Key.Pet, g.Sum(c => c.Quantity), g.Key.UnitAmount,
                g.Sum(c => c.LineAmount), g.Key.LineType) { IsTimed = b.TimedDepartureLocal != null }).ToArray();
        var refunds = await db.RefundTransactions.AsNoTracking().Where(x => x.BookingId == id && x.EnvironmentMode != "SANDBOX")
            .OrderByDescending(x => x.CreatedAtUtc).ToArrayAsync(ct);
        var payments = actor.Role == "ADMIN" ? await db.PaymentTransactions.AsNoTracking()
            .Where(x => x.BookingId == id && x.EnvironmentMode == "MANUAL" && x.TransactionStatus == "SUCCEEDED")
            .OrderBy(x => x.PaidAtUtc).ToArrayAsync(ct) : [];
        var options = new List<(Guid, string, AddonOption)>();
        if (actor.Role == "CUSTOMER" && b.BookingStatus is "PENDING" or "CONFIRMED" or "CHECKED_IN")
        {
            foreach (var row in await items.Where(x => x.Item.StayItemStatus != "CANCELLED" && x.Item.StayItemStatus != "CHECKED_OUT").ToArrayAsync(ct))
                options.AddRange((await AddonOptions(row.Item, ct)).Where(a => b.TimedDepartureLocal is null || a.Unit != "PER_NIGHT")
                    .Select(a => (row.Item.Id, row.Pet.Name, a)));
        }
        var timing = await CurrentApprovals(db, b, ct);
        return new(id, b.BookingCode, b.BookingStatus, b.CheckInDate, b.CheckOutDate, b.PlannedDropOffTime,
            b.PlannedPickUpTime, balance, history.Select(x => new StayChangeRecord(x, Parse(x.ProposalSnapshot))).ToArray(),
            addons, charges, refunds, payments.Select(SqlPaymentService.Map).ToArray(), options)
        {
            Timing = timing.Select(x => new StayTimingReview(x.Request.Id, x.Fee.Category, x.Fee.Name, x.Fee.Total, x.Result)).ToArray(),
            AcceptedTerms = ReadTerms(b.AcceptedTermsSnapshot), StayWindow = TimedStay.FromBooking(b)
        };
    }

    public async Task<(string Code, StayTermsReceipt Terms)?> AcceptedTerms(PaymentActor actor, Guid id, CancellationToken ct)
    {
        var booking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (actor.Role != "CUSTOMER" || booking is null || !await Access(actor, booking, ct)) return null;
        return ReadTerms(booking.AcceptedTermsSnapshot) is { } terms ? (booking.BookingCode, terms) : null;
    }

    internal static string? SnapshotTerms(StayQuote quote, DateTime now, StayTermsReceipt? previous = null)
    {
        if (quote.Terms is null && quote.Timing is null) return null;
        var receipt = previous ?? new StayTermsReceipt(AcceptedStayTerms.Version,
            quote.Terms ?? new(quote.Timing?.DropOff, quote.Timing?.PickUp, []), now,
            AcceptedStayTerms.Deposit, AcceptedStayTerms.Changes, AcceptedStayTerms.Extras,
            quote.From, quote.Timing?.DepartureDate ?? quote.To, quote.Total, quote.RequiredDeposit, ChangeCharges(quote));
        return JsonSerializer.Serialize(receipt with
        {
            RoomPricingVersion = quote.Timing is null ? null : TimedStay.ProratedPricingVersion
        });
    }

    internal static StayTermsReceipt? ReadTerms(string? json)
    {
        if (json is null) return null;
        try { return JsonSerializer.Deserialize<StayTermsReceipt>(json); }
        catch (JsonException) { return null; }
    }

    public async Task<(StayChangeQueueRow[] Items, bool More)?> Queue(PaymentActor actor, int page, CancellationToken ct)
    {
        if (actor.Role != "ADMIN" || !await Access(actor, new Booking(), ct)) return null;
        var rows = await (from r in db.BookingChangeRequests.AsNoTracking() join b in db.Bookings on r.BookingId equals b.Id
            where r.RequestStatus == Pending orderby r.CreatedAtUtc, r.Id
            select new { b.Id, b.BookingCode, r.RequestType, r.CreatedAtUtc, r.ProposalSnapshot })
            .Skip((Math.Clamp(page, 1, 1000) - 1) * 20).Take(21).ToArrayAsync(ct);
        return (rows.Take(20).Select(r => new StayChangeQueueRow(r.Id, r.BookingCode, r.RequestType, r.CreatedAtUtc,
            Parse(r.ProposalSnapshot)?.Description ?? "")).ToArray(), rows.Length > 20);
    }

    public async Task<(BookingOutcome Result, StayChangePreview? Preview)> Preview(PaymentActor actor, Guid id, StayChangeInput input,
        CancellationToken ct)
    {
        var b = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (actor.Role != "CUSTOMER" || b is null || !await Access(actor, b, ct)) return (Missing(), null);
        var proposal = await PriceChange(b, actor.UserId, input, ct);
        return proposal is null ? (Invalid("Kiểm tra nội dung yêu cầu hoặc liên hệ MyPet nếu kỳ lưu trú đã kết thúc."), null) :
            (Saved(id, ""), proposal.Preview);
    }

    public Task<BookingOutcome> Submit(PaymentActor actor, Guid id, Guid requestId, StayChangeInput input,
        string fingerprint, string? reason, CancellationToken ct) => Write(actor, id, async b =>
    {
        if (actor.Role != "CUSTOMER") return Missing();
        if (requestId == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            return Invalid("Hãy ghi lý do của bạn (tối đa 500 ký tự).");
        if (await db.BookingChangeRequests.AnyAsync(x => x.Id == requestId && x.BookingId == id && x.RequestedByUserId == actor.UserId, ct))
            return Saved(id, "Yêu cầu đã được ghi nhận.");
        if (await db.BookingChangeRequests.AnyAsync(x => x.BookingId == id && x.RequestStatus == Pending, ct))
            return Conflict("Đơn đang có một yêu cầu chờ xử lý.");
        var proposal = await PriceChange(b, actor.UserId, input, ct);
        if (proposal?.Preview.ReviewBlock is { } block) return Conflict(block);
        if (proposal is null || proposal.Preview.Fingerprint != fingerprint)
            return Conflict("Lịch hoặc chi phí đã thay đổi. Xem lại đề nghị trước khi gửi.");
        db.BookingChangeRequests.Add(new()
        {
            Id = requestId, BookingId = id, RequestedByUserId = actor.UserId, RequestType = input.Kind, RequestStatus = Pending,
            ProposedCheckInDate = input.Kind == "DATE_CHANGE" ? input.From : null,
            ProposedCheckOutDate = input.Kind == "DATE_CHANGE" ? input.To : null, CustomerReason = reason.Trim(),
            ProposalSnapshot = JsonSerializer.Serialize(proposal.Preview), AppliedPolicyNoteSnapshot = AcceptedStayTerms.Changes,
            CreatedAtUtc = Now
        });
        return Saved(id, "Đã gửi yêu cầu. Lịch và số tiền hiện tại vẫn được giữ trong lúc MyPet xem xét.");
    }, ct);

    public Task<BookingOutcome> Review(PaymentActor actor, Guid id, Guid requestId, bool approve, string? reason, CancellationToken ct) =>
        Write(actor, id, async b =>
    {
        if (actor.Role != "ADMIN") return Missing();
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500) return Invalid("Nhập lý do quyết định.");
        var request = await db.BookingChangeRequests.SingleOrDefaultAsync(x => x.Id == requestId && x.BookingId == id, ct);
        if (request is null) return Missing();
        if (request.RequestStatus != Pending) return Conflict("Yêu cầu đã có kết quả.");
        if (approve)
        {
            var preview = Parse(request.ProposalSnapshot);
            if (preview is null) return Conflict("Cần khách xem và xác nhận lại thông tin đề nghị.");
            var proposal = await PriceChange(b, request.RequestedByUserId, preview.Input, ct);
            if (proposal?.Preview.Fingerprint != preview.Fingerprint)
                return Conflict("Lịch hoặc báo giá đã đổi. Hãy từ chối kèm lý do để khách xem lại và gửi đề nghị mới.");
            if (proposal.Preview.ReviewBlock is { } block) return Conflict(block);
            var (balance, refundPending) = await SqlPaymentService.ReadBookingBalanceAsync(db, b, Now, ct);
            if (await BookingOnlineSettlementHold.Exists(db, sandboxPolicy, id, Now, ct))
                return Conflict(BookingOnlineSettlementHold.Message);
            if (balance.Pending > 0 || refundPending) return Conflict("Đối soát chuyển khoản hoặc phiếu hoàn đang chờ trước khi duyệt.");
            var error = await Apply(b, proposal, actor.UserId, reason.Trim(), ct);
            if (error is not null) return Conflict(error);
        }
        request.RequestStatus = approve ? "APPROVED" : "REJECTED";
        request.ReviewedByUserId = actor.UserId;
        request.ReviewedAtUtc = Now;
        request.StaffDecisionNote = reason.Trim();
        await SqlStayNotifications.Owner(db, b, "BOOKING_CHANGE_REVIEWED", request.Id, null,
            "MyPet đã xử lý yêu cầu thay đổi", "Mở chi tiết kỳ lưu trú để xem kết quả và lý do.", Now, ct);
        return Saved(id, approve ? "Đã duyệt yêu cầu." : "Đã gửi kết quả từ chối cho khách.");
    }, ct);

    private sealed record Proposal(StayChangePreview Preview, StayQuote? Quote = null, QuotedAddon? Addon = null, QuotedFee? Fee = null);
    private static StayChangePreview? Parse(string? json)
    {
        if (json is null) return null;
        try { return JsonSerializer.Deserialize<StayChangePreview>(json); }
        catch (JsonException) { return null; }
    }

    private Task<AddonOption[]> AddonOptions(BookingPetItem item, CancellationToken ct) =>
        (from link in db.RoomTypeAddons.AsNoTracking()
         join a in db.AddonServices.AsNoTracking() on link.AddonServiceId equals a.Id
         where link.RoomTypeId == item.RequestedRoomTypeId && !link.IsIncludedComplimentary && a.IsActive && a.IsPubliclyVisible &&
            (a.TargetSpecies == item.PetSpeciesSnapshot || a.TargetSpecies == "BOTH") &&
            (a.MinWeightKg == null || item.PetWeightKgSnapshot >= a.MinWeightKg) &&
            (a.MaxWeightKg == null || item.PetWeightKgSnapshot <= a.MaxWeightKg)
         orderby a.Name
         select new AddonOption(item.PetId, a.Id, a.Name, a.Description, a.PricingUnit, a.UnitPrice, false)).ToArrayAsync(ct);
}
