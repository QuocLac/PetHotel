using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Infrastructure.Persistence.Auth;

public sealed class DummyPassword(IPasswordHasher<ApplicationUser> hasher)
{
    public ApplicationUser User { get; } = new();
    public string Hash { get; } = hasher.HashPassword(new(), Guid.NewGuid().ToString("N"));
}

public sealed partial class SqlAccountAccess(AppDbContext db, IApplicationLockManager locks,
    IPasswordHasher<ApplicationUser> hasher, DummyPassword dummy, UserManager<ApplicationUser> manager,
    AuthFingerprint fingerprint, IEmailSenderPort delivery, TimeProvider clock, IAuthEmailQueue? emailQueue = null,
    EmailVerificationPolicy? verification = null) : IAccountAccess
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private bool RequireCustomerEmail => verification?.Required == true || emailQueue?.Enabled == true;
    private IQueryable<Guid> CustomerUserIds => from ur in db.UserRoles
        join role in db.Roles on ur.RoleId equals role.Id
        where role.NormalizedName == "CUSTOMER" select ur.UserId;
    private const string Privacy = "PRIVACY_POLICY", Marketing = "MARKETING_CONSENT_TERMS";

    private IQueryable<PolicyFaqEntry> PolicyRows(bool hold) =>
        (hold ? db.Set<PolicyFaqEntry>().FromSqlRaw("SELECT * FROM dbo.PolicyFaqEntry WITH (HOLDLOCK)") : db.Set<PolicyFaqEntry>())
        .AsNoTracking().Where(x => (x.EntryCode == Privacy || x.EntryCode == Marketing) && x.IsPublished && x.IsCurrentVersion)
        .OrderBy(x => x.EntryCode);
    public Task<List<PolicyText>> Policies(CancellationToken ct) => PolicyRows(false)
        .Select(x => new PolicyText(x.EntryCode, x.VersionTag, x.TitleOrQuestion, x.ApprovedBodyOrAnswer)).ToListAsync(ct);

    private void Audit(Guid id, string action, string ip)
    {
        db.Add(new AuditLog
        {
            ActorUserId = id,
            ActorType = "USER",
            EntityType = "ApplicationUser",
            EntityId = id.ToString("D"),
            ActionCode = action,
            Summary = action,
            OccurredAtUtc = Now,
            IpAddressHash = fingerprint.Hash(ip),
            IpHashKeyVersion = fingerprint.Version
        });
    }

    public Task<string?> Register(Registration input, string ip, CancellationToken ct) =>
        RegisterCore(input, ip, ct, googleSubject: null);

    public Task<string?> RegisterGoogle(Registration input, string googleSubject, string ip, CancellationToken ct) =>
        ValidGoogleSubject(googleSubject) ? RegisterCore(input, ip, ct, googleSubject)
            : Task.FromResult<string?>("Danh tính Google chưa thể xác minh.");

    private async Task<string?> RegisterCore(Registration input, string ip, CancellationToken ct, string? googleSubject)
    {
        var canonical = Credentials.Email(input.Email);
        if (canonical is null || input.FullName.Trim().Length is < 1 or > 150 || input.Phone?.Trim().Length > 20
            || googleSubject is null && !Credentials.Strong(input.Password) || !input.Privacy) return "Thông tin đăng ký chưa hợp lệ.";
        if (googleSubject is null && RequireCustomerEmail && emailQueue?.Enabled != true)
            return "Chưa thể gửi email xác thực. Vui lòng thử lại sau.";
        var email = input.Email.Trim();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            NormalizedEmail = canonical,
            UserName = email,
            NormalizedUserName = canonical,
            FullName = input.FullName.Trim(),
            PhoneNumber = input.Phone?.Trim(),
            AccountStatus = "ACTIVE",
            LockoutEnabled = true,
            CreatedAtUtc = Now,
            UpdatedAtUtc = Now,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N")
        };
        if (googleSubject is null) user.PasswordHash = hasher.HashPassword(user, input.Password);
        else user.EmailConfirmed = true;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        if (!(await locks.AcquireAsync(ApplicationLockResource.ForUserConsent(user.Id), cancellationToken: ct)).IsAcquired)
            throw new AuthUnavailableException();
        // Acquire the policy key ranges in the same order for overlapping registrations.
        var policies = new List<PolicyFaqEntry>(2);
        foreach (var code in new[] { Marketing, Privacy })
        {
            var policy = await PolicyRows(true).SingleOrDefaultAsync(p => p.EntryCode == code, ct);
            if (policy != null) policies.Add(policy);
        }
        if (!policies.Any(p => p.EntryCode == Privacy && p.VersionTag == input.PrivacyVersion)
            || (input.Marketing && !policies.Any(p => p.EntryCode == Marketing && p.VersionTag == input.MarketingVersion)))
            return "Chính sách đã thay đổi. Vui lòng đọc và xác nhận lại.";
        var role = await db.Roles.Where(x => x.NormalizedName == "CUSTOMER").Select(x => x.Id).SingleAsync(ct);
        db.Users.Add(user);
        if (googleSubject is not null)
        {
            db.Set<IdentityUserLogin<Guid>>().Add(new()
            {
                UserId = user.Id, LoginProvider = Google, ProviderKey = googleSubject, ProviderDisplayName = Google
            });
        }
        db.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role });
        db.Add(new CustomerProfile { UserId = user.Id, CreatedAtUtc = Now, UpdatedAtUtc = Now });
        void Consent(string type, string code, string version) => db.Add(new UserConsentRecord
        {
            UserId = user.Id,
            ConsentType = type,
            PolicyEntryCode = code,
            PolicyVersion = version,
            IsGranted = true,
            SourceChannel = "REGISTRATION_FORM",
            ActionAtUtc = Now,
            IpAddressHash = fingerprint.Hash(ip),
            IpHashKeyVersion = fingerprint.Version
        });
        Consent(Privacy, Privacy, input.PrivacyVersion);
        if (input.Marketing) Consent("MARKETING_COMMUNICATION", Marketing, input.MarketingVersion!);
        Audit(user.Id, "AUTH_CUSTOMER_REGISTERED", ip);
        if (googleSubject is null && emailQueue?.Enabled == true)
            QueueAccountMail(user, "AUTH_CONFIRM_EMAIL", "Xác thực email MyPet",
                await manager.GenerateEmailConfirmationTokenAsync(user));
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { return "Không thể đăng ký bằng địa chỉ email này."; }
        return null;
    }

    private Task<ApplicationUser?> Locked(string canonical, CancellationToken ct) => db.Users
        .FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH (UPDLOCK) WHERE NormalizedEmail={canonical}")
        .AsNoTracking().SingleOrDefaultAsync(ct);
    private IQueryable<ApplicationUser> Expected(ApplicationUser u) => db.Users.Where(x => x.Id == u.Id &&
        x.ConcurrencyStamp == u.ConcurrencyStamp && x.SecurityStamp == u.SecurityStamp && x.AccountStatus == u.AccountStatus);

    public async Task<SessionUser?> Login(string email, string password, string ip, CancellationToken ct)
        => (await LoginWithStatus(email, password, ip, ct)).User;

    public async Task<AccountLoginResult> LoginWithStatus(string email, string password, string ip, CancellationToken ct)
    {
        var normalized = Credentials.Email(email);
        if (normalized is null || password.Length is 0 or > 128) return new(null);
        for (int attempt = 0; attempt < 4; attempt++)
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            try
            {
                var u = await Locked(normalized, ct);
                if (u is null || u.LockoutEnd > clock.GetUtcNow() || u.PasswordHash is null)
                { hasher.VerifyHashedPassword(dummy.User, dummy.Hash, password); return new(null); }
                var correct = hasher.VerifyHashedPassword(u, u.PasswordHash, password) != PasswordVerificationResult.Failed;
                var now = Now;
                var next = Guid.NewGuid().ToString("N");
                SessionUser? session = null;
                var needsVerification = false;
                int rows = 1;
                if (!correct)
                {
                    int fails = u.AccessFailedCount + 1;
                    DateTimeOffset? until = fails >= 5 ? clock.GetUtcNow().AddMinutes(15) : null;
                    rows = await Expected(u).ExecuteUpdateAsync(set => set.SetProperty(x => x.AccessFailedCount, fails >= 5 ? 0 : fails)
                        .SetProperty(x => x.LockoutEnd, until).SetProperty(x => x.ConcurrencyStamp, next).SetProperty(x => x.UpdatedAtUtc, now), ct);
                    if (fails >= 5) Audit(u.Id, "AUTH_LOGIN_LOCKED_OUT", ip);
                }
                else if (u.AccountStatus != "ACTIVE") Audit(u.Id, "AUTH_LOGIN_BLOCKED_STATUS", ip);
                else
                {
                    var role = await (from ur in db.UserRoles
                                      join r in db.Roles on ur.RoleId equals r.Id
                                      where ur.UserId == u.Id
                                      select r.Name).SingleAsync(ct);
                    needsVerification = RequireCustomerEmail && role == "CUSTOMER" && !u.EmailConfirmed;
                    if (needsVerification)
                    {
                        Audit(u.Id, "AUTH_LOGIN_EMAIL_UNCONFIRMED", ip);
                    }
                    else
                    {
                        rows = await Expected(u).ExecuteUpdateAsync(set => set.SetProperty(x => x.AccessFailedCount, 0)
                            .SetProperty(x => x.LockoutEnd, (DateTimeOffset?)null).SetProperty(x => x.LastLoginAtUtc, now)
                            .SetProperty(x => x.UpdatedAtUtc, now).SetProperty(x => x.ConcurrencyStamp, next), ct);
                        session = new(u.Id, u.FullName, role!, u.SecurityStamp!);
                        Audit(u.Id, "AUTH_LOGIN_SUCCESS", ip);
                    }
                }
                if (rows != 1) { db.ChangeTracker.Clear(); continue; }
                await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return new(session, needsVerification);
            }
            catch (SqlException ex) when (ex.Number == 1205 && attempt < 3) { db.ChangeTracker.Clear(); }
        }
        throw new AuthUnavailableException();
    }
    public async Task<bool> Current(Guid id, string stamp, CancellationToken ct)
    {
        var users = db.Users.AsNoTracking().Where(x => x.Id == id && x.AccountStatus == "ACTIVE");
        if (RequireCustomerEmail)
        {
            var customerIds = CustomerUserIds;
            users = users.Where(x => x.EmailConfirmed || !customerIds.Contains(x.Id));
        }
        var fresh = await users.Select(x => x.SecurityStamp).SingleOrDefaultAsync(ct);
        return fresh is not null && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(stamp), System.Text.Encoding.UTF8.GetBytes(fresh));
    }

    public async Task Forgot(string email, string ip, CancellationToken ct)
    {
        var key = Credentials.Email(email);
        if (key is null) return;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var u = await Locked(key, ct);
        if (u is null || u.AccountStatus != "ACTIVE") return;
        var token = await manager.GeneratePasswordResetTokenAsync(u);
        if (emailQueue?.Enabled == true)
        {
            if (await HasRecentAccountMail(u.Id, "AUTH_PASSWORD_RESET", ct)) return;
            QueueAccountMail(u, "AUTH_PASSWORD_RESET", "Đặt lại mật khẩu MyPet", token);
        }
        else
        db.Add(new EmailDispatchLog
        {
            RecipientUserId = u.Id,
            RecipientEmail = u.Email!,
            TemplateCode = "AUTH_PASSWORD_RESET",
            Subject = "Đặt lại mật khẩu",
            ProviderName = "FALLBACK_LOG_ONLY",
            DeliveryStatus = "FALLBACK_LOG_ONLY",
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            CreatedAtUtc = Now
        });
        Audit(u.Id, "AUTH_PASSWORD_RESET_REQUESTED", ip);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        if (emailQueue?.Enabled != true) delivery.Capture(u.Id, u.Email!, token);
    }

    public async Task<bool> Reset(string email, string token, string password, string ip, CancellationToken ct)
    {
        var key = Credentials.Email(email);
        if (key is null || !Credentials.Strong(password) || token.Length is 0 or > 4096) return false;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var u = await Locked(key, ct);
        if (u is null || u.AccountStatus != "ACTIVE" || !await manager.VerifyUserTokenAsync(u, manager.Options.Tokens.PasswordResetTokenProvider, "ResetPassword", token)) return false;
        var hash = hasher.HashPassword(u, password);
        var stamp = Guid.NewGuid().ToString("N"); var next = Guid.NewGuid().ToString("N"); var now = Now;
        if (await Expected(u).ExecuteUpdateAsync(set => set.SetProperty(x => x.PasswordHash, hash)
            .SetProperty(x => x.SecurityStamp, stamp).SetProperty(x => x.ConcurrencyStamp, next).SetProperty(x => x.UpdatedAtUtc, now)
            .SetProperty(x => x.AccessFailedCount, 0).SetProperty(x => x.LockoutEnd, (DateTimeOffset?)null), ct) != 1) throw new AuthUnavailableException();
        Audit(u.Id, "AUTH_PASSWORD_RESET_COMPLETED", ip);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return true;
    }
    public async Task Logout(Guid id, string ip, CancellationToken ct)
    { Audit(id, "AUTH_LOGOUT", ip); await db.SaveChangesAsync(ct); }
}
public sealed class AuthUnavailableException : Exception { }
