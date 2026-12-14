namespace PetHotel.Infrastructure.Persistence.Support;
/// <summary>Uses the existing support target guard in runtime composition. Isolated test composition can supply its own verified target.</summary>
public interface ISupportChatDatabaseGuard
{
    Task Verify(AppDbContext db, CancellationToken ct);
}
public sealed class SupportChatDatabaseGuard(SupportWriteScope writes) : ISupportChatDatabaseGuard
{
    public Task Verify(AppDbContext db, CancellationToken ct) => writes.RequireTarget(db, ct);
}
