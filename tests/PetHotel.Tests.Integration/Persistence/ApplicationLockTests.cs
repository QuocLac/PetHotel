using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Tests.Integration.Persistence;

[Collection("IsolatedSqlServer")]
public sealed class ApplicationLockTests(SqlFixture fixture)
{
    private static readonly TimeSpan DefaultSynchronizationTimeout = TimeSpan.FromSeconds(15);

    internal static async Task AwaitSignalOrWorkerFaultAsync(
        Task signalTask,
        Task workerTask,
        TimeSpan timeout)
    {
        var completed = await Task.WhenAny(signalTask, workerTask).WaitAsync(timeout);
        if (completed == workerTask && !signalTask.IsCompleted)
        {
            // Propagate worker's root exception immediately instead of hanging on signalTask
            await workerTask;
            throw new InvalidOperationException("Lock holder task completed prematurely before signaling lock acquisition.");
        }

        await signalTask.WaitAsync(timeout);
    }

    [Fact]
    public async Task Sol004_Contention_Barrier_Propagates_Holder_Fault_Immediately_And_Enforces_Bounded_Timeout()
    {
        // 1. Holder faults before setting lockHeldSignal -> root exception propagates immediately without hanging
        var faultedSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var faultedHolder = Task.FromException(new InvalidOperationException("Simulated holder acquisition failure"));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AwaitSignalOrWorkerFaultAsync(faultedSignal.Task, faultedHolder, TimeSpan.FromSeconds(5)));
        Assert.Contains("Simulated holder acquisition failure", ex.Message, StringComparison.Ordinal);

