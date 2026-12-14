using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Bookings;

public sealed partial class SqlBookingChanges
{
    private static string TimingKey(Guid id, string category) => $"TIMING:{id:N}:{category}";

    private sealed record TimingApproval(BookingChangeRequest Request, StayChangePreview Preview, QuotedFee Fee,
        StayTimeSettlement? Result);

    private static async Task<TimingApproval[]> CurrentApprovals(AppDbContext db, Booking booking, CancellationToken ct)
    {
        var rows = await db.BookingChangeRequests.AsNoTracking()
            .Where(x => x.BookingId == booking.Id && x.RequestType == "TIME_CHANGE" && x.RequestStatus == "APPROVED")
            .OrderByDescending(x => x.ReviewedAtUtc).ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).ToArrayAsync(ct);
        if (rows.Length == 0) return [];
        var proposals = rows.Select(r => (Request: r, Preview: Parse(r.ProposalSnapshot))).ToArray();
        var early = proposals.FirstOrDefault(x => x.Preview?.Input.DropOff != null);
        var late = proposals.FirstOrDefault(x => x.Preview?.Input.PickUp != null);
        var result = new List<TimingApproval>();
        await Add(early, "EARLY_CHECKIN", booking.PlannedDropOffTime);
        await Add(late, "LATE_CHECKOUT", booking.PlannedPickUpTime);
        return result.ToArray();

        async Task Add((BookingChangeRequest Request, StayChangePreview? Preview) candidate, string category, TimeOnly? planned)
        {
            if (candidate.Preview?.TimeFee is not { } fee || fee.Category != category ||
                (category == "EARLY_CHECKIN" ? candidate.Preview.Input.DropOff : candidate.Preview.Input.PickUp) != planned)
                return;
            var request = candidate.Request;
            var settlement = ReadTimingResult(request.TimingSettlementSnapshot);
            if (settlement is null)
            {
                var key = TimingKey(booking.Id, category);
                var legacy = await db.BookingChargeLines.AsNoTracking().SingleOrDefaultAsync(x => x.BookingId == booking.Id &&
                    x.PricingMutationKey == key && x.IsActive, ct);
                if (legacy is not null)
                    settlement = new("CHARGED", legacy.LineAmount, legacy.CreatedAtUtc, legacy.CreatedAtUtc,
                        legacy.CreatedByUserId ?? Guid.Empty, legacy.Description);
            }
            result.Add(new(request, candidate.Preview, fee, settlement));
        }
    }

    private static StayTimeSettlement? ReadTimingResult(string? snapshot)
    {
        if (snapshot is null) return null;
        try { return JsonSerializer.Deserialize<StayTimeSettlement>(snapshot); }
        catch (JsonException) { return null; }
    }

    internal static async Task<bool> HasOpenTimingItems(AppDbContext db, Booking booking, CancellationToken ct) =>
        (await CurrentApprovals(db, booking, ct)).Any(x => x.Result is null);
}
