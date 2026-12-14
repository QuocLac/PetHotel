using System.Data;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Inventory;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence;

public sealed class SqlBusinessAdmin(AppDbContext db, InventoryWriteScope access, IApplicationLockManager locks, TimeProvider clock)
{
    internal DateTime UtcNow => clock.GetUtcNow().UtcDateTime;
    internal DateOnly Today => Application.Analytics.AnalyticsPeriod.HotelDate(clock.GetUtcNow());

    private static InventoryActor AccessActor(WorkspaceActor actor) => new(actor.UserId, actor.Stamp, actor.Role);

    internal Task<bool> CanRead(WorkspaceActor actor, CancellationToken ct) =>
        actor.Role == "ADMIN" ? access.Authorized(db, AccessActor(actor), false, ct) : Task.FromResult(false);

    internal async Task<InventoryResult> Write(WorkspaceActor actor, Func<Task<InventoryResult>> apply, CancellationToken ct)
    {
        if (actor.Role != "ADMIN") return new(403);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            var acquired = await locks.AcquireMultipleAsync([ApplicationLockResource.Inventory, ApplicationLockResource.AdminInvariant],
                cancellationToken: ct);
            if (!acquired.IsAcquired) return new(409, "Đang có người cập nhật dữ liệu. Hãy tải lại và thử lại.");
            if (!await access.Authorized(db, AccessActor(actor), true, ct)) return new(403);

            var result = await apply();
            if (!result.Success) return result;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        finally
        {
            // The next write must read the state committed by other transactions.
            db.ChangeTracker.Clear();
        }
    }

    internal void Audit(WorkspaceActor actor, string action, string entity, Guid key, string summary, string? reason = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActionCode = action, EntityType = entity, EntityId = key.ToString("D"),
            OccurredAtUtc = UtcNow, ActorUserId = actor.UserId, ActorType = "USER", ActorRoleSnapshot = "ADMIN",
            Summary = summary, Reason = reason, CorrelationId = actor.Correlation[..Math.Min(64, actor.Correlation.Length)]
        });
    }
}
