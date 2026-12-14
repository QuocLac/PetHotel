using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Support;

public sealed class SqlSupportService(IServiceScopeFactory scopes, SupportWriteScope writes, TimeProvider clock) : ISupportService
{
    private static bool Failure(Exception e) => e is SqlException or IOException or TimeoutException or DbUpdateException;
    private static IQueryable<SupportRequest> G02(AppDbContext db) => db.SupportRequests.Where(x => EF.Functions.Like(EF.Functions.Collate(x.TicketCode, "Latin1_General_100_BIN2"), "HLP-%")
        && x.TicketCode.Length == 16 && !EF.Functions.Like(EF.Functions.Collate(x.TicketCode.Substring(4), "Latin1_General_100_BIN2"), "%[^0123456789ABCDEFGHJKMNPQRSTVWXYZ]%")
        && (x.SourceContext == "CONTACT_PAGE" || x.SourceContext == "CHATBOT_ESCALATION" && x.PreferredChannel == "LIVE_CHAT" && x.CustomerId != null) && x.RelatedBookingId == null && !x.TopicSummary.StartsWith(SupportRules.ReservedTopic));
    internal static IQueryable<SupportRequest> Visible(AppDbContext db, Guid? userId, string role)
    {
        var tickets = G02(db);
        return role switch
        {
            "CUSTOMER" => tickets.Where(t => db.CustomerProfiles.Any(c => c.UserId == userId && c.Id == t.CustomerId)),
            "STAFF" => tickets.Where(t => t.AssignedStaffUserId == userId &&
                (t.Status == "OPEN" || t.Status == "IN_PROGRESS") &&
                db.StaffProfiles.Any(s => s.UserId == userId && s.IsActiveDuty)),
            "ADMIN" => tickets,
            _ => tickets.Where(_ => false)
        };
    }
    private static SupportRow Row(SupportRequest row, string? assignee) => new(row.Id, row.TicketCode, row.ContactName, row.TopicSummary,
        row.PreferredChannel, row.Status, row.CreatedAtUtc, assignee, row.AssignedStaffUserId is not null) { HasConversation = row.CustomerId is not null };
    public async Task<SupportResult<SupportForm>> Form(SupportActor actor, string action, Guid root, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            if (!await writes.Authorized(db, actor, false, ct)) return new(403);
            var info = await scope.ServiceProvider.GetRequiredService<IPublicInformationReader>().Read(ct);
            var purpose = info.Purpose;
            string version; string? name = null, phone = null, email = null;
            if (action is "CREATE" or "CREATE_CHAT")
            {
                if (root != Guid.Empty || actor.Role is not ("ANONYMOUS" or "CUSTOMER") || action == "CREATE_CHAT" && actor.Role != "CUSTOMER") return new(403);
                if (purpose is null) return new(503, Message: "Chưa thể nhận yêu cầu lúc này. Vui lòng thử lại sau.");
                version = writes.Hash(new { purpose.Code, purpose.Version, purpose.Body });
                if (actor.UserId is { } userId)
                {
                    var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId, ct);
                    if (await SupportWriteScope.Owner(db, actor, ct) is null) return new(403);
                    name = user.FullName; phone = user.PhoneNumber; email = user.Email;
                }
            }
            else
            {
                var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == root, ct);
                if (row is null || !await SupportWriteScope.Resource(db, actor, row, false, ct)) return new(404);
                var transition = SupportRules.Transition(actor.Role, row.Status, action, row.AssignedStaffUserId is not null);
                if (transition != 200) return new(transition);
                version = await writes.Version(db, row, ct);
            }
            var intent = new SupportIntent(Guid.NewGuid(), actor.UserId, actor.Role, actor.Binding, action, root, version,
                purpose?.Code ?? "", purpose?.Version ?? "", clock.GetUtcNow().AddHours(2));
            return new(200, new(JsonSerializer.Serialize(intent), version, name, phone, email));
        }
        catch (Exception e) when (Failure(e)) { return new(503, Message: "Chưa thể mở biểu mẫu. Vui lòng thử lại."); }
    }
    public async Task<SupportResult<SupportPage>> List(SupportActor actor, SupportFilter filter, CancellationToken ct = default)
    {
        if (!SupportRules.ValidFilter(filter)) return new(400);
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            if (actor.Guest || !await writes.Authorized(db, actor, false, ct)) return new(403);
            if (actor.Role != "ADMIN" && filter.Assignee is not null) return new(400);
            var q = Visible(db, actor.UserId, actor.Role);
            if (!string.IsNullOrEmpty(filter.Status)) q = q.Where(x => x.Status == filter.Status);
            if (filter.Assignee is { } staff) q = q.Where(x => x.AssignedStaffUserId == staff);
            if (!string.IsNullOrEmpty(filter.Code)) q = q.Where(x => x.TicketCode.StartsWith(filter.Code));
            var total = await q.CountAsync(ct);
            var ordered = actor.Role == "CUSTOMER" ? q.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
                : q.AsNoTracking().OrderBy(x => x.Status == "OPEN" && x.AssignedStaffUserId == null ? 0 : x.Status == "OPEN" || x.Status == "IN_PROGRESS" ? 1 : 2)
                    .ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id);
            var rows = await ordered.Skip((filter.Page - 1) * filter.Size).Take(filter.Size).ToArrayAsync(ct);
            Guid[] assigneeIds = actor.Role == "CUSTOMER" ? [] : rows.Where(x => x.AssignedStaffUserId != null).Select(x => x.AssignedStaffUserId!.Value).Distinct().ToArray();
            var names = await db.Users.AsNoTracking().Where(x => assigneeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.FullName, ct);
            var ids = rows.Select(x => x.Id).ToArray();
            Dictionary<Guid,int> unread = actor.Role == "ADMIN" ? new() : await db.SupportMessages.AsNoTracking()
                .Where(m => ids.Contains(m.SupportRequestId) && m.SenderUserId != actor.UserId &&
                    m.Id > (db.SupportConversationReads.Where(c => c.SupportRequestId == m.SupportRequestId && c.UserId == actor.UserId)
                        .Select(c => (long?)c.LastReadMessageId).FirstOrDefault() ?? 0))
                .GroupBy(m => m.SupportRequestId).Select(g => new { Id = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
            return new(200, new(rows.Select(x => Row(x, actor.Role == "CUSTOMER" || x.AssignedStaffUserId is null ? null : names.GetValueOrDefault(x.AssignedStaffUserId.Value)) with { UnreadMessages = unread.GetValueOrDefault(x.Id) }).ToArray(), total, filter));
        }
        catch (Exception e) when (Failure(e)) { return new(503, Message: "Chưa thể tải yêu cầu hỗ trợ. Vui lòng thử lại."); }
    }
    public async Task<SupportResult<SupportDetail>> Detail(SupportActor actor, Guid id, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            await writes.RequireTarget(db, ct);
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            var locked = await scope.ServiceProvider.GetRequiredService<IApplicationLockManager>().AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
            if (!locked.IsAcquired) return new(locked.HttpStatusCode ?? 500);
            if (actor.Guest || !await writes.Authorized(db, actor, false, ct)) return new(403);
            var q = Visible(db, actor.UserId, actor.Role); var row = await q.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null || !SupportRules.IsG02(row)) return new(404);
            string? name = null;
            if (actor.Role != "CUSTOMER" && row.AssignedStaffUserId is { } staff)
                name = await db.Users.Where(x => x.Id == staff).Select(x => x.FullName).SingleOrDefaultAsync(ct);
            var version = await writes.Version(db, row, ct);
            var closed = await db.AuditLogs.Where(x => x.EntityType == "SupportRequest" && x.EntityId == id.ToString("D")
                && (x.ActionCode == "SUPPORT_CLOSED" || x.ActionCode == "SUPPORT_CANCELLED")).OrderByDescending(x => x.Id)
                .Select(x => (DateTime?)x.OccurredAtUtc).FirstOrDefaultAsync(ct);
            var actuallyResolved = row.Status == "RESOLVED" || await db.AuditLogs.AnyAsync(x => x.EntityType == "SupportRequest"
                && x.EntityId == id.ToString("D") && x.ActionCode == "SUPPORT_RESOLVED", ct);
            if (actor.Role is "ADMIN" or "STAFF")
            { db.AuditLogs.Add(writes.Audit(actor, id, "SUPPORT_VIEWED")); await db.SaveChangesAsync(ct); }
            await tx.CommitAsync(ct);
            return new(200, new(Row(row, name), row.ContactPhone, row.ContactEmail,
                actor.Role == "CUSTOMER" ? null : row.StaffResolutionNote, actuallyResolved ? row.ResolvedAtUtc : null, closed, version));
        }
        catch (Exception e) when (Failure(e)) { return new(503, Message: "Chưa thể mở yêu cầu. Vui lòng thử lại."); }
    }
    public async Task<SupportResult<IReadOnlyList<SupportStaff>>> Staff(SupportActor actor, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        try
        {
            if (actor.Role != "ADMIN" || !await writes.Authorized(db, actor, false, ct)) return new(403);
            var users = await db.Users.AsNoTracking().Where(x => x.AccountStatus == "ACTIVE" && (x.LockoutEnd == null || x.LockoutEnd <= clock.GetUtcNow())
                && db.StaffProfiles.Any(s => s.UserId == x.Id && s.IsActiveDuty)
                && db.UserRoles.Count(r => r.UserId == x.Id) == 1
                && (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id where ur.UserId == x.Id select role.NormalizedName).Single() == "STAFF")
                .OrderBy(x => x.FullName).Select(x => new SupportStaff(x.Id, x.FullName)).ToArrayAsync(ct);
            return new(200, users);
        }
        catch (Exception e) when (Failure(e)) { return new(503); }
    }
    public Task<SupportResult<SupportReceipt>> Create(SupportActor actor, SupportSubmission input, string intent, CancellationToken ct = default)
    {
        if (actor.Role is not ("ANONYMOUS" or "CUSTOMER")) return Task.FromResult(new SupportResult<SupportReceipt>(403));
        var normalized = SupportRules.Normalize(input);
        return writes.Write(actor, "CREATE", Guid.Empty, intent, normalized, null, null, async (db, form, token) =>
        {
            await using var scope = scopes.CreateAsyncScope();
            var info = await scope.ServiceProvider.GetRequiredService<IPublicInformationReader>().Read(token);
            if (info.Purpose is null || info.Purpose.Code != form.PurposeCode || info.Purpose.Version != form.PurposeVersion
                || writes.Hash(new { info.Purpose.Code, info.Purpose.Version, info.Purpose.Body }) != form.Version)
                return new(409, Message: "Nội dung tiếp nhận vừa thay đổi. Hãy đọc lại trước khi gửi.");
            var errors = SupportRules.Validate(normalized, info.SupportedChannels);
            if (errors.Count != 0) return new(422, Message: "Kiểm tra lại thông tin bên dưới.", Errors: errors);
            if (SupportRules.Reserved(null, normalized.TopicSummary)) return new(400, Message: "Nội dung yêu cầu không hợp lệ.");
            var owner = actor.Guest ? null : await SupportWriteScope.Owner(db, actor, token);
            if (!actor.Guest && owner is null) return new(403);
            var row = new SupportRequest { Id = form.OperationId, CustomerId = owner,
                ContactName = normalized.ContactName!, ContactPhone = normalized.ContactPhone!, ContactEmail = normalized.ContactEmail,
                PreferredChannel = normalized.PreferredChannel!, SourceContext = "CONTACT_PAGE", RelatedBookingId = null,
                TopicSummary = normalized.TopicSummary!, Status = "OPEN", CreatedAtUtc = clock.GetUtcNow().UtcDateTime };
            db.SupportRequests.Add(row); return new(303, row);
        }, ct);
    }
    // A signed-in conversation is not a callback request. Identity is resolved under
    // the same transaction/actor checks as G02; the first message commits with the ticket.
    public Task<SupportResult<SupportReceipt>> CreateLive(SupportActor actor, string? message, bool acknowledged, string intent, CancellationToken ct = default)
    {
        if (actor.Role != "CUSTOMER" || actor.UserId is not Guid userId) return Task.FromResult(new SupportResult<SupportReceipt>(403));
        var body = SupportRules.Clean(message, true);
        if (!acknowledged || !SupportChatRules.ValidBody(body) || SupportRules.Reserved(null, body))
            return Task.FromResult(new SupportResult<SupportReceipt>(422, Message: "Nhập tin nhắn hợp lệ và xác nhận kết nối."));
        return writes.Write(actor, "CREATE_CHAT", Guid.Empty, intent, new { body, acknowledged }, null, null, async (db, form, token) =>
        {
            await using var scope = scopes.CreateAsyncScope();
            var info = await scope.ServiceProvider.GetRequiredService<IPublicInformationReader>().Read(token);
            if (info.Purpose is null || info.Purpose.Code != form.PurposeCode || info.Purpose.Version != form.PurposeVersion ||
                writes.Hash(new { info.Purpose.Code, info.Purpose.Version, info.Purpose.Body }) != form.Version)
                return new(409, Message: "Nội dung tiếp nhận vừa thay đổi. Hãy xác nhận lại.");
            var owner = await SupportWriteScope.Owner(db, actor, token);
            if (owner is null) return new(403);
            var user = await db.Users.SingleAsync(x => x.Id == userId, token);
            var name = SupportRules.Clean(user.FullName);
            if (name.Length == 0) name = "Khách hàng MyPet";
            var now = clock.GetUtcNow().UtcDateTime;
            var topic = body.Length > 500 ? body[..499] + "…" : body;
            var row = new SupportRequest { Id = form.OperationId, CustomerId = owner, ContactName = name.Length > 150 ? name[..150] : name,
                ContactPhone = "", ContactEmail = null, PreferredChannel = "LIVE_CHAT", SourceContext = "CHATBOT_ESCALATION",
                TopicSummary = topic, Status = "OPEN", CreatedAtUtc = now };
            db.SupportRequests.Add(row);
            db.SupportMessages.Add(new SupportMessage { SupportRequestId = row.Id, SenderUserId = userId, ClientMessageId = form.OperationId,
                SenderRole = "CUSTOMER", Body = body, CreatedAtUtc = now });
            db.AuditLogs.Add(writes.Audit(actor, row.Id, "SUPPORT_MESSAGE_SENT", form.OperationId.ToString("N")));
            return new(303, row);
        }, ct);
    }
    public Task<SupportResult<SupportReceipt>> Change(SupportActor actor, Guid id, SupportChange input, string intent, CancellationToken ct = default)
    {
        if (input.Action is not ("ASSIGN" or "REASSIGN") && input.StaffUserId is not null
            || input.Action is not ("REASSIGN" or "CLOSE") && input.ReasonCode is not null
            || input.Action != "RESOLVE" && input.Note is not null) return Task.FromResult(new SupportResult<SupportReceipt>(400));
        var reason = input.Action switch
        {
            "REASSIGN" when input.ReasonCode is not null && SupportRules.ReassignReasons.ContainsKey(input.ReasonCode) => input.ReasonCode,
            "CLOSE" when input.ReasonCode is not null && SupportRules.CloseReasons.ContainsKey(input.ReasonCode) => input.ReasonCode,
            "CANCEL" => "SUPPORT_CUSTOMER_WITHDREW",
            _ => null
        };
        return writes.Write(actor, input.Action, id, intent, input, input.StaffUserId, reason, async (db, _, token) =>
        {
            var row = await db.SupportRequests.SingleAsync(x => x.Id == id, token);
            var transition = SupportRules.Transition(actor.Role, row.Status, input.Action, row.AssignedStaffUserId is not null);
            if (transition != 200) return new(transition, Message: "Thao tác không phù hợp với trạng thái hiện tại.");
            if (input.Action is "ASSIGN" or "REASSIGN")
            {
                if (input.StaffUserId is not { } staff || staff == row.AssignedStaffUserId) return new(422, Message: "Chọn nhân viên phù hợp để giao việc.");
                var user = await db.Users.SingleOrDefaultAsync(x => x.Id == staff, token);
                if (user?.SecurityStamp is null || !await writes.Authorized(db, new(staff, "STAFF", user.SecurityStamp, actor.Binding), true, token))
                    return new(422, Message: "Nhân viên chưa sẵn sàng nhận việc. Hãy chọn lại.");
                if (input.Action == "REASSIGN" && (input.ReasonCode is null || !SupportRules.ReassignReasons.ContainsKey(input.ReasonCode)))
                    return new(422, Message: "Chọn lý do phân công lại.");
                row.AssignedStaffUserId = staff;
            }
            if (input.Action == "START") row.Status = "IN_PROGRESS";
            if (input.Action == "RESOLVE")
            {
                var note = SupportRules.Clean(input.Note, true);
                if (note.Length is < 10 or > 1000) return new(422, Message: "Ghi kết quả xử lý từ 10 đến 1.000 ký tự.");
                row.StaffResolutionNote = note; row.Status = "RESOLVED"; row.ResolvedAtUtc = clock.GetUtcNow().UtcDateTime;
            }
            if (input.Action is "CANCEL" or "CLOSE")
            {
                if (input.Action == "CLOSE" && (input.ReasonCode is null || !SupportRules.CloseReasons.ContainsKey(input.ReasonCode)))
                    return new(422, Message: "Chọn lý do đóng yêu cầu.");
                row.Status = "CLOSED"; row.ResolvedAtUtc ??= clock.GetUtcNow().UtcDateTime;
            }
            return new(303, row);
        }, ct);
    }
}
