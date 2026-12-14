using System.IO.Pipes;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Tests.Integration.Profiles;

namespace PetHotel.Tests.Integration.Admin;

public sealed class CssPreviewFactAttribute : FactAttribute
{
    public CssPreviewFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("PETHOTEL_CSS_PREVIEW") != "enabled")
            Skip = "Explicit loopback component-only CSS preview; not SQL or authentication acceptance.";
    }
}

[Collection("Avatar owned SQL")]
public sealed class CssBrowserTests
{
    [ProfileBrowserFact]
    public async Task RealSqlStaffCodeCorrectionRetainsStylesValidationAndRoleBoundary()
    {
        await using var f = new AvatarFixture(ProfileSqlEnvelope.Load());
        f.Host.UseKestrel(0); f.Host.StartServer(); await f.Initialize();
        var target = f.Accounts.Single(a => a.Role == "STAFF");
        var adminId = f.Accounts.Single(a => a.Role == "ADMIN").Id;
        await using var scope = f.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PetHotel.Infrastructure.Persistence.AppDbContext>();
        var before = await db.StaffProfiles.Where(s => s.UserId == target.Id).Select(s => s.StaffCode).SingleAsync();
        await using var pipe = new NamedPipeServerStream("pethotel-correction-browser", PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMinutes(2));
        using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        using var reader = new StreamReader(pipe, leaveOpen: true);
        await writer.WriteLineAsync(JsonSerializer.Serialize(new { url = f.Host.ClientOptions.BaseAddress.ToString(), target = target.Id, accounts = f.Accounts.Select(a => new { a.Email, a.Password, a.Role }) }));
        Assert.Equal("done", await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(5)));
        Assert.Equal(before, await db.StaffProfiles.Where(s => s.UserId == target.Id).Select(s => s.StaffCode).SingleAsync());
        Assert.False(await db.AuditLogs.AnyAsync(a => a.ActionCode == "ADM_STAFF_CODE_CORRECTED" && a.ActorUserId == adminId));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    // The same native Razor/runtime and fixed component doubles run before and after extraction.
    // No fixture login is represented as a real Identity account or SQL result.
    [CssPreviewFact]
    public async Task DeterministicAreaAndProfilePreviewForVisualParity()
    {
        var roles = new[] { "ADMIN", "STAFF", "CUSTOMER" };
        var hosts = new List<AuthHost>();
        try
        {
            var endpoints = new Dictionary<string, string>();
            foreach (var role in roles)
            {
                var service = new CssAdminRead();
                var host = new AuthHost(s =>
                {
                    s.Replace(ServiceDescriptor.Singleton<IAdminService>(service));
                    s.Replace(ServiceDescriptor.Singleton<IStaffCodeCorrectionService>(new CssCorrectionRead()));
                    s.Replace(ServiceDescriptor.Singleton<IPersonalProfileService>(new PersonalProfileStub { MissingEmployment = role == "ADMIN" }));
                    s.Replace(ServiceDescriptor.Singleton<IAvatarService>(new AvatarStub()));
                });
                hosts.Add(host);
                host.Accounts.User = host.Accounts.User with
                {
                    Id = Guid.Parse("889c58d7-bbba-4000-8000-000000000001"),
                    Role = role, Name = "Nguyễn Ánh", Stamp = "css-preview-fixed-stamp"
                };
                host.UseKestrel(0);
                host.StartServer();
                endpoints.Add(role, host.ClientOptions.BaseAddress.AbsoluteUri);
            }
            await using var pipe = new NamedPipeServerStream("pethotel-css-preview", PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMinutes(2));
            using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, leaveOpen: true);
            await writer.WriteLineAsync(JsonSerializer.Serialize(endpoints));
            Assert.Equal("done", await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(20)));
        }
        finally
        {
            foreach (var host in hosts) await host.DisposeAsync();
        }
    }

    private sealed class CssAdminRead : IAdminService
    {
        private static readonly Guid Id = Guid.Parse("889c58d7-bbba-4000-8000-000000000002");
        private static readonly Guid StaffId = Guid.Parse("889c58d7-bbba-4000-8000-000000000003");
        private static readonly DateTime Time = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
        private static AdminUser Row => new(Id, "Nguyễn Ánh — Nhân viên chăm sóc thú cưng", "preview@example.invalid", "0901234567", "STAFF", "ACTIVE", Time, null, null, 0, null, StaffId, "NV-CSS-001", "Chăm sóc thú cưng", true, null, Guid.Parse("889c58d7-bbba-4000-8000-000000000004"), false, "css-preview-version");
        public Task<bool> IsAdmin(AdminActor a, CancellationToken ct = default) => Task.FromResult(true);
        public Task<PageData<AdminUser>> Users(AdminActor a, UserSearch s, CancellationToken ct = default) => Task.FromResult(new PageData<AdminUser>(s.Q == "empty" ? [] : [Row], s.Q == "empty" ? 0 : 1, s.Page, s.PageSize));
        public Task<AdminUser?> Detail(AdminActor a, Guid id, CancellationToken ct = default) => Task.FromResult<AdminUser?>(id == Id ? Row : null);
        public Task<PageData<AdminAudit>> Audits(AdminActor a, AuditSearch s, CancellationToken ct = default) => Task.FromResult(new PageData<AdminAudit>([new(1, Time, Id, "ADMIN", "ADM_TEST", "ApplicationUser", Id.ToString(), "Nội dung kiểm thử giao diện có dấu tiếng Việt và chuỗi dài " + new string('Ỹ', 200), "Lý do kiểm thử giao diện", null)], 1, 1, 25));
        public Task<AdminResult> Create(AdminActor a, StaffCreation i, CancellationToken ct = default) => Task.FromResult(new AdminResult(422, "Thông tin chưa hợp lệ."));
        public Task<AdminResult> Mutate(AdminActor a, AdminMutation i, CancellationToken ct = default) => Task.FromResult(new AdminResult(409, "Hồ sơ đã thay đổi. Hãy tải lại."));
    }
}
