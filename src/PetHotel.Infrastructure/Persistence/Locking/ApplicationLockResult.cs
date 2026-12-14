namespace PetHotel.Infrastructure.Persistence.Locking;

public enum ApplicationLockOutcomeStatus
{
    AcquiredImmediately = 0,
    AcquiredAfterWait = 1,
    Timeout = -1,
    Cancelled = -2,
    DeadlockVictim = -3,
    ContractError = -999
}

public sealed record ApplicationLockResult(
    bool IsAcquired,
    int ReturnCode,
    ApplicationLockOutcomeStatus Status,
    string ResourceName,
    string? ErrorCode,
    int? HttpStatusCode,
    bool IsRetryable)
{
    public const string TimeoutErrorCode = "LOCK_ACQUISITION_TIMEOUT";
    public const string CancelledErrorCode = "REQUEST_CANCELLED";
    public const string DeadlockErrorCode = "LOCK_DEADLOCK_EXHAUSTED";
    public const string ContractErrorCode = "LOCK_CONTRACT_ERROR";

    public static ApplicationLockResult Granted(string resourceName, int returnCode) =>
        new(
            IsAcquired: true,
            ReturnCode: returnCode,
            Status: returnCode == 0
                ? ApplicationLockOutcomeStatus.AcquiredImmediately
                : ApplicationLockOutcomeStatus.AcquiredAfterWait,
            ResourceName: resourceName,
            ErrorCode: null,
            HttpStatusCode: null,
            IsRetryable: false);

    public static ApplicationLockResult FromFailureCode(string resourceName, int returnCode) =>
        returnCode switch
        {
            -1 => new(
                IsAcquired: false,
                ReturnCode: -1,
                Status: ApplicationLockOutcomeStatus.Timeout,
                ResourceName: resourceName,
                ErrorCode: TimeoutErrorCode,
                HttpStatusCode: 503,
                IsRetryable: true),
            -2 => new(
                IsAcquired: false,
                ReturnCode: -2,
                Status: ApplicationLockOutcomeStatus.Cancelled,
                ResourceName: resourceName,
                ErrorCode: CancelledErrorCode,
                HttpStatusCode: 499,
                IsRetryable: false),
            -3 => new(
                IsAcquired: false,
                ReturnCode: -3,
                Status: ApplicationLockOutcomeStatus.DeadlockVictim,
                ResourceName: resourceName,
                ErrorCode: DeadlockErrorCode,
                HttpStatusCode: 503,
                IsRetryable: true),
            _ => new(
                IsAcquired: false,
                ReturnCode: returnCode < 0 ? returnCode : -999,
                Status: ApplicationLockOutcomeStatus.ContractError,
                ResourceName: resourceName,
                ErrorCode: ContractErrorCode,
                HttpStatusCode: 500,
                IsRetryable: false)
        };
}
