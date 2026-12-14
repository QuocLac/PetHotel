using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed partial class SqlDashboardReader(AppDbContext db, TimeProvider clock, Reviews.SqlPublicReviews reviews, SqlOperatingResults? operatingResults = null) : IDashboardReader
{
    private async Task<string?> CheckActor(WorkspaceActor actor, string role, CancellationToken ct)
    {
        if (actor.UserId == Guid.Empty || actor.Role != role || string.IsNullOrEmpty(actor.Stamp)) return null;

        var now = clock.GetUtcNow();
        var member = await db.Users.AsNoTracking().Where(u => u.Id == actor.UserId &&
                u.AccountStatus == "ACTIVE" && u.SecurityStamp == actor.Stamp &&
                (u.LockoutEnd == null || u.LockoutEnd <= now))
            .Select(u => new
            {
                u.FullName,
                Roles = (from mapping in db.UserRoles
                    join r in db.Roles on mapping.RoleId equals r.Id
                    where mapping.UserId == u.Id
                    select r.NormalizedName).ToArray()
            }).SingleOrDefaultAsync(ct);

        return member?.Roles is [var current] && current == role ? member.FullName : null;
    }

    // Only notices addressed to this authenticated, freshly validated actor. Navigation
    // goes through the existing notification center which rechecks resource visibility.
    private async Task<DashboardNoticePanel> Notices(WorkspaceActor actor, CancellationToken ct)
    {
        var rows = db.InAppNotifications.AsNoTracking().Where(n => n.RecipientUserId == actor.UserId);
        var unread = await rows.CountAsync(n => !n.IsRead, ct);
        var items = await rows.OrderByDescending(n => !n.IsRead)
            .ThenByDescending(n => n.Priority == "CRITICAL_ALERT")
            .ThenByDescending(n => n.Priority == "HIGH")
            .ThenByDescending(n => n.CreatedAtUtc).ThenBy(n => n.Id).Take(5)
            .Select(n => new DashboardNotice(n.Title, n.Priority, n.CreatedAtUtc, n.IsRead)).ToArrayAsync(ct);
        return new(unread, items);
    }

    private IQueryable<GroomingAppointment> Grooming => db.Set<GroomingAppointment>().AsNoTracking();

    private static bool Includes(string filter, string service) => filter == "all" || filter == service;
}
