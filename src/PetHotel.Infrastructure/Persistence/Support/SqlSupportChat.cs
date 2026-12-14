using System.Data;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Integrations.Media;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Reviews;

namespace PetHotel.Infrastructure.Persistence.Support;

public sealed class SqlSupportChat(AppDbContext db, SupportWriteScope writes, IApplicationLockManager locks, TimeProvider clock, ISupportChatDatabaseGuard guard, ReviewImageProcessor processor)
{
    private async Task<SupportRequest?> Accessible(SupportActor actor, Guid id, bool locked, CancellationToken ct)
    {
        if (actor.UserId is null || !await writes.Authorized(db, actor, locked, ct)) return null;
        var row = locked
            ? await db.SupportRequests.FromSqlInterpolated($"SELECT * FROM dbo.SupportRequest WITH(UPDLOCK) WHERE Id={id}").SingleOrDefaultAsync(ct)
            : await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return row?.CustomerId is not null && await SupportWriteScope.Resource(db, actor, row, false, ct) ? row : null;
    }

    public async Task<SupportResult<SupportChatPage>> Read(SupportActor actor, Guid id, long? after, long? before, CancellationToken ct)
    {
        if (after < 0 || before <= 0 || after.HasValue && before.HasValue) return new(400);
        await guard.Verify(db, ct);
        var row = await Accessible(actor, id, false, ct);
        if (row is null) return new(404);
        var user = actor.UserId!.Value;
        var query = db.SupportMessages.AsNoTracking().Where(x => x.SupportRequestId == id);
        var window = after.HasValue ? query.Where(x => x.Id > after.Value).OrderBy(x => x.Id)
            : query.Where(x => !before.HasValue || x.Id < before.Value).OrderByDescending(x => x.Id);
        var messages = (await window.Take(SupportChatRules.PageSize)
            .Select(x => new SupportChatMessage(x.Id, x.SenderRole, x.SenderUserId == user, x.Body, x.CreatedAtUtc, x.Image != null))
            .ToListAsync(ct)).OrderBy(x => x.Id).ToList();
        var ownerUser = await db.CustomerProfiles.Where(c => c.Id == row.CustomerId).Select(c => (Guid?)c.UserId).SingleOrDefaultAsync(ct);
        var other = actor.Role == "CUSTOMER" ? row.AssignedStaffUserId : actor.Role == "STAFF" ? ownerUser : null;
        var cursors = await db.SupportConversationReads.AsNoTracking().Where(x => x.SupportRequestId == id &&
            (x.UserId == user || x.UserId == other)).ToListAsync(ct);
        // Recheck before returning private conversation data, including after reassignment.
        var current = await Accessible(actor, id, false, ct);
        if (current is null || current.AssignedStaffUserId != row.AssignedStaffUserId) return new(404);
        var hasOlder = messages.Count > 0 && await query.AnyAsync(x => x.Id < messages[0].Id, ct);
        var context = await SqlReviewFollowUp.Context(db, id, current.CustomerId!.Value, ct);
        var verified = await Accessible(actor,id,false,ct);
        if (verified is null || verified.AssignedStaffUserId != current.AssignedStaffUserId) return new(404);
        return new(200, new(messages,
            verified.Status, SupportChatRules.CanSend(actor.Role, verified.Status, verified.AssignedStaffUserId == user),
            hasOlder, cursors.FirstOrDefault(x => x.UserId == user)?.LastReadMessageId ?? 0,
            cursors.FirstOrDefault(x => x.UserId == other)?.LastReadMessageId ?? 0)
        { PeerUserId = other, Reviews = context.Select(x => new SupportChatReview(x.Kind,x.SourceId,x.Rating,x.Status,x.Withdrawn)).ToArray() });
    }

