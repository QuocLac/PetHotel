using System.Data;
using System.Data.SqlTypes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Support;

public sealed record SupportDatabaseTarget(bool Staging);

// ponytail: existing global AdminInvariant serializes these low-volume writes;
// introduce per-ticket locks only if measured throughput needs it, preserving actor lock order.
public sealed class SupportWriteScope(IServiceScopeFactory scopes, TimeProvider clock, AuthFingerprint fingerprints,
    ISupportCommitObserver observer, ILogger<SupportWriteScope> log, SupportDatabaseTarget target)
{
    public static readonly Guid DatabaseGuid = new("53a98005-ef14-4f87-b41d-4aab688ae9d7");
    public static readonly string[] Mutations = ["SUPPORT_CREATED", "SUPPORT_ASSIGNED", "SUPPORT_STARTED", "SUPPORT_RESOLVED", "SUPPORT_CLOSED", "SUPPORT_CANCELLED"];

    public static async Task Target(AppDbContext db, CancellationToken ct)
    {
        var id = await db.Database.SqlQueryRaw<Guid>("SELECT database_guid AS [Value] FROM sys.database_recovery_status WHERE database_id=DB_ID()")
            .SingleAsync(ct);
        if (db.Database.GetDbConnection().Database != "PetHotel" || id != DatabaseGuid) throw new IOException("Wrong Development database.");
    }
    internal async Task RequireTarget(AppDbContext db, CancellationToken ct)
    {
        if (!target.Staging)
        {
            await Target(db, ct);
            return;
        }
        if (!await StagingDatabaseIdentity.IsApproved(db, ct))
            throw new IOException("Support requires the verified Staging database and its dedicated runtime login.");
    }
    public async Task<bool> Authorized(AppDbContext db, SupportActor actor, bool locked, CancellationToken ct)
    {
        if (actor.Guest) return !string.IsNullOrEmpty(actor.Binding);
        if (actor.UserId is null || actor.UserId == Guid.Empty || actor.Role is not ("CUSTOMER" or "STAFF" or "ADMIN")) return false;
        var user = locked
            ? await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK) WHERE Id={actor.UserId}").SingleOrDefaultAsync(ct)
            : await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actor.UserId, ct);
        if (user is null || user.AccountStatus != "ACTIVE" || user.LockoutEnd > clock.GetUtcNow() || user.SecurityStamp is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(user.SecurityStamp), Encoding.UTF8.GetBytes(actor.Stamp))) return false;
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == user.Id select r.NormalizedName).ToArrayAsync(ct);
        return roles.Length == 1 && roles[0] == actor.Role
            && (actor.Role != "STAFF" || await db.StaffProfiles.AnyAsync(x => x.UserId == user.Id && x.IsActiveDuty, ct));
    }
    public static Task<Guid?> Owner(AppDbContext db, SupportActor actor, CancellationToken ct) =>
        db.CustomerProfiles.Where(x => x.UserId == actor.UserId).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
    public static async Task<bool> Resource(AppDbContext db, SupportActor actor, SupportRequest row, bool replay, CancellationToken ct, Guid? knownOwner = null)
    {
        if (!SupportRules.IsG02(row)) return false;
        return actor.Role switch
        {
            "ADMIN" => true,
            "CUSTOMER" => row.CustomerId is not null && row.CustomerId == (knownOwner ?? await Owner(db, actor, ct)),
            "STAFF" => row.AssignedStaffUserId == actor.UserId && (SupportRules.Open(row.Status) || replay),
            _ => false
        };
    }
    public async Task<string> Version(AppDbContext db, SupportRequest row, CancellationToken ct)
    {
        var entity = row.Id.ToString("D");
        var revision = await db.AuditLogs.Where(x => x.EntityType == "SupportRequest" && x.EntityId == entity && Mutations.Contains(x.ActionCode))
            .MaxAsync(x => (long?)x.Id, ct) ?? 0;
        return fingerprints.Hash(JsonSerializer.Serialize(new { revision, row.Id, row.TicketCode, row.CustomerId, row.ContactName,
            row.ContactPhone, row.ContactEmail, row.PreferredChannel, row.SourceContext, row.RelatedBookingId, row.TopicSummary,
            row.Status, row.AssignedStaffUserId, row.StaffResolutionNote, row.CreatedAtUtc, row.ResolvedAtUtc }));
    }
    public string Hash(object value) => fingerprints.Hash(JsonSerializer.Serialize(value));
    public AuditLog Audit(SupportActor actor, Guid id, string action, string? correlation = null, string? reason = null, string? purpose = null) => new()
    {
        ActorUserId = actor.UserId, ActorType = actor.Guest ? "ANONYMOUS" : "USER",
        ActorRoleSnapshot = actor.Guest ? null : actor.Role, EntityType = "SupportRequest", EntityId = id.ToString("D"),
        ActionCode = action, Summary = purpose is null ? "Thao tác hỗ trợ khách hàng." : "Tiếp nhận hỗ trợ; mục đích " + purpose,
        Reason = reason, CorrelationId = correlation, IpAddressHash = actor.IpHash, IpHashKeyVersion = actor.IpKey,
        OccurredAtUtc = clock.GetUtcNow().UtcDateTime
    };
    public static SupportReceipt Receipt(SupportRequest row) => new(row.Id, row.TicketCode, row.PreferredChannel, row.CreatedAtUtc);

    public async Task<SupportResult<SupportReceipt>> Write(SupportActor actor, string action, Guid root, string token, object payload,
        Guid? assignee, string? reason,
        Func<AppDbContext, SupportIntent, CancellationToken, Task<SupportResult<SupportRequest>>> apply, CancellationToken ct)
    {
        SupportIntent intent;
        try { intent = JsonSerializer.Deserialize<SupportIntent>(token) ?? throw new JsonException(); }
        catch (Exception e) when (e is JsonException or ArgumentException) { return new(400, Message: "Biểu mẫu không hợp lệ."); }
        if (intent.ActorId != actor.UserId || intent.Role != actor.Role || intent.Binding != actor.Binding || intent.Action != action
            || intent.RootId != root || intent.OperationId == Guid.Empty) return new(400, Message: "Biểu mẫu không đúng thao tác.");
        if (intent.Expires <= clock.GetUtcNow()) return new(409, Message: "Biểu mẫu đã hết hạn. Hãy xem lại thông tin trước khi tiếp tục.");
        var eventCode = SupportRules.ActionCode(action);
        if (eventCode.Length == 0) return new(400);
        var prefix = intent.OperationId.ToString("N") + ":";
        var correlation = prefix + Hash(new { actor.Binding, action, root, intent.Version, payload })[..31];
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var committing = false;
            try
            {
                await RequireTarget(db, ct);
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                await observer.Observe("BeforeLocks", ct);
                var result = await scope.ServiceProvider.GetRequiredService<IApplicationLockManager>().AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct);
                if (!result.IsAcquired)
                {
                    if (result.ReturnCode == -3 && attempt < 2) continue;
                    return new(result.HttpStatusCode ?? 500, Message: "Chưa thể xử lý yêu cầu. Vui lòng thử lại.");
                }
                foreach (var id in new[] { actor.UserId, assignee }.Where(x => x is not null).Select(x => x!.Value).Distinct().OrderBy(x => new SqlGuid(x)))
                    await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK) WHERE Id={id}").SingleOrDefaultAsync(ct);
                if (!await Authorized(db, actor, true, ct)) return new(403, Message: "Phiên làm việc không còn hợp lệ.");
                var prior = await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(x => x.ActorUserId == actor.UserId && x.ActionCode == eventCode
                    && x.CorrelationId != null && x.CorrelationId.StartsWith(prefix), ct);
                if (prior is not null)
                    return await Replay(db, actor, prior, correlation, action, ct);
                var owner = actor.Role == "CUSTOMER" ? await Owner(db, actor, ct) : null;
                if (root != Guid.Empty)
                {
                    var row = await db.SupportRequests.FromSqlInterpolated($"SELECT * FROM dbo.SupportRequest WITH(UPDLOCK) WHERE Id={root}").SingleOrDefaultAsync(ct);
                    if (row is null || !await Resource(db, actor, row, false, ct, owner)) return new(404);
                    if (await Version(db, row, ct) != intent.Version) return new(409, Message: "Yêu cầu vừa được cập nhật. Xem thông tin mới trước khi tiếp tục.");
                }
                var applied = await apply(db, intent, ct);
                if (!applied.Success || applied.Value is null) return new(applied.Status, Message: applied.Message, Errors: applied.Errors);
                var ticket = applied.Value;
                await db.SaveChangesAsync(ct); await observer.Observe("AfterFlush", ct);
                var audit = Audit(actor, ticket.Id, eventCode, correlation, reason,
                    action is "CREATE" or "CREATE_CHAT" ? intent.PurposeCode + "/" + intent.PurposeVersion : null);
                db.AuditLogs.Add(audit); await db.SaveChangesAsync(ct); await observer.Observe("AfterAudit", ct);
                if (action is "ASSIGN" or "REASSIGN")
                {
                    var dedup = "support:" + ticket.Id.ToString("N") + ":" + assignee!.Value.ToString("N") + ":" + audit.Id;
                    db.InAppNotifications.Add(new InAppNotification { Id = Guid.NewGuid(), RecipientUserId = assignee.Value,
                        NotificationType = "SUPPORT_ASSIGNED", Priority = "NORMAL", Title = "Có yêu cầu hỗ trợ được giao",
                        MessageBody = "Yêu cầu " + ticket.TicketCode + " đang chờ bạn xử lý.", TargetEntityType = "SupportRequest",
                        TargetEntityId = ticket.Id.ToString("D"), DeduplicationKey = dedup, CreatedAtUtc = clock.GetUtcNow().UtcDateTime });
                    await db.SaveChangesAsync(ct); await observer.Observe("AfterNotification", ct);
                }
                if ((action is "RESOLVE" or "CLOSE") && ticket.CustomerId is Guid customerId)
                {
                    var recipient = await db.CustomerProfiles.Where(c => c.Id == customerId)
                        .Select(c => (Guid?)c.UserId).SingleOrDefaultAsync(ct);
                    if (recipient is Guid customer)
                    {
                        db.InAppNotifications.Add(new()
                        {
                            RecipientUserId = customer,
                            NotificationType = "SUPPORT_UPDATED",
                            Priority = "NORMAL",
                            Title = action == "RESOLVE" ? "Yêu cầu hỗ trợ đã được xử lý" : "Yêu cầu hỗ trợ đã đóng",
                            MessageBody = $"Xem trạng thái yêu cầu {ticket.TicketCode} trong MyPet.",
                            TargetEntityType = "SupportRequest",
                            TargetEntityId = ticket.Id.ToString("D"),
                            DeduplicationKey = $"support:{ticket.Id:N}:{customer:N}:{audit.Id}",
                            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
                        });
                        await db.SaveChangesAsync(ct); await observer.Observe("AfterNotification", ct);
                    }
                }
                await observer.Observe("BeforeCommit", ct); ct.ThrowIfCancellationRequested();
                committing = true; await tx.CommitAsync(CancellationToken.None); await observer.Observe("AfterCommit", CancellationToken.None);
                return new(303, Receipt(ticket), "Yêu cầu đã được cập nhật.");
            }
            catch (Exception e) when (!committing && SqlNumber(e) == 1205)
            { if (attempt == 2) return new(503, Message: "Chưa thể xử lý yêu cầu. Vui lòng thử lại."); }
            catch (Exception e) when (!committing && SqlNumber(e) is 2601 or 2627)
            { if (action is not ("CREATE" or "CREATE_CHAT") || attempt == 2) return new(409, Message: "Chưa thể ghi nhận thao tác. Hãy tải lại thông tin."); }
            catch (OperationCanceledException) when (!committing) { return new(499, Message: "Yêu cầu đã dừng."); }
            catch (Exception e) when (e is SqlException or DbUpdateException or IOException or TimeoutException or OperationCanceledException)
            {
                log.LogWarning("Support {Action} failed ({Kind}, SQL {Number}); commit attempted {CommitAttempted}.", action, e.GetType().Name, SqlNumber(e), committing);
                if (committing)
                {
                    var replay = await Recover(actor, eventCode, prefix, correlation, action);
                    if (replay is not null) return replay;
                }
                return new(503, Message: committing ? "Chưa xác nhận được kết quả. Hãy kiểm tra lại bằng thao tác này trước khi gửi yêu cầu mới."
                    : "Chưa thể xử lý lúc này. Nội dung bạn nhập vẫn được giữ.", CommitUnknown: committing);
            }
            finally { db.ChangeTracker.Clear(); }
        }
        return new(503, Message: "Chưa thể xử lý yêu cầu. Vui lòng thử lại.");
    }

    private static int? SqlNumber(Exception e) => (e as SqlException ?? e.InnerException as SqlException)?.Number;
    private static async Task<SupportResult<SupportReceipt>> Replay(AppDbContext db, SupportActor actor, AuditLog audit, string correlation, string action, CancellationToken ct)
    {
        if (audit.CorrelationId != correlation) return new(409, Message: "Thao tác này đã được dùng với nội dung khác. Hãy kiểm tra yêu cầu đã gửi.");
        if (!Guid.TryParse(audit.EntityId, out var id)) return new(503);
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null || !SupportRules.IsG02(row) || action is not ("CREATE" or "CREATE_CHAT") && !await Resource(db, actor, row, true, ct)) return new(404);
        if (action is "CREATE" or "CREATE_CHAT" && actor.Role == "CUSTOMER" && row.CustomerId != await Owner(db, actor, ct)) return new(404);
        return new(303, Receipt(row), "Thao tác đã được ghi nhận.");
    }
    private async Task<SupportResult<SupportReceipt>?> Recover(SupportActor actor, string eventCode, string prefix, string correlation, string action)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try
        {
            await observer.Observe("BeforeRecovery", timeout.Token);
            await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await RequireTarget(db, timeout.Token);
            if (!await Authorized(db, actor, false, timeout.Token)) return new(403);
            var audit = await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(x => x.ActorUserId == actor.UserId && x.ActionCode == eventCode
                && x.CorrelationId != null && x.CorrelationId.StartsWith(prefix), timeout.Token);
            return audit is null ? null : await Replay(db, actor, audit, correlation, action, timeout.Token);
        }
        catch (Exception e) when (e is SqlException or IOException or TimeoutException or OperationCanceledException) { return null; }
    }
}
