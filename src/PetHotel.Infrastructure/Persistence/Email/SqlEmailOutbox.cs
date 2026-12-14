using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Reviews;

namespace PetHotel.Infrastructure.Persistence.Email;

public sealed class SqlEmailOutbox(AppDbContext db, TimeProvider clock)
{
    private static readonly string[] EligibleNotices = ["BOOKING_CONFIRMED", "BOOKING_CHANGE_REVIEWED",
        "BOOKING_ADDON_ADJUSTED", "GROOMING_UPDATE", "REFUND_PAID", "PAYMENT_CONFIRMED", "REVIEW_INVITE", "REVIEW_LAST_CHANCE", "REVIEW_HIDDEN", "REVIEW_REPLIED", "SUPPORT_REPLY"];

    public async Task QueueCommittedNotices(DateTime enabledSinceUtc, CancellationToken ct, string environmentMode = "SANDBOX")
    {
        if (environmentMode is not ("SANDBOX" or "LIVE"))
            throw new ArgumentOutOfRangeException(nameof(environmentMode));
        var prefix = environmentMode == "LIVE" ? "mail:live:notice:" : "mail:notice:";
        var earliest = clock.GetUtcNow().UtcDateTime.AddDays(-1);
        if (enabledSinceUtc > earliest) earliest = enabledSinceUtc;
        var notices = await (from notice in db.InAppNotifications.AsNoTracking()
            join user in db.Users.AsNoTracking() on notice.RecipientUserId equals user.Id
            where notice.CreatedAtUtc >= earliest && EligibleNotices.Contains(notice.NotificationType) &&
                user.AccountStatus == "ACTIVE" && user.Email != null &&
                !db.EmailDispatchLogs.Any(x => x.IdempotencyKey == prefix + notice.Id.ToString())
            orderby notice.CreatedAtUtc
            select new { NoticeId = notice.Id, notice.NotificationType, notice.Title, notice.TargetEntityType,
                notice.TargetEntityId, user.Id, user.Email }).Take(15).ToArrayAsync(ct);
        if (notices.Length == 0) return;
        foreach (var notice in notices)
            db.EmailDispatchLogs.Add(new EmailDispatchLog
            {
                RecipientUserId = notice.Id, RecipientEmail = notice.Email!, TemplateCode = notice.NotificationType,
                Subject = notice.Title, RelatedEntityType = notice.TargetEntityType, RelatedEntityId = notice.TargetEntityId,
                IdempotencyKey = $"{prefix}{notice.NoticeId:D}", ProviderName = "SMTP",
                EnvironmentMode = environmentMode, CreatedAtUtc = clock.GetUtcNow().UtcDateTime
            });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
        }
    }

    public async Task<EmailDispatchLog?> Claim(CancellationToken ct, string environmentMode = "SANDBOX", DateTime? notBeforeUtc = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expiry = now.AddMinutes(-25);
        if (environmentMode is not ("SANDBOX" or "LIVE"))
            throw new ArgumentOutOfRangeException(nameof(environmentMode));
        var dispatches = db.EmailDispatchLogs.Where(x => x.ProviderName == "SMTP" && x.EnvironmentMode == environmentMode);
        if (environmentMode == "LIVE")
        {
            if (notBeforeUtc is not { } cutoff) throw new InvalidOperationException("Configure live mail activation time.");
            dispatches = dispatches.Where(x => x.CreatedAtUtc >= cutoff);
        }
        await dispatches.Where(x => x.DeliveryStatus == "SENDING" && x.NextRetryAtUtc < now ||
            (x.DeliveryStatus == "QUEUED" || x.DeliveryStatus == "FAILED_RETRYABLE") &&
                x.ProtectedToken != null && x.CreatedAtUtc < expiry).ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.DeliveryStatus, "FAILED_PERMANENT")
                    .SetProperty(x => x.ProtectedToken, (string?)null)
                    .SetProperty(x => x.LastErrorSummary, "EXPIRED_OR_DELIVERY_UNCERTAIN"), ct);

        var ready = dispatches.Where(x => (x.DeliveryStatus == "QUEUED" || x.DeliveryStatus == "FAILED_RETRYABLE") &&
            (x.NextRetryAtUtc == null || x.NextRetryAtUtc <= now) && x.AttemptCount < 3);
        var candidate = await ready.AsNoTracking().OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (candidate is null) return null;
        var until = now.AddMinutes(2);
        var claimed = await ready.Where(x => x.Id == candidate.Id && x.AttemptCount == candidate.AttemptCount)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "SENDING")
                .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1).SetProperty(x => x.NextRetryAtUtc, until), ct);
        if (claimed == 0) return null;
        candidate.AttemptCount++;
        return candidate;
    }

    public async Task<bool> CanSendReviewNotice(EmailDispatchLog row, CancellationToken ct)
    {
        if (row.TemplateCode == "SUPPORT_REPLY")
        {
            if (row.RecipientUserId is not Guid userId || row.RelatedEntityType != "SUPPORT_REQUEST" || !Guid.TryParse(row.RelatedEntityId,out var ticketId)) return false;
            if (!await db.Users.AnyAsync(u=>u.Id==userId && u.AccountStatus=="ACTIVE" && u.Email==row.RecipientEmail,ct)) return false;
            var customer = await new SqlReviewEligibilityReader(db,clock).ActiveCustomer(userId,ct);
            if (!customer.HasValue) return false;
            var ticket = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==ticketId && x.CustomerId==customer,ct);
            if(ticket is null || !PetHotel.Infrastructure.Application.Support.SupportRules.IsG02(ticket)) return false;
            var cursor=await db.SupportConversationReads.Where(x=>x.SupportRequestId==ticketId && x.UserId==userId).Select(x=>(long?)x.LastReadMessageId).SingleOrDefaultAsync(ct)??0;
            return await db.SupportMessages.AnyAsync(x=>x.SupportRequestId==ticketId && x.Id>cursor && x.SenderRole=="STAFF",ct);
        }
        if (row.TemplateCode is not ("REVIEW_INVITE" or "REVIEW_LAST_CHANCE" or "REVIEW_HIDDEN" or "REVIEW_REPLIED")) return true;
        if (row.RecipientUserId is not Guid recipient || !Guid.TryParse(row.RelatedEntityId, out var id) || row.RelatedEntityType is not ("REVIEW_STAY" or "REVIEW_SPA")) return false;
        var source = row.RelatedEntityType == "REVIEW_SPA" ? ReviewSource.Spa : ReviewSource.Stay;
        if (!await db.Users.AnyAsync(u => u.Id == row.RecipientUserId && u.AccountStatus == "ACTIVE" && u.Email == row.RecipientEmail, ct)) return false;
        var reader = new SqlReviewEligibilityReader(db, clock);
        var owner = await reader.ActiveCustomer(recipient, ct);
        if (!owner.HasValue) return false;
        if (row.TemplateCode is "REVIEW_INVITE" or "REVIEW_LAST_CHANCE")
        {
            var expectedStage = row.TemplateCode == "REVIEW_INVITE" ? 1 : 3;
            if (!await SqlReviewInvitations.For(db, source, id).AnyAsync(i => i.Stage == expectedStage && i.CustomerId == owner && i.OptedOutAtUtc == null && i.StoppedAtUtc == null && i.DeadlineUtc > clock.GetUtcNow().UtcDateTime, ct)) return false;
            var state = source == ReviewSource.Spa ? await reader.Grooming(recipient, id, ct) : await reader.Stay(recipient, id, ct);
            return state?.CanSubmit == true;
        }
        var hidden = row.TemplateCode == "REVIEW_HIDDEN";
        return source == ReviewSource.Spa ? await db.GroomingReviews.AnyAsync(r => r.AppointmentId == id && r.CustomerId == owner && r.WithdrawnAtUtc == null &&
            (hidden ? r.ModerationStatus == "REJECTED_HIDDEN" : r.StaffPublicReply != null), ct) :
            await db.StayReviews.AnyAsync(r => r.BookingId == id && r.CustomerId == owner && r.WithdrawnAtUtc == null &&
            (hidden ? r.ModerationStatus == "REJECTED_HIDDEN" : r.StaffPublicReply != null), ct);
    }

    public Task<int> Suppress(EmailDispatchLog row, CancellationToken ct) => db.EmailDispatchLogs.Where(x => x.Id == row.Id && x.AttemptCount == row.AttemptCount && x.DeliveryStatus == "SENDING")
        .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, "FAILED_PERMANENT").SetProperty(x => x.LastErrorSummary, "SUPPRESSED_REVIEW_STALE")
            .SetProperty(x => x.NextRetryAtUtc, (DateTime?)null), ct);

    public Task<int> Complete(EmailDispatchLog row, bool sent, bool retryable, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var retry = !sent && retryable && row.AttemptCount < 3;
        return db.EmailDispatchLogs.Where(x => x.Id == row.Id && x.AttemptCount == row.AttemptCount && x.DeliveryStatus == "SENDING")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeliveryStatus, sent ? "SENT_TO_PROVIDER" : retry ? "FAILED_RETRYABLE" : "FAILED_PERMANENT")
                .SetProperty(x => x.ProtectedToken, retry ? row.ProtectedToken : null)
                .SetProperty(x => x.ProviderMessageId, sent ? row.Id.ToString("N") : null)
                .SetProperty(x => x.LastErrorSummary, sent ? null : retry ? "SMTP_TEMPORARY_REJECTION" : "SMTP_DELIVERY_UNCERTAIN_OR_REJECTED")
                .SetProperty(x => x.NextRetryAtUtc, retry ? now.AddMinutes(row.AttemptCount) : (DateTime?)null)
                .SetProperty(x => x.SentAtUtc, sent ? now : (DateTime?)null), ct);
    }
}