    public async Task<SupportResult<long>> Send(SupportActor actor, Guid id, Guid clientId, string? body, bool assistantContext, CancellationToken ct, PetPhotoUpload? attachment = null)
    {
        var clean = SupportRules.Clean(body, true);
        if (attachment is not null && string.IsNullOrWhiteSpace(body)) clean = "Ảnh đính kèm";
        if (clientId == Guid.Empty || !SupportChatRules.ValidBody(clean) || assistantContext && (actor.Role != "CUSTOMER" || attachment is not null)) return new(422);
        await guard.Verify(db, ct);
        ProcessedPetPhoto? photo = null;
        if (attachment is not null)
        {
            var candidate = await Accessible(actor, id, false, ct);
            if (candidate is null) return new(404);
            if (!SupportChatRules.CanSend(actor.Role, candidate.Status, candidate.AssignedStaffUserId == actor.UserId)) return new(409);
            try { photo = await processor.Process(attachment, ct); }
            catch (AvatarInvalidException) { return new(422, Message: "Ảnh không hợp lệ; chọn JPG, PNG hoặc WebP tĩnh, tối đa 2 MB."); }
            catch (AvatarBusyException) { return new(503, Message: "MyPet đang xử lý ảnh khác."); }
            if (!AvatarRules.ValidLength(photo.Image.Length) || !AvatarRules.ValidLength(photo.Thumbnail.Length)) return new(422);
        }
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var acquired = await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
        if (!acquired.IsAcquired) return new(503);
        var row = await Accessible(actor, id, true, ct);
        if (row is null) return new(404);
        var user = actor.UserId!.Value;
        var senderRole = assistantContext ? "AI_CONTEXT" : actor.Role;
        if (senderRole is not ("CUSTOMER" or "STAFF" or "AI_CONTEXT")) return new(403);
        var prior = await db.SupportMessages.SingleOrDefaultAsync(x => x.SupportRequestId == id && x.SenderUserId == user && x.ClientMessageId == clientId, ct);
        if (prior is not null) return prior.Body == clean && prior.SenderRole == senderRole && SameImage(prior.Image, photo?.Image) ? new(200, prior.Id) : new(409);
        if (!SupportChatRules.CanSend(actor.Role, row.Status, row.AssignedStaffUserId == user)) return new(409);
        var message = new SupportMessage { SupportRequestId = id, SenderUserId = user, ClientMessageId = clientId,
            SenderRole = senderRole, Body = clean, Image = photo?.Image, Thumbnail = photo?.Thumbnail, CreatedAtUtc = clock.GetUtcNow().UtcDateTime };
        db.SupportMessages.Add(message);
        db.AuditLogs.Add(writes.Audit(actor, id, assistantContext ? "SUPPORT_AI_CONTEXT_SHARED" : "SUPPORT_MESSAGE_SENT", clientId.ToString("N")));
        await db.SaveChangesAsync(ct);
        // Notify once per unread burst; message contents stay private.
        var owner = await db.CustomerProfiles.Where(x => x.Id == row.CustomerId).Select(x => (Guid?)x.UserId).SingleAsync(ct);
        var recipient = actor.Role == "CUSTOMER" ? row.AssignedStaffUserId : owner;
        if (recipient is Guid peer && peer != user)
        {
            var cursor = await db.SupportConversationReads.Where(x => x.SupportRequestId == id && x.UserId == peer)
                .Select(x => (long?)x.LastReadMessageId).SingleOrDefaultAsync(ct) ?? 0;
            var unread = await db.SupportMessages.AnyAsync(x => x.SupportRequestId == id && x.Id > cursor && x.Id < message.Id && x.SenderUserId != peer, ct);
            if (!unread)
            {
                db.InAppNotifications.Add(new() { RecipientUserId = peer,
                    NotificationType = actor.Role == "STAFF" ? "SUPPORT_REPLY" : "SUPPORT_MESSAGE",
                    Priority = "NORMAL", Title = "Tin nhắn hỗ trợ mới", MessageBody = "Mở yêu cầu hỗ trợ để xem tin nhắn.",
                    TargetEntityType = "SUPPORT_REQUEST", TargetEntityId = id.ToString("D"),
                    DeduplicationKey = $"support:message:{message.Id}", CreatedAtUtc = clock.GetUtcNow().UtcDateTime });
                await db.SaveChangesAsync(ct);
            }
        }
        await tx.CommitAsync(ct);
        return new(201, message.Id);
    }

    private static bool SameImage(byte[]? a, byte[]? b) => a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b);

    public async Task<byte[]?> Photo(SupportActor actor, Guid id, long messageId, bool thumb, CancellationToken ct)
    {
        if (messageId <= 0) return null;
        await guard.Verify(db, ct);
        if (await Accessible(actor,id,false,ct) is null) return null;
        var bytes = await db.SupportMessages.AsNoTracking().Where(x => x.SupportRequestId == id && x.Id == messageId)
            .Select(x => thumb ? x.Thumbnail : x.Image).SingleOrDefaultAsync(ct);
        return await Accessible(actor,id,false,ct) is null ? null : bytes;
    }

    public async Task<SupportResult<long>> MarkRead(SupportActor actor, Guid id, long messageId, CancellationToken ct)
    {
        if (messageId <= 0 || actor.Role is not ("CUSTOMER" or "STAFF")) return new(422);
        await guard.Verify(db, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var acquired = await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
        if (!acquired.IsAcquired) return new(503);
        if (await Accessible(actor, id, true, ct) is null) return new(404);
        if (!await db.SupportMessages.AnyAsync(x => x.Id == messageId && x.SupportRequestId == id, ct)) return new(422);
        var user = actor.UserId!.Value;
        var cursor = await db.SupportConversationReads.SingleOrDefaultAsync(x => x.SupportRequestId == id && x.UserId == user, ct);
        if (cursor is null)
        {
            cursor = new() { SupportRequestId = id, UserId = user };
            db.SupportConversationReads.Add(cursor);
        }
        cursor.LastReadMessageId = SupportChatRules.Advance(cursor.LastReadMessageId, messageId);
        cursor.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(200, cursor.LastReadMessageId);
    }
}