        // 2. Holder exits without setting lockHeldSignal -> deterministic InvalidOperationException immediately
        var unsetSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var prematureHolder = Task.CompletedTask;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AwaitSignalOrWorkerFaultAsync(unsetSignal.Task, prematureHolder, TimeSpan.FromSeconds(5)));

        // 3. Stalled holder never signals -> bounded TimeoutException fires deterministically
        var stalledSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var neverCompletingHolder = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await Assert.ThrowsAsync<TimeoutException>(() =>
            AwaitSignalOrWorkerFaultAsync(stalledSignal.Task, neverCompletingHolder.Task, TimeSpan.FromMilliseconds(100)));
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac012_Concurrent_Inventory_Lock_Contention_Returns_Timeout_Minus1_Rolls_Back_Immediately_And_Skips_Downstream_Queries()
    {
        using var testCts = new CancellationTokenSource(DefaultSynchronizationTimeout);
        await using var provider = await fixture.BuildRuntimeServiceProviderAsync();
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var stagedActionCode = $"UNCOMMITTED_BEFORE_LOCK_{tag}";

        var lockHeldSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseHolderSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Connection 1 holds Exclusive lock on 'pethotel:inventory' inside an explicit READ COMMITTED transaction
        var holderTask = Task.Run(async () =>
        {
            await using var scope1 = provider.CreateAsyncScope();
            var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockMgr1 = scope1.ServiceProvider.GetRequiredService<IApplicationLockManager>();

            await using var tx1 = await db1.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, testCts.Token);
            var res1 = await lockMgr1.AcquireAsync(ApplicationLockResource.Inventory, timeoutMilliseconds: 5000, testCts.Token);

            Assert.True(res1.IsAcquired);
            Assert.Contains(res1.ReturnCode, new[] { 0, 1 });

            lockHeldSignal.TrySetResult();
            await releaseHolderSignal.Task.WaitAsync(testCts.Token);

            await tx1.CommitAsync(testCts.Token);
        }, testCts.Token);

        try
        {
            await AwaitSignalOrWorkerFaultAsync(lockHeldSignal.Task, holderTask, DefaultSynchronizationTimeout);

            // Connection 2 stages an uncommitted row, contends for 'pethotel:inventory' with short timeout (250ms),
            // receives @rc = -1, automatically rolls back its transaction, and never executes downstream logic!
            var downstreamExecuted = false;
            await using var scope2 = provider.CreateAsyncScope();
            var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockMgr2 = scope2.ServiceProvider.GetRequiredService<IApplicationLockManager>();

            await using var tx2 = await db2.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, testCts.Token);
            db2.AuditLogs.Add(new AuditLog
            {
                OccurredAtUtc = DateTime.UtcNow,
                ActorType = "SYSTEM",
                ActionCode = stagedActionCode,
                EntityType = "LockProbe",
                EntityId = tag,
                Summary = "Must be rolled back when sp_getapplock returns -1"
            });
            await db2.SaveChangesAsync(testCts.Token);

            var res2 = await lockMgr2.AcquireAsync(ApplicationLockResource.Inventory, timeoutMilliseconds: 250, testCts.Token);
            if (res2.IsAcquired)
            {
                downstreamExecuted = true;
            }

            Assert.False(res2.IsAcquired);
            Assert.Equal(-1, res2.ReturnCode);
            Assert.Equal(ApplicationLockOutcomeStatus.Timeout, res2.Status);
            Assert.Equal(ApplicationLockResult.TimeoutErrorCode, res2.ErrorCode);
            Assert.Equal(503, res2.HttpStatusCode); // Never false business 409!
            Assert.Null(db2.Database.CurrentTransaction); // Rolled back immediately!
            Assert.False(downstreamExecuted);
        }
        finally
        {
            releaseHolderSignal.TrySetResult();
            await holderTask.WaitAsync(DefaultSynchronizationTimeout);
        }

        // Verify Connection 2's uncommitted AuditLog write was rolled back cleanly
        await using (var dbVerify = await fixture.CreateAppDbContextAsync(testCts.Token))
        {
            Assert.False(await dbVerify.AuditLogs.AsNoTracking().AnyAsync(a => a.ActionCode == stagedActionCode, testCts.Token));
        }
    }

    [SqlServerFact]
    [Trait("Category", "SqlServer")]
    public async Task Ac012_Wrong_IsolationLevel_And_Cancellation_And_Ordered_MultiLock_Behave_Per_Arch_4_8()
    {
        await using var provider = await fixture.BuildRuntimeServiceProviderAsync();

        // 1. Non-ReadCommitted isolation level fails closed with -999 LOCK_CONTRACT_ERROR (500) and rolls back
        await using (var scopeIso = provider.CreateAsyncScope())
        {
            var db = scopeIso.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockMgr = scopeIso.ServiceProvider.GetRequiredService<IApplicationLockManager>();

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var res = await lockMgr.AcquireAsync(ApplicationLockResource.Inventory);

            Assert.False(res.IsAcquired);
            Assert.Equal(-999, res.ReturnCode);
            Assert.Equal(500, res.HttpStatusCode);
            Assert.Null(db.Database.CurrentTransaction);
        }

        // 2. Pre-cancelled token returns -2 REQUEST_CANCELLED (499) and rolls back
        await using (var scopeCancel = provider.CreateAsyncScope())
        {
            var db = scopeCancel.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockMgr = scopeCancel.ServiceProvider.GetRequiredService<IApplicationLockManager>();

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            using var cts = new CancellationTokenSource();
            await cts.CancelAsync();

            var res = await lockMgr.AcquireAsync(ApplicationLockResource.Inventory, 1000, cts.Token);
            Assert.False(res.IsAcquired);
            Assert.Equal(-2, res.ReturnCode);
            Assert.Equal(499, res.HttpStatusCode);
            Assert.Null(db.Database.CurrentTransaction);
        }

        // 3. Canonical multi-resource lock acquisition (inventory -> promo) succeeds on real SQL Server
        await using (var scopeMulti = provider.CreateAsyncScope())
        {
            var db = scopeMulti.ServiceProvider.GetRequiredService<AppDbContext>();
            var lockMgr = scopeMulti.ServiceProvider.GetRequiredService<IApplicationLockManager>();

            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var promoId = Guid.NewGuid();
            var res = await lockMgr.AcquireMultipleAsync(
            [
                ApplicationLockResource.ForPromotion(promoId),
                ApplicationLockResource.Inventory
            ]);

            Assert.True(res.IsAcquired);
            Assert.Equal($"pethotel:promo:{promoId.ToString("D").ToUpperInvariant()}", res.ResourceName);
            await tx.CommitAsync();
        }
    }
}
