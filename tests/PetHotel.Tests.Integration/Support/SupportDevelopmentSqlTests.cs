using System.Text.Json;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Infrastructure.Persistence.Support;
using PetHotel.Infrastructure.Persistence.Workspaces;

namespace PetHotel.Tests.Integration.Support;

[Collection("G02 Development SQL")]
public sealed class SupportDevelopmentSqlTests
{
    [SupportDevelopmentFact]
    public async Task LiveChatCreatesTicketAndFirstMessageAtomicallyWithoutCallbackFields()
    {
        await using var f = new SupportDevelopmentFixture(); await f.Initialize();
        var intent = await f.Form(f.Customer, "CREATE_CHAT");
        f.Track(intent.Intent);
        const string body = "Xin nhân viên kiểm tra trạng thái đơn của tôi.";
        Assert.Equal(422, (await f.Service.CreateLive(f.Customer, body, false, intent.Intent)).Status);
        Assert.Equal(400, (await f.Service.CreateLive(f.Other, body, true, intent.Intent)).Status);
        var results = await Task.WhenAll(f.Service.CreateLive(f.Customer, body, true, intent.Intent),
            f.Service.CreateLive(f.Customer, body, true, intent.Intent));
        Assert.All(results, x => Assert.Equal(303, x.Status));
        var id = results[0].Value!.Id;
        Assert.Equal(id, results[1].Value!.Id);
        Assert.Equal(409, (await f.Service.CreateLive(f.Customer, "Nội dung khác", true, intent.Intent)).Status);
        await using var db = f.Db();
        var row = await db.SupportRequests.SingleAsync(x => x.Id == id);
        Assert.Equal(f.CustomerId, row.CustomerId); Assert.Equal("", row.ContactPhone);
        Assert.Equal("LIVE_CHAT", row.PreferredChannel); Assert.Equal("CHATBOT_ESCALATION", row.SourceContext);
        Assert.Equal(body, (await db.SupportMessages.SingleAsync(x => x.SupportRequestId == id)).Body);
        Assert.Equal(404, (await f.Service.Detail(f.Other, id)).Status);
    }

