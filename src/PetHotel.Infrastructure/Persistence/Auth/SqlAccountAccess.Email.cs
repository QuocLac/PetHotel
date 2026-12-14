using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Infrastructure.Persistence.Auth;

public sealed partial class SqlAccountAccess
{
    public async Task RequestEmailConfirmation(string email, CancellationToken ct)
    {
        var canonical = Credentials.Email(email);
        if (canonical is null || emailQueue?.Enabled != true) return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await Locked(canonical, ct);
        if (user is null || user.EmailConfirmed || user.AccountStatus != "ACTIVE" ||
            !await CustomerUserIds.AnyAsync(x => x == user.Id, ct) ||
            await HasRecentAccountMail(user.Id, "AUTH_CONFIRM_EMAIL", ct)) return;
        QueueAccountMail(user, "AUTH_CONFIRM_EMAIL", "Xác thực email MyPet", await manager.GenerateEmailConfirmationTokenAsync(user));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RequestEmailConfirmation(Guid id, CancellationToken ct)
    {
        if (emailQueue?.Enabled != true) return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH (UPDLOCK) WHERE Id={id}")
            .SingleOrDefaultAsync(ct);
        if (user is null || user.EmailConfirmed || user.AccountStatus != "ACTIVE" ||
            !await CustomerUserIds.AnyAsync(x => x == id, ct) ||
            await HasRecentAccountMail(id, "AUTH_CONFIRM_EMAIL", ct)) return;
        QueueAccountMail(user, "AUTH_CONFIRM_EMAIL", "Xác thực email MyPet", await manager.GenerateEmailConfirmationTokenAsync(user));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<bool> ConfirmEmail(Guid id, string token, string ip, CancellationToken ct)
    {
        if (id == Guid.Empty || token.Length is < 1 or > 4096) return false;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.AccountStatus == "ACTIVE", ct);
        if (user is null || user.EmailConfirmed) return false;
        if (!await manager.VerifyUserTokenAsync(user, manager.Options.Tokens.EmailConfirmationTokenProvider,
            UserManagerPurpose, token)) return false;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = Now;
        if (await Expected(user).Where(x => !x.EmailConfirmed).ExecuteUpdateAsync(update => update
            .SetProperty(x => x.EmailConfirmed, true).SetProperty(x => x.UpdatedAtUtc, now), ct) != 1) return false;
        Audit(id, "AUTH_EMAIL_CONFIRMED", ip);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private const string UserManagerPurpose = "EmailConfirmation";

    private Task<bool> HasRecentAccountMail(Guid id, string template, CancellationToken ct)
    {
        var limit = Now.AddMinutes(-2);
        return db.EmailDispatchLogs.AnyAsync(x => x.RecipientUserId == id && x.TemplateCode == template &&
            x.ProviderName == "SMTP" && x.EnvironmentMode == emailQueue!.EnvironmentMode && x.CreatedAtUtc > limit, ct);
    }

    private void QueueAccountMail(ApplicationUser user, string template, string subject, string token)
    {
        db.EmailDispatchLogs.Add(new EmailDispatchLog
        {
            RecipientUserId = user.Id, RecipientEmail = user.Email!, TemplateCode = template, Subject = subject,
            ProtectedToken = emailQueue!.Protect(token), IdempotencyKey = Guid.NewGuid().ToString("N"),
            ProviderName = "SMTP", EnvironmentMode = emailQueue!.EnvironmentMode, CreatedAtUtc = Now
        });
    }
}
