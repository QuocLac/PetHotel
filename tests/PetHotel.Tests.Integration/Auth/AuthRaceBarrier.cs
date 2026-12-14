using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
namespace PetHotel.Tests.Integration.Auth;

// Hold the first transaction after SQL grants its UPDLOCK until the competing command starts.
internal sealed class AuthRaceBarrier : DbCommandInterceptor
{
    private int sequence;
    public bool Active { get; set; }
    public TaskCompletionSource Held { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Waiting { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Arm() { sequence = 0; Held = new(TaskCreationOptions.RunContinuationsAsynchronously); Waiting = new(TaskCreationOptions.RunContinuationsAsynchronously); Release = new(TaskCreationOptions.RunContinuationsAsynchronously); Active = true; }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData e, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    { if (Active && command.CommandText.Contains("UPDLOCK") && Interlocked.Increment(ref sequence) == 2) Waiting.TrySetResult(); return ValueTask.FromResult(result); }
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData e, DbDataReader reader, CancellationToken ct = default)
    {
        if (Active && command.CommandText.Contains("UPDLOCK") && Held.TrySetResult())
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
        return reader;
    }
}
