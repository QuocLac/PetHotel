using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
namespace PetHotel.Infrastructure.Persistence.Admin;
internal static class AdminDenialAudit
{
    // Called only after the failed command transaction is explicitly rolled back.
    internal static async Task Record(IServiceScopeFactory factory,AdminActor actor,CancellationToken ct)
    {
        await using var scope=factory.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var exists=await db.Users.AnyAsync(u=>u.Id==actor.Id,ct);if(!exists)return;
        var role=await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==actor.Id select r.Name).FirstOrDefaultAsync(ct);
        var hmac=scope.ServiceProvider.GetRequiredService<AuthFingerprint>();
        db.AuditLogs.Add(new AuditLog{OccurredAtUtc=scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime,ActorUserId=actor.Id,ActorType="USER",ActorRoleSnapshot=role,ActionCode="AUTHZ_ADMIN_ACCESS_DENIED",EntityType="AdminRoute",EntityId="/Admin",Summary="Post-lock administrator authorization denied.",CorrelationId=actor.Correlation.Length>64?actor.Correlation[..64]:actor.Correlation,IpAddressHash=hmac.Hash(actor.Ip),IpHashKeyVersion=hmac.Version});
        await db.SaveChangesAsync(ct);
    }
}