    [SupportNativeFact]
    public async Task NativePlaywrightProvesPublicCustomerAdminStaffFlowAgainstRuntimeSql()
    {
        await using var f = new SupportDevelopmentFixture(); await f.Initialize();
        var questions = new[] { "Hai bé mèo cùng nhà cần chuẩn bị những gì khi ở chung?", "Tôi muốn tìm phòng phù hợp cho chó lớn.", "Tôi cần tìm hiểu giờ nhận và trả bé.", "Chi phí lưu trú và giá ở cùng được tính thế nào?", "Bé cần một không gian yên tĩnh, khách sạn có lựa chọn nào?", "Tôi muốn trao đổi về đồ dùng cần mang theo cho bé.", "Xin hướng dẫn cách chuẩn bị trước lần lưu trú đầu tiên." };
        for (var i = 0; i < 21; i++) await f.Create(topic: questions[i % questions.Length]);
        Assert.Equal(20, (await f.Service.List(f.Customer, new())).Value!.Rows.Count);
        Assert.Single((await f.Service.List(f.Customer, new(Page: 2))).Value!.Rows);
        Assert.Empty((await f.Service.List(f.Other, new())).Value!.Rows);
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = f.Root, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in new[] { "run", "--no-build", "--no-launch-profile", "--project", "src/PetHotel.Web/PetHotel.Web.csproj", "--urls", "http://127.0.0.1:5292" }) start.ArgumentList.Add(arg);
        start.Environment["ConnectionStrings__PetHotelDb"] = f.Runtime; start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development"; start.Environment["Http__RedirectToHttps"] = "false";
        using var host = Process.Start(start) ?? throw new IOException("Native host failed to start.");
        var hostOut = host.StandardOutput.ReadToEndAsync(); var hostError = host.StandardError.ReadToEndAsync();
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) }; var ready = false;
            for (var i = 0; i < 40; i++)
            {
                if (host.HasExited) break;
                try { ready = (await http.GetAsync("http://127.0.0.1:5292/health/ready")).IsSuccessStatusCode; } catch (HttpRequestException) { } catch (TaskCanceledException) { }
                if (ready) break; await Task.Delay(250);
            }
            Assert.True(ready, "Task-owned native SQL host readiness");
            var node = new ProcessStartInfo("node") { WorkingDirectory = f.Root, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in new[] { "tests/e2e/node_modules/@playwright/test/cli.js", "test", "--config", "tests/e2e/playwright.config.ts" }) node.ArgumentList.Add(arg);
            node.Environment["G02_FIXTURE_PRIVATE"] = Path.Combine(f.Root, ".git/g02-execution/fixture-private.json"); node.Environment["G02_BASE_URL"] = "http://127.0.0.1:5292";
            using var browser = Process.Start(node) ?? throw new IOException("Playwright Test failed to start."); var output = browser.StandardOutput.ReadToEndAsync(); var error = browser.StandardError.ReadToEndAsync();
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(6));
            try { await browser.WaitForExitAsync(limit.Token); } catch (OperationCanceledException) { browser.Kill(true); throw; }
            await File.WriteAllTextAsync(Path.Combine(f.Root, ".git/g02-execution/playwright-native.log"), await output + "\n" + await error);
            Assert.Equal(0, browser.ExitCode);
            await using var db = f.Db(); var guestEmail = f.GuestEmail;
            var rows = await db.SupportRequests.Where(x => x.CreatedAtUtc >= f.Began && (x.CustomerId == f.CustomerId || x.ContactEmail == guestEmail)).ToArrayAsync(); Assert.Equal(24, rows.Length);
            Assert.Single(rows, x => x.CustomerId == f.CustomerId && x.Status == "CLOSED");
            Assert.Single(rows, x => x.CustomerId is null && x.Status == "CLOSED" && x.StaffResolutionNote != null);
            Assert.True(await db.InAppNotifications.AnyAsync(x => x.RecipientUserId == f.Staff.UserId && rows.Select(r => r.Id.ToString("D")).Contains(x.TargetEntityId!)));
            await f.Receipt("native-browser-verified");
        }
        finally
        {
            // Capture every owned browser write even when an assertion failed; retire via the same lifecycle.
            await using (var db = f.Db())
            {
                var guestEmail = f.GuestEmail;
                foreach (var row in await db.SupportRequests.Where(x => x.CreatedAtUtc >= f.Began && (x.CustomerId == f.CustomerId || x.ContactEmail == guestEmail)).ToArrayAsync())
                { Assert.True(SupportRules.IsG02(row)); if (!f.Tickets.Contains(row.Id)) f.Tickets.Add(row.Id); }
            }
            Assert.True(f.Tickets.Count <= 24);
            if (!host.HasExited) host.Kill(true); await host.WaitForExitAsync();
            await File.WriteAllTextAsync(Path.Combine(f.Root, ".git/g02-execution/native-browser-host.log"), await hostOut + "\n" + await hostError);
        }
    }
    [SupportDevelopmentFact]
    public async Task RuntimeSqlProvesOwnershipReplayConcurrencyAtomicityAndLegacyIsolation()
    {
        await using var f = new SupportDevelopmentFixture(); await f.Initialize();
        f.Clock.Frozen = DateTimeOffset.UtcNow; // ABA must fail even when every business timestamp is identical.
        await using (var db = f.Db())
        {
            foreach (var sql in new[] { "SELECT HAS_PERMS_BY_NAME(N'dbo.SupportRequest',N'OBJECT',N'INSERT') AS [Value]", "SELECT HAS_PERMS_BY_NAME(N'dbo.SupportRequest',N'OBJECT',N'UPDATE') AS [Value]", "SELECT HAS_PERMS_BY_NAME(N'dbo.InAppNotification',N'OBJECT',N'INSERT') AS [Value]" }) Assert.Equal(1, await db.Database.SqlQueryRaw<int>(sql).SingleAsync());
            foreach (var sql in new[] { "SELECT HAS_PERMS_BY_NAME(N'dbo.SupportRequest',N'OBJECT',N'DELETE') AS [Value]", "SELECT HAS_PERMS_BY_NAME(N'dbo.InAppNotification',N'OBJECT',N'UPDATE') AS [Value]", "SELECT HAS_PERMS_BY_NAME(N'dbo.PolicyFaqEntry',N'OBJECT',N'UPDATE') AS [Value]", "SELECT HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'ALTER') AS [Value]" }) Assert.Equal(0, await db.Database.SqlQueryRaw<int>(sql).SingleAsync());
        }
        var guest = new SupportActor(null, "ANONYMOUS", "", f.RunTag + "browser");
        var guestTicket = await f.Create(guest); var customerTicket = await f.Create();
        Assert.Equal(404, (await f.Service.Detail(f.Other, customerTicket.Id)).Status); Assert.Equal(403, (await f.Service.Detail(guest, guestTicket.Id)).Status);
        await using (var db = f.Db())
        {
            var row = await db.SupportRequests.SingleAsync(x => x.Id == customerTicket.Id); Assert.Equal(f.CustomerId, row.CustomerId); Assert.Null(row.RelatedBookingId); Assert.Null(row.AssignedStaffUserId); Assert.Equal("CONTACT_PAGE", row.SourceContext);
            Assert.Null((await db.SupportRequests.SingleAsync(x => x.Id == guestTicket.Id)).CustomerId);
        }
        var form = await f.Form(f.Customer); f.Track(form.Intent);
        var replay = await Task.WhenAll(f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), form.Intent), f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), form.Intent));
        Assert.All(replay, x => Assert.Equal(303, x.Status)); Assert.Equal(replay[0].Value!.Id, replay[1].Value!.Id);
        Assert.Equal(409, (await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input("Nội dung đã thay đổi"), form.Intent)).Status);
        Assert.Equal(400, (await f.Service.Create(f.Other, SupportDevelopmentFixture.Input(), form.Intent)).Status);
        await using (var db = f.Db()) Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.EntityId == replay[0].Value!.Id.ToString("D") && x.ActionCode == "SUPPORT_CREATED"));
        var invalid = await f.Form(guest); f.Track(invalid.Intent);
        Assert.Equal(422, (await f.Service.Create(guest, SupportDevelopmentFixture.Input() with { PurposeAcknowledged = false }, invalid.Intent)).Status);
        Assert.Equal(422, (await f.Service.Create(guest, SupportDevelopmentFixture.Input() with { PreferredChannel = "ZALO" }, invalid.Intent)).Status);
        Assert.Equal(400, (await f.Service.Create(guest, SupportDevelopmentFixture.Input("MYPET_BOOKING_OPERATIONS: rejected"), invalid.Intent)).Status);
        var expired = JsonSerializer.Deserialize<SupportIntent>(invalid.Intent)! with { Expires = DateTimeOffset.UtcNow.AddMinutes(-1) };
        Assert.Equal(409, (await f.Service.Create(guest, SupportDevelopmentFixture.Input(), JsonSerializer.Serialize(expired))).Status);
        foreach (var point in new[] { "AfterFlush", "AfterAudit", "BeforeCommit" })
        {
            var failed = await f.Form(f.Customer); f.Track(failed.Intent); var id = JsonSerializer.Deserialize<SupportIntent>(failed.Intent)!.OperationId;
            f.Fault.Arm(point); Assert.Equal(503, (await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), failed.Intent)).Status);
            await using var db = f.Db(); Assert.False(await db.SupportRequests.AnyAsync(x => x.Id == id)); Assert.False(await db.AuditLogs.AnyAsync(x => x.EntityId == id.ToString("D")));
        }
        var cancelled = await f.Form(f.Customer); f.Track(cancelled.Intent); f.Fault.Arm("BeforeCommit", true);
        Assert.Equal(499, (await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), cancelled.Intent)).Status);
        var committed = await f.Form(f.Customer); f.Track(committed.Intent); f.Fault.Arm("AfterCommit");
        var recovered = await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), committed.Intent); Assert.Equal(303, recovered.Status); Assert.False(recovered.CommitUnknown);
        var unknown = await f.Form(f.Customer); f.Track(unknown.Intent); f.Fault.Arm("AfterCommit"); f.Fault.FailRecovery = true;
        var uncertain = await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), unknown.Intent); Assert.Equal(503, uncertain.Status); Assert.True(uncertain.CommitUnknown);
        var confirmed = await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), unknown.Intent); Assert.Equal(303, confirmed.Status);
        var anotherTicket = await f.Create();
        Assert.NotEqual(customerTicket.Code, anotherTicket.Code);
        Assert.Matches("^HLP-[0123456789ABCDEFGHJKMNPQRSTVWXYZ]{12}$", anotherTicket.Code);

        var a = await f.Form(f.Admin, "ASSIGN", customerTicket.Id); var b = await f.Form(f.Admin, "ASSIGN", customerTicket.Id);
        var assigned = await Task.WhenAll(f.Service.Change(f.Admin, customerTicket.Id, new("ASSIGN", f.Staff.UserId), a.Intent), f.Service.Change(f.Admin, customerTicket.Id, new("ASSIGN", f.OtherStaff.UserId), b.Intent));
        Assert.Single(assigned, x => x.Status == 303); Assert.Single(assigned, x => x.Status == 409);
        SupportActor current, other;
        await using (var db = f.Db()) { var row = await db.SupportRequests.SingleAsync(x => x.Id == customerTicket.Id); current = row.AssignedStaffUserId == f.Staff.UserId ? f.Staff : f.OtherStaff; other = current == f.Staff ? f.OtherStaff : f.Staff; Assert.Equal(1, await db.InAppNotifications.CountAsync(x => x.TargetEntityId == row.Id.ToString("D"))); }
        Assert.Equal(404, (await f.Service.Detail(other, customerTicket.Id)).Status);
        var stale = await f.Form(current, "START", customerTicket.Id);
        Assert.Equal(303, (await f.Change(f.Admin, customerTicket.Id, new("REASSIGN", other.UserId, "SUPPORT_SHIFT_CHANGED"))).Status);
        Assert.Equal(404, (await f.Service.Detail(current, customerTicket.Id)).Status);
        Assert.Equal(303, (await f.Change(f.Admin, customerTicket.Id, new("REASSIGN", current.UserId, "SUPPORT_SHIFT_CHANGED"))).Status);
        Assert.Equal(409, (await f.Service.Change(current, customerTicket.Id, new("START"), stale.Intent)).Status); // ABA: identical ticket snapshot, later audit revision.
        var validStart = await f.Form(current, "START", customerTicket.Id); await f.Duty(current, false);
        Assert.Equal(403, (await f.Service.Change(current, customerTicket.Id, new("START"), validStart.Intent)).Status); Assert.Equal(403, (await f.Service.List(current, new())).Status); await f.Duty(current, true);
        Assert.Equal(303, (await f.Service.Change(current, customerTicket.Id, new("START"), validStart.Intent)).Status);
        var resolve = await f.Form(current, "RESOLVE", customerTicket.Id); Assert.Equal(422, (await f.Service.Change(current, customerTicket.Id, new("RESOLVE", Note: "short"), resolve.Intent)).Status);
        var resolution = new SupportChange("RESOLVE", Note: "Đã trao đổi với khách về cách chuẩn bị kỳ nghỉ cho bé.");
        Assert.Equal(303, (await f.Service.Change(current, customerTicket.Id, resolution, resolve.Intent)).Status);
        Assert.Equal(303, (await f.Service.Change(current, customerTicket.Id, resolution, resolve.Intent)).Status);
        Assert.Equal(404, (await f.Service.Detail(current, customerTicket.Id)).Status); var customerRead = await f.Service.Detail(f.Customer, customerTicket.Id); Assert.Null(customerRead.Value!.InternalNote); var resolvedAt = customerRead.Value.ResolvedAt;
        await using (var db = f.Db())
        {
            var owner = f.Customer.UserId!.Value;
            var notices = new SqlStayNotifications(db, TimeProvider.System);
            var customerNotices = await notices.List(owner, "CUSTOMER", 1, true, default);
            var resolved = Assert.Single(customerNotices.Items, n => n.SupportRequestId == customerTicket.Id);
            Assert.DoesNotContain(resolution.Note!, resolved.Message);
            Assert.False(await notices.Read(f.Other.UserId!.Value, resolved.Id, default));
            Assert.True(await notices.Read(owner, resolved.Id, default));
        }
        Assert.Equal(303, (await f.Change(f.Admin, customerTicket.Id, new("CLOSE", ReasonCode: "SUPPORT_FOLLOWUP_COMPLETED"))).Status); var closed = await f.Service.Detail(f.Customer, customerTicket.Id); Assert.Equal(resolvedAt, closed.Value!.ResolvedAt); Assert.NotNull(closed.Value.ClosedAt);
        var notifyTicket = await f.Create(); var notifyForm = await f.Form(f.Admin, "ASSIGN", notifyTicket.Id); f.Fault.Arm("AfterNotification");
        Assert.Equal(503, (await f.Service.Change(f.Admin, notifyTicket.Id, new("ASSIGN", f.Staff.UserId), notifyForm.Intent)).Status);
        await using (var db = f.Db()) { Assert.Null((await db.SupportRequests.SingleAsync(x => x.Id == notifyTicket.Id)).AssignedStaffUserId); Assert.False(await db.InAppNotifications.AnyAsync(x => x.TargetEntityId == notifyTicket.Id.ToString("D"))); Assert.False(await db.AuditLogs.AnyAsync(x => x.EntityId == notifyTicket.Id.ToString("D") && x.ActionCode == "SUPPORT_ASSIGNED")); }
        Assert.Equal(303, (await f.Service.Change(f.Admin, notifyTicket.Id, new("ASSIGN", f.Staff.UserId), notifyForm.Intent)).Status);
        Assert.Equal(303, (await f.Service.Change(f.Admin, notifyTicket.Id, new("ASSIGN", f.Staff.UserId), notifyForm.Intent)).Status);
        await using (var db = f.Db()) Assert.Equal(1, await db.InAppNotifications.CountAsync(x => x.TargetEntityId == notifyTicket.Id.ToString("D")));
        Assert.Equal(403, (await f.Service.Form(f.Customer with { Stamp = "revoked" }, "CREATE", Guid.Empty)).Status);
        Assert.Equal(403, (await f.Service.Form(f.Customer with { Role = "ADMIN" }, "CREATE", Guid.Empty)).Status);
        Assert.Equal(303, (await f.Change(f.Customer, notifyTicket.Id, new("CANCEL"))).Status);

        var purposeForm = await f.Form(f.Customer); f.Track(purposeForm.Intent);
        await using (var db = f.Db(true)) { var rows = await db.PolicyFaqEntries.Where(x => x.EntryCode == f.PurposeCode).ToArrayAsync(); foreach (var row in rows) row.IsCurrentVersion = false; await db.SaveChangesAsync(); rows.Single(x => x.VersionTag == "v0.9").IsCurrentVersion = true; await db.SaveChangesAsync(); }
        Assert.Equal(409, (await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), purposeForm.Intent)).Status);
        var reader = f.Provider.GetRequiredService<IPublicInformationReader>(); Assert.Null(await reader.Policy(f.PurposeCode)); Assert.Null(await reader.Policy(f.PurposeCode, "v2.0")); Assert.Equal(3918, (await reader.Policy(f.PurposeCode + "_LONG"))!.Body.Length);
        await using (var db = f.Db(true)) { var rows = await db.PolicyFaqEntries.Where(x => x.EntryCode == f.PurposeCode).ToArrayAsync(); foreach (var row in rows) row.IsCurrentVersion = false; await db.SaveChangesAsync(); rows.Single(x => x.VersionTag == "v1.0").IsCurrentVersion = true; await db.SaveChangesAsync(); }
        Assert.NotNull(await reader.Policy(f.PurposeCode, "v0.9"));

        var linked = await f.Create(); Assert.Equal(303, (await f.Change(f.Admin, linked.Id, new("ASSIGN", f.Staff.UserId))).Status);
        var petActor = new PetActor(f.Staff.UserId!.Value, f.Staff.Stamp, "STAFF", f.RunTag, "Đối chiếu phạm vi hỗ trợ được giao.");
        var petSupport = f.Provider.GetRequiredService<IPetSupportService>(); Assert.Equal(404, (await petSupport.Lookup(petActor, f.PetCode, new("SUPPORT", linked.Id))).Status);
        await using (var db = f.Db()) { var work = await new SqlWorkspaceReader(db, TimeProvider.System).Read(new(f.Staff.UserId.Value, f.Staff.Stamp, "STAFF", f.RunTag)); Assert.DoesNotContain(work.Work, x => x.PetId == f.PetId); }
        var legacy = new SupportRequest { Id = Guid.NewGuid(), TicketCode = "LEG-" + f.RunTag, CustomerId = f.CustomerId, ContactName = "Nguyễn An", ContactPhone = "0900000000", PreferredChannel = "PHONE_CALL", SourceContext = "CONTACT_PAGE", TopicSummary = "Yêu cầu hỗ trợ hồ sơ thú cưng theo hợp đồng cũ.", Status = "OPEN", AssignedStaffUserId = f.Staff.UserId, CreatedAtUtc = DateTime.UtcNow };
        f.Tickets.Add(legacy.Id); await using (var db = f.Db(true)) { db.SupportRequests.Add(legacy); await db.SaveChangesAsync(); }
        Assert.Equal(404, (await f.Service.Detail(f.Admin, legacy.Id)).Status); Assert.Equal(200, (await petSupport.Lookup(petActor, f.PetCode, new("SUPPORT", legacy.Id))).Status);
        await using (var db = f.Db()) { var work = await new SqlWorkspaceReader(db, TimeProvider.System).Read(new(f.Staff.UserId.Value, f.Staff.Stamp, "STAFF", f.RunTag)); Assert.Contains(work.Work, x => x.PetId == f.PetId && x.WorkId == legacy.Id); }
        // Close only the owned legacy-shaped fixture; never a historical business ticket.
        await using (var db = f.Db(true)) { var row = await db.SupportRequests.SingleAsync(x => x.Id == legacy.Id); row.Status = "CLOSED"; row.ResolvedAtUtc = DateTime.UtcNow; await db.SaveChangesAsync(); }
        var ownerList = await f.Service.List(f.Customer, new()); Assert.All(ownerList.Value!.Rows, x => Assert.DoesNotContain(x.Id, new[] { guestTicket.Id, legacy.Id }));
        Assert.Equal(400, (await f.Service.List(f.Customer, new(Assignee: f.Staff.UserId))).Status);
        foreach (var pair in new[] { (Code: -1, Http: 503), (Code: -2, Http: 499), (Code: -3, Http: 503), (Code: -999, Http: 500) })
        {
            var locked = await f.Form(guest); f.Track(locked.Intent); f.Locks.Arm(pair.Code, pair.Code, pair.Code);
            Assert.Equal(pair.Http, (await f.Service.Create(guest, SupportDevelopmentFixture.Input(), locked.Intent)).Status);
            Assert.Equal(pair.Code == -3 ? 3 : 1, f.Locks.Contexts.Distinct().Count()); f.Locks.Arm();
        }
        var retry = await f.Form(guest); f.Track(retry.Intent); f.Locks.Arm(-3, -3);
        Assert.Equal(303, (await f.Service.Create(guest, SupportDevelopmentFixture.Input(), retry.Intent)).Status); Assert.Equal(3, f.Locks.Contexts.Distinct().Count()); f.Locks.Arm();
        var unassigned = await f.Create(); var assignIntent = await f.Form(f.Admin, "ASSIGN", unassigned.Id);
        foreach (var id in new[] { f.Admin.UserId, f.Customer.UserId }) Assert.Equal(422, (await f.Service.Change(f.Admin, unassigned.Id, new("ASSIGN", id), assignIntent.Intent)).Status);
        await f.Duty(f.Staff, false); Assert.Equal(422, (await f.Service.Change(f.Admin, unassigned.Id, new("ASSIGN", f.Staff.UserId), assignIntent.Intent)).Status); await f.Duty(f.Staff, true);
        await using (var db = f.Db(true)) { var user = await db.Users.SingleAsync(x => x.Id == f.Staff.UserId); user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(5); await db.SaveChangesAsync(); }
        Assert.Equal(422, (await f.Service.Change(f.Admin, unassigned.Id, new("ASSIGN", f.Staff.UserId), assignIntent.Intent)).Status);
        await using (var db = f.Db(true)) { var user = await db.Users.SingleAsync(x => x.Id == f.Staff.UserId); user.LockoutEnd = null; user.AccountStatus = "DEACTIVATED"; user.DeactivatedAtUtc = DateTime.UtcNow; await db.SaveChangesAsync(); }
        Assert.Equal(422, (await f.Service.Change(f.Admin, unassigned.Id, new("ASSIGN", f.Staff.UserId), assignIntent.Intent)).Status);
        await using (var db = f.Db(true)) { var user = await db.Users.SingleAsync(x => x.Id == f.Staff.UserId); user.AccountStatus = "ACTIVE"; user.DeactivatedAtUtc = null; await db.SaveChangesAsync(); }
        var race = await f.Create(); Assert.Equal(303, (await f.Change(f.Admin, race.Id, new("ASSIGN", f.Staff.UserId))).Status); Assert.Equal(303, (await f.Change(f.Staff, race.Id, new("START"))).Status);
        var cancelIntent = await f.Form(f.Customer, "CANCEL", race.Id); var resolveIntent = await f.Form(f.Staff, "RESOLVE", race.Id);
        var raceResults = await Task.WhenAll(f.Service.Change(f.Customer, race.Id, new("CANCEL"), cancelIntent.Intent), f.Service.Change(f.Staff, race.Id, new("RESOLVE", Note: "Đã giải đáp câu hỏi của khách qua điện thoại."), resolveIntent.Intent));
        Assert.Single(raceResults, x => x.Status == 303); Assert.Single(raceResults, x => x.Status is 404 or 409);
        var revoked = await f.Form(f.Customer); f.Track(revoked.Intent);
        f.Fault.BeforeLocks = async () => { await using var db = f.Db(true); var user = await db.Users.SingleAsync(x => x.Id == f.Customer.UserId); user.SecurityStamp = Guid.NewGuid().ToString("N"); await db.SaveChangesAsync(); };
        Assert.Equal(403, (await f.Service.Create(f.Customer, SupportDevelopmentFixture.Input(), revoked.Intent)).Status);
        await using (var db = f.Db(true)) { var user = await db.Users.SingleAsync(x => x.Id == f.Customer.UserId); user.SecurityStamp = f.Customer.Stamp; await db.SaveChangesAsync(); }
        await using (var db = f.Db())
        {
            var audits = await db.AuditLogs.Where(x => x.EntityType == "SupportRequest" && f.Tickets.Select(id => id.ToString("D")).Contains(x.EntityId!)).ToArrayAsync();
            Assert.NotEmpty(audits); Assert.All(audits, x => { Assert.DoesNotContain("0900000000", x.Summary); Assert.DoesNotContain("an@mypet.invalid", x.Summary); Assert.DoesNotContain("Tôi muốn hỏi", x.Summary); });
        }
        await f.Receipt("sql-verified");
    }
}
