using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace PetHotel.Infrastructure.Persistence.Locking;

public sealed class SqlServerApplicationLockManager(
    AppDbContext dbContext,
    ILogger<SqlServerApplicationLockManager> logger) : IApplicationLockManager
{
    public Task<ApplicationLockResult> AcquireAsync(
        ApplicationLockResource resource,
        int timeoutMilliseconds = IApplicationLockManager.DefaultTimeoutMilliseconds,
        CancellationToken cancellationToken = default) =>
        AcquireAsync(resource, IsolationLevel.ReadCommitted, timeoutMilliseconds, cancellationToken);

    private async Task<ApplicationLockResult> AcquireAsync(
        ApplicationLockResource resource,
        IsolationLevel requiredIsolation,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resource);

        var currentTransaction = dbContext.Database.CurrentTransaction;
        if (currentTransaction is null)
        {
            logger.LogCritical(
                "Application lock contract violation for resource {Resource}: no active explicit database transaction.",
                resource.Name);
            return ApplicationLockResult.FromFailureCode(resource.Name, -999);
        }

        if (timeoutMilliseconds < 0 || string.IsNullOrWhiteSpace(resource.Name) || resource.Name.Length > 255)
        {
            logger.LogCritical(
                "Application lock contract violation for resource {Resource}: invalid lock parameters (timeout={TimeoutMs}).",
                resource.Name,
                timeoutMilliseconds);
            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, -999);
        }

        if (currentTransaction.GetDbTransaction() is not SqlTransaction sqlTransaction
            || dbContext.Database.GetDbConnection() is not SqlConnection sqlConnection)
        {
            logger.LogCritical(
                "Application lock contract violation for resource {Resource}: underlying connection/transaction is not SqlClient.",
                resource.Name);
            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, -999);
        }

        if (sqlTransaction.IsolationLevel != requiredIsolation)
        {
            logger.LogCritical(
                "Application lock contract violation for resource {Resource}: expected {RequiredIsolation} transaction but found {IsolationLevel}.",
                resource.Name,
                requiredIsolation,
                sqlTransaction.IsolationLevel);
            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, -999);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            await using var command = sqlConnection.CreateCommand();
            command.Transaction = sqlTransaction;
            command.CommandText = "sys.sp_getapplock";
            command.CommandType = CommandType.StoredProcedure;
            command.CommandTimeout = Math.Max(15, (timeoutMilliseconds / 1000) + 10);

            command.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = resource.Name });
            command.Parameters.Add(new SqlParameter("@LockMode", SqlDbType.NVarChar, 32) { Value = "Exclusive" });
            command.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.NVarChar, 32) { Value = "Transaction" });
            command.Parameters.Add(new SqlParameter("@LockTimeout", SqlDbType.Int) { Value = timeoutMilliseconds });
            command.Parameters.Add(new SqlParameter("@DbPrincipal", SqlDbType.NVarChar, 32) { Value = "public" });

            var returnValueParameter = new SqlParameter("@ReturnValue", SqlDbType.Int)
            {
                Direction = ParameterDirection.ReturnValue
            };
            command.Parameters.Add(returnValueParameter);

            await command.ExecuteNonQueryAsync(cancellationToken);

            if (returnValueParameter.Value is not int returnCode)
            {
                logger.LogCritical(
                    "Application lock contract violation for resource {Resource}: sp_getapplock did not populate integer return code.",
                    resource.Name);
                await SafeRollbackAsync(currentTransaction);
                return ApplicationLockResult.FromFailureCode(resource.Name, -999);
            }

            if (returnCode >= 0)
            {
                return ApplicationLockResult.Granted(resource.Name, returnCode);
            }

            if (returnCode <= -999)
            {
                logger.LogCritical(
                    "sp_getapplock returned contract/parameter failure code {ReturnCode} for resource {Resource}.",
                    returnCode,
                    resource.Name);
            }
            else
            {
                logger.LogWarning(
                    "sp_getapplock failed with return code {ReturnCode} for resource {Resource}; rolling back transaction.",
                    returnCode,
                    resource.Name);
            }

            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, returnCode);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning(
                "sp_getapplock acquisition cancelled for resource {Resource}; rolling back transaction.",
                resource.Name);
            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, -2);
        }
        catch (SqlException ex) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                ex,
                "sp_getapplock interrupted by cancellation for resource {Resource}; rolling back transaction.",
                resource.Name);
            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, -2);
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            logger.LogWarning(
                ex,
                "sp_getapplock chosen as deadlock victim (SQL 1205) for resource {Resource}; rolling back transaction.",
                resource.Name);
            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, -3);
        }
        catch (Exception ex)
        {
            logger.LogCritical(
                ex,
                "Unexpected exception during sp_getapplock for resource {Resource}; rolling back transaction.",
                resource.Name);
            await SafeRollbackAsync(currentTransaction);
            return ApplicationLockResult.FromFailureCode(resource.Name, -999);
        }
    }

    public Task<ApplicationLockResult> AcquireMultipleAsync(
        IReadOnlyCollection<ApplicationLockResource> resources,
        int timeoutMilliseconds = IApplicationLockManager.DefaultTimeoutMilliseconds,
        CancellationToken cancellationToken = default) =>
        AcquireMultipleAsync(resources, IsolationLevel.ReadCommitted, timeoutMilliseconds, cancellationToken);

    // Intake reads care records and room allocations in the same transaction as the receipt.
    internal Task<ApplicationLockResult> AcquireForPetIntakeAsync(CancellationToken cancellationToken) =>
        AcquireMultipleAsync([ApplicationLockResource.Inventory, ApplicationLockResource.AdminInvariant],
            IsolationLevel.Serializable, IApplicationLockManager.DefaultTimeoutMilliseconds, cancellationToken);

    private async Task<ApplicationLockResult> AcquireMultipleAsync(
        IReadOnlyCollection<ApplicationLockResource> resources,
        IsolationLevel requiredIsolation,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (resources.Count == 0)
        {
            var currentTransaction = dbContext.Database.CurrentTransaction;
            if (currentTransaction is not null)
            {
                await SafeRollbackAsync(currentTransaction);
            }
            return ApplicationLockResult.FromFailureCode(string.Empty, -999);
        }

        var ordered = ApplicationLockResource.OrderCanonically(resources);
        ApplicationLockResult? lastGranted = null;

        foreach (var resource in ordered)
        {
            var result = await AcquireAsync(resource, requiredIsolation, timeoutMilliseconds, cancellationToken);
            if (!result.IsAcquired)
            {
                return result;
            }
            lastGranted = result;
        }

        return lastGranted!;
    }

    private async Task SafeRollbackAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception rollbackEx)
        {
            logger.LogWarning(rollbackEx, "Rollback after failed sp_getapplock encountered an exception (transaction may already be rolled back by SQL Server).");
        }
    }
}
