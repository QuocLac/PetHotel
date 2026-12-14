using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Auth;

public sealed partial class SqlAccountAccess
{
    private const string Google = "Google";

    private static bool ValidGoogleSubject(string subject) =>
        subject.Length is >= 1 and <= 255 && subject.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public async Task<SessionUser?> LoginGoogle(string subject, string ip, CancellationToken ct, string? verifiedEmail = null)
    {
        if (!ValidGoogleSubject(subject)) return null;
        var linked = await manager.FindByLoginAsync(Google, subject);
        if (linked is null) return null;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!(await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct)).IsAcquired)
            throw new AuthUnavailableException();
        var user = await ActiveCustomer(linked.Id, ct);
        if (user is null || !await db.Set<IdentityUserLogin<Guid>>().AnyAsync(x => x.UserId == user.Id &&
            x.ProviderKey == subject && x.LoginProvider == Google, ct)) return null;

        // Only a linked subject and a provider-verified matching address can
        // confirm a legacy account. Never auto-link an account by email alone.
        var confirmsEmail = verifiedEmail is not null && Credentials.Email(verifiedEmail) == user.NormalizedEmail;
        if (RequireCustomerEmail && !user.EmailConfirmed && !confirmsEmail) return null;
        var now = Now;
        if (await Expected(user).ExecuteUpdateAsync(s => s.SetProperty(x => x.LastLoginAtUtc, now)
            .SetProperty(x => x.EmailConfirmed, user.EmailConfirmed || confirmsEmail), ct) != 1) return null;
        if (!user.EmailConfirmed && confirmsEmail) Audit(user.Id, "AUTH_EMAIL_CONFIRMED", ip);
        Audit(user.Id, "AUTH_GOOGLE_LOGIN", ip);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(user.Id, user.FullName, "CUSTOMER", user.SecurityStamp!);
    }

    public async Task<bool> GoogleSubjectExists(string subject, string email, CancellationToken ct)
    {
        var normalized = Credentials.Email(email);
        return normalized is null || !ValidGoogleSubject(subject) ||
            await db.Users.AnyAsync(x => x.NormalizedEmail == normalized, ct) ||
            await db.Set<IdentityUserLogin<Guid>>().AnyAsync(x => x.LoginProvider == Google && x.ProviderKey == subject, ct);
    }

    public async Task<(bool Linked, bool HasPassword)> GoogleConnection(Guid userId, CancellationToken ct)
    {
        var user = await ActiveCustomer(userId, ct);
        return user is null ? default : (await db.Set<IdentityUserLogin<Guid>>().AnyAsync(
            l => l.UserId == userId && l.LoginProvider == Google, ct), user.PasswordHash is not null);
    }

    public async Task<bool> ChangeGoogleConnection(Guid userId, string password, string? subject,
        string? assertedEmail, string ip, CancellationToken ct)
    {
        if (subject is not null && !ValidGoogleSubject(subject)) return false;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!(await locks.AcquireAsync(ApplicationLockResource.AdminInvariant, cancellationToken: ct)).IsAcquired)
            throw new AuthUnavailableException();
        var user = await ActiveCustomer(userId, ct);
        if (user?.PasswordHash is null || password.Length is < 1 or > 128 ||
            hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
            return false;

        var links = db.Set<IdentityUserLogin<Guid>>();
        var current = await links.SingleOrDefaultAsync(l => l.UserId == userId && l.LoginProvider == Google, ct);
        if (subject is null)
        {
            if (current is null) return true;
            links.Remove(current);
        }
        else
        {
            if (Credentials.Email(assertedEmail ?? "") != user.NormalizedEmail || current is not null ||
                await links.AnyAsync(l => l.LoginProvider == Google && l.ProviderKey == subject, ct)) return false;
            links.Add(new() { LoginProvider = Google, ProviderDisplayName = Google, ProviderKey = subject, UserId = userId });
        }

        var now = Now;
        var next = Guid.NewGuid().ToString("N");
        var nextStamp = subject is null ? Guid.NewGuid().ToString("N") : user.SecurityStamp;
        if (await Expected(user).ExecuteUpdateAsync(update => update.SetProperty(x => x.UpdatedAtUtc, now)
            .SetProperty(x => x.EmailConfirmed, user.EmailConfirmed || subject != null)
            .SetProperty(x => x.ConcurrencyStamp, next).SetProperty(x => x.SecurityStamp, nextStamp), ct) != 1) return false;
        if (subject is not null && !user.EmailConfirmed) Audit(userId, "AUTH_EMAIL_CONFIRMED", ip);
        Audit(userId, subject is null ? "AUTH_GOOGLE_UNLINK" : "AUTH_GOOGLE_LINK", ip);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return true;
        }
        catch (DbUpdateException dbError) when (dbError.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return false;
        }
    }

    private async Task<ApplicationUser?> ActiveCustomer(Guid id, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id &&
            x.AccountStatus == "ACTIVE" && x.SecurityStamp != null && (x.LockoutEnd == null || x.LockoutEnd <= now), ct);
        if (user is null || !await db.CustomerProfiles.AnyAsync(x => x.UserId == id, ct)) return null;
        var roles = await manager.GetRolesAsync(user);
        return roles.Count == 1 && string.Equals(roles[0], "CUSTOMER", StringComparison.OrdinalIgnoreCase) ? user : null;
    }
}
