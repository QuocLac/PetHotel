using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Admin;

namespace PetHotel.Tests.Integration.Admin;

public sealed class FrontendBrowserFactAttribute : FactAttribute
{
    public FrontendBrowserFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("ADM001_SQL_GO") != "human-signed" ||
            Environment.GetEnvironmentVariable("MYPET_FRONTEND_PIPE") is null)
            Skip = "Requires original ADM S1-S4 owned clone receipt and current-user frontend IPC.";
    }
}

[Collection("ADM001 owned SQL")]
public sealed class FrontendBrowserTests
{
    [FrontendBrowserFact]
    public async Task ServeActualFrontendOnGuardedCloneAndVerifyLongAuditFixtures()
    {
        await using var f = new AdminSqlFixture();
        f.Host.UseKestrel(0);
        f.Host.StartServer();
        f.Host.Native = true;
        await f.Initialize();
        var staff = f.Input();
        var created = await f.Service.Create(f.ActorA, staff);
        Assert.Equal(303, created.Status);
        var customer = f.Input();
        await using (var scope = f.Host.Services.CreateAsyncScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<IAccountAccess>().Register(
                new(customer.Email!, "ADM001 browser customer", null, f.Password, true, "v1.0", false, null), "::1", default));
        }
        // Existing command pipeline only: no fabricated audit inserts or source DB writes.
        // Distinct actor + entity filters isolate these 105 legitimate synthetic fixture events.
        var longReason = "ADM001 giao diện: giữ nguyên dấu tiếng Việt <script>không thực thi</script> " + new string('Ỹ', 500);
        longReason = longReason[..500];
        for (var i = 0; i < 105; i++)
        {
            var fixtureActor = i == 104 ? f.ActorA with { Correlation = "" } : f.ActorA;
            var result = await f.Service.Mutate(fixtureActor, new(created.TargetId!.Value, "UpdateStaffProfile",
                i % 2 == 0 ? longReason : longReason[..200], JobTitle: "ADM001 visual fixture " + i));
            Assert.Equal(303, result.Status);
        }
        var events = await f.Service.Audits(f.ActorA, new(ActorUserId: f.A, ActionCode: "ADM_STAFF_PROFILE_UPDATED", PageSize: 100));
        Assert.Equal(105, events.Total);
        Assert.Equal(100, events.Items.Count);
        Assert.Contains(events.Items, x => x.Reason == longReason);
        Assert.Contains(events.Items, x => x.Reason == longReason[..200]);
        await using var pipe = new NamedPipeServerStream(Environment.GetEnvironmentVariable("MYPET_FRONTEND_PIPE")!,
            PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMinutes(3));
        using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        using var reader = new StreamReader(pipe, leaveOpen: true);
        var currentStaff = await f.Service.Detail(f.ActorA, created.TargetId!.Value);
        await writer.WriteLineAsync(JsonSerializer.Serialize(new {
            url = f.Host.ClientOptions.BaseAddress.ToString(), actor = f.A,
            staffId = created.TargetId, staffCode = currentStaff!.StaffCode,
            reason = longReason, filter = "ActionCode=ADM_STAFF_PROFILE_UPDATED&ActorUserId=" + f.A,
            accounts = new[] {
                new { Role = "ADMIN", Email = f.EmailA, Password = f.Password },
                new { Role = "STAFF", Email = staff.Email!, Password = f.Password },
                new { Role = "CUSTOMER", Email = customer.Email!, Password = f.Password }
            }
        }));
        using var response = JsonDocument.Parse(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(20)) ?? "{}");
        Assert.Equal("done", response.RootElement.GetProperty("Status").GetString());
        var finalEvents = await f.Service.Audits(f.ActorA, new(ActorUserId: f.A, ActionCode: "ADM_STAFF_PROFILE_UPDATED", PageSize: 100));
        Assert.True(finalEvents.Total >= 105);
        Assert.Contains(finalEvents.Items, x => x.Reason == longReason);
        Assert.Contains(finalEvents.Items, x => x.Reason == longReason[..200]);
        Assert.Equal(3, Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetRoles WHERE IsSystemRole=1")));
        var target = await f.Service.Detail(f.ActorA, created.TargetId.Value);
        Assert.Equal("STAFF", target!.Role);
        Assert.Equal("ACTIVE", target.Status);
    }
}

public sealed class HomepageParityFactAttribute : FactAttribute
{
    public HomepageParityFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("ADM001_SQL_GO") != "human-signed" ||
            Environment.GetEnvironmentVariable("MYPET_HOMEPAGE_PIPE") is null)
            Skip = "Requires original guarded ADM clone and private homepage parity IPC.";
    }
}

[Collection("ADM001 owned SQL")]
public sealed class HomepageParityBrowserTests
{
    [HomepageParityFact]
    public async Task ServeRealHomepageAndAdminForComputedStyleAndMotionParity()
    {
        await using var f = new AdminSqlFixture();
        f.Host.UseKestrel(0); f.Host.StartServer(); f.Host.Native = true;
        await f.Initialize();
        await using var pipe = new NamedPipeServerStream(Environment.GetEnvironmentVariable("MYPET_HOMEPAGE_PIPE")!,
            PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMinutes(3));
        using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        using var reader = new StreamReader(pipe, leaveOpen: true);
        await writer.WriteLineAsync(JsonSerializer.Serialize(new {
            url = f.Host.ClientOptions.BaseAddress.ToString(),
            account = new { Email = f.EmailA, Password = f.Password },
            clone = f.Guard.Clone, cloneGuid = f.Guard.Guid
        }));
        using var response = JsonDocument.Parse(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(15)) ?? "{}");
        Assert.Equal("done", response.RootElement.GetProperty("Status").GetString());
        Assert.True(await f.Service.IsAdmin(f.ActorA));
        Assert.Equal(3, Convert.ToInt32(await f.Sql("SELECT COUNT(*) FROM dbo.AspNetRoles WHERE IsSystemRole=1")));
    }
}
