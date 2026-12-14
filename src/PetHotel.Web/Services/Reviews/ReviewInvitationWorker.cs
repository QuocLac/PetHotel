using PetHotel.Infrastructure.Persistence.Reviews;

namespace PetHotel.Web.Services.Reviews;

public sealed class ReviewInvitationWorker(IServiceScopeFactory scopes, TimeProvider clock, IConfiguration configuration,
    ILogger<ReviewInvitationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("Reviews:ReminderWorkerEnabled", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SqlReviewInvitations>().Tick(ct);
            }
            catch (Exception e) when (e is Microsoft.Data.SqlClient.SqlException or Microsoft.EntityFrameworkCore.DbUpdateException or TimeoutException)
            { logger.LogWarning("REVIEW_REMINDER_STORAGE_UNAVAILABLE"); }
        }
    }
}
