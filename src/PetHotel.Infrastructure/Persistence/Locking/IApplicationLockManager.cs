namespace PetHotel.Infrastructure.Persistence.Locking;

public interface IApplicationLockManager
{
    public const int DefaultTimeoutMilliseconds = 5000;

    Task<ApplicationLockResult> AcquireAsync(
        ApplicationLockResource resource,
        int timeoutMilliseconds = DefaultTimeoutMilliseconds,
        CancellationToken cancellationToken = default);

    Task<ApplicationLockResult> AcquireMultipleAsync(
        IReadOnlyCollection<ApplicationLockResource> resources,
        int timeoutMilliseconds = DefaultTimeoutMilliseconds,
        CancellationToken cancellationToken = default);
}
