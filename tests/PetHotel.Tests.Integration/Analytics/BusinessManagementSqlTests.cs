using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Analytics;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Pricing;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Analytics;

[Collection("IsolatedSqlServer")]
public sealed class BusinessManagementSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Milestone", "M7Reopen")]
    public async Task ConcurrentPublicationAndLastOfferUseKeepTheAcceptedHourlyQuote()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        var actor = await CreateAdmin(fixture);
        await using (var setup = await fixture.CreateAppDbContextAsync())
        {
            var staffRole = await setup.Roles.SingleAsync(r => r.NormalizedName == "STAFF");
            setup.UserRoles.Add(new() { UserId = graph.StaffUser.Id, RoleId = staffRole.Id });
            setup.StaffProfiles.Add(new()
            {
                UserId = graph.StaffUser.Id, StaffCode = "M7-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
                IsActiveDuty = true, CreatedByUserId = actor.UserId, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
            });
            await setup.SaveChangesAsync();
        }
        var today = AnalyticsPeriod.HotelDate(DateTimeOffset.UtcNow);
        var arrival = today.AddDays(5);
        var start = arrival.ToDateTime(new(10, 0));
        var timing = new TimedStay(start, start.AddHours(6));
        await using var provider = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var pricing = services.GetRequiredService<SqlBusinessPricing>();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        BusinessPriceProgram Draft(string label) => new()
        {
            Name = label, Service = PriceService.Stay, Targets = [new() { CatalogId = graph.RoomType.Id }],
            From = arrival, To = arrival.AddDays(1), Adjustment = PriceAdjustment.Percent, Value = 10
        };
        Assert.True((await pricing.Draft(actor, first, Draft("Giá cuối tuần"), default)).Success);
        Assert.True((await pricing.Draft(actor, second, Draft("Giá dịp lễ"), default)).Success);
        var publications = await Task.WhenAll(Independent((SqlBusinessPricing p) => p.Publish(actor, first, default)),
            Independent((SqlBusinessPricing p) => p.Publish(actor, second, default)));
        Assert.Single(publications, p => p.Success);
        Assert.Single(publications, p => p.Status == 409);

        var promotions = services.GetRequiredService<SqlPromotionManagement>();
        var code = $"M7-{Guid.NewGuid():N}";
        // Overnight quote uses the promotion. The same room also supports a timed quote without the minimum night rule.
        Assert.True((await promotions.Publish(actor, Guid.NewGuid(), new(code, "Ưu đãi lượt cuối", null, false, 1_000,
            null, 0, 1, today, today.AddDays(2), 1, 1, 1_000, graph.RoomType.Id, PromotionAudience.Everyone, true, true, true), default)).Success);
        var availability = services.GetRequiredService<SqlStayAvailabilityService>();
        var options = new QuoteOptions([], code);
        var from = arrival.AddDays(2);
        var to = from.AddDays(1);
        var quoteA = Assert.IsType<StayQuote>((await availability.Quote(graph.CustomerAUser.Id, graph.RoomType.Id,
            from, to, [graph.PetA1.Id], options: options)).Quote);
        var quoteB = Assert.IsType<StayQuote>((await availability.Quote(graph.CustomerBUser.Id, graph.RoomType.Id,
            from, to, [graph.PetB1.Id], options: options)).Quote);
        var reqA = new BookingSubmission(graph.RoomType.Id, from, to, [graph.PetA1.Id], null, Submission(), quoteA.Fingerprint) { Options = options };
        var reqB = new BookingSubmission(graph.RoomType.Id, from, to, [graph.PetB1.Id], null, Submission(), quoteB.Fingerprint) { Options = options };
        var concurrent = await Task.WhenAll(Independent((SqlBookingService b) => b.Submit(graph.CustomerAUser.Id, reqA)),
            Independent((SqlBookingService b) => b.Submit(graph.CustomerBUser.Id, reqB)));
        Assert.Single(concurrent, result => result.Status == 201);
        Assert.Single(concurrent, result => result.Status == 422);

        var timed = Assert.IsType<StayQuote>((await availability.Quote(graph.CustomerAUser.Id, graph.RoomType.Id,
            arrival, timing.InventoryEnd, [graph.PetA1.Id], timing: timing)).Quote);
        Assert.Single(Assert.Single(timed.Lines).Rate!.Programs);
        var request = new BookingSubmission(graph.RoomType.Id, arrival, timing.InventoryEnd, [graph.PetA1.Id], null, Submission(),
            timed.Fingerprint) { Timing = timing };
        var booking = await Independent((SqlBookingService b) => b.Submit(graph.CustomerAUser.Id, request));
        Assert.Equal(201, booking.Status);
        var published = Assert.Single(publications, p => p.Success).Id!.Value;
        const string stopReason = "Ngừng áp dụng sau khi kiểm tra báo giá.";
        var stopped = await pricing.Stop(actor, published, stopReason, default);
        Assert.True(stopped.Success, $"Stop returned {stopped.Status}: {stopped.Message}");
        var replay = await pricing.Stop(actor, published, stopReason, default);
        Assert.Equal(303, replay.Status);
        Assert.Equal(published, replay.Id);
        var db = services.GetRequiredService<PetHotel.Infrastructure.Persistence.AppDbContext>();
        var entityId = published.ToString("D");
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.ActionCode == "BUSINESS_PRICE_STOP" && x.EntityId == entityId));
        var changed = Assert.IsType<StayQuote>((await availability.Quote(graph.CustomerAUser.Id, graph.RoomType.Id,
            arrival.AddDays(1), timing.InventoryEnd.AddDays(1), [graph.PetA2.Id],
            timing: new(timing.Start.AddDays(1), timing.End.AddDays(1)))).Quote);
        Assert.Empty(Assert.Single(changed.Lines).Rate!.Programs);
        var confirmed = await Independent((SqlBookingService b) =>
            b.Confirm(actor.UserId, booking.BookingId!.Value, graph.RoomR201.Id, graph.StaffUser.Id, default));
        Assert.Equal(200, confirmed.Status);
        var lines = db.BookingChargeLines.Where(x => x.BookingId == booking.BookingId);
        var active = await lines.SingleAsync(x => x.IsActive);
        Assert.Equal(timed.Total, active.LineAmount);
        Assert.Equal("CONFIRMATION", active.CreatedStage);
        Assert.NotNull(active.SupersedesChargeLineId);
        Assert.Equal("INITIAL_QUOTE", (await lines.SingleAsync(x => x.Id == active.SupersedesChargeLineId)).CreatedStage);

        async Task<T> Independent<TService, T>(Func<TService, Task<T>> run) where TService : notnull
        {
            await using var child = provider.CreateAsyncScope();
            return await run(child.ServiceProvider.GetRequiredService<TService>());
        }
        static string Submission() => Guid.NewGuid().ToString("N")[..24];
    }

    [SqlServerFact(localBooking: true)]
    [Trait("Milestone", "M7Reopen")]
    public async Task MonthlyCostIsRecordedOnceAndReportsReconcileToLedger()
    {
        var fixture = local.Sql ?? isolated;
        var actor = await CreateAdmin(fixture);
        var today = AnalyticsPeriod.HotelDate(DateTimeOffset.UtcNow);
        var month = OperatingCostRules.MonthOf(today).AddMonths(-2);
        var day = month.AddDays(3);
        Assert.True(AnalyticsPeriod.TryCreate(month, month.AddMonths(1).AddDays(-1), today, out var period));
        await using var provider = await fixture.BuildRuntimeServiceProviderAsync();
        await using var scope = provider.CreateAsyncScope();
        var costs = scope.ServiceProvider.GetRequiredService<SqlOperatingCosts>();
        var shared = new CostInput("Khoản dùng chung", Guid.NewGuid().ToString("N"), CostCategory.Rent, CostBehavior.Fixed,
            CostService.Shared, CostDriver.Services, 101);
        var direct = new CostInput("Vật tư", Guid.NewGuid().ToString("N"), CostCategory.StaySupplies, CostBehavior.Variable,
            CostService.Stay, CostDriver.Direct, 150);
        var plan = Guid.NewGuid();
        Assert.True((await costs.Plan(actor, plan, month, month, 4, shared, default)).Success);
        var results = await Task.WhenAll(Generate(), Generate());
        Assert.All(results, Assert.True);
        var cost = Guid.NewGuid();
        Assert.True((await costs.Record(actor, cost, day, direct, default)).Success);
        Assert.True((await costs.Pay(actor, Guid.NewGuid(), cost, day, 100, "Phiếu chi chi phí tháng", default)).Success);
        Assert.Equal(409, (await costs.Adjust(actor, Guid.NewGuid(), cost, day, -60, "Số tiền không đủ đối chiếu.", default)).Status);
        Assert.True((await costs.Adjust(actor, Guid.NewGuid(), cost, day, -25, "Điều chỉnh theo phiếu nhận hàng.", default)).Success);
        var reports = scope.ServiceProvider.GetRequiredService<SqlOperatingResults>();
        var open = await reports.Read(actor, period, "all", default);
        Assert.NotNull(open);
        Assert.Null(open.Current.Profit);
        Assert.True((await costs.Close(actor, month, true, default)).Success);
        Assert.Equal(409, (await costs.Record(actor, Guid.NewGuid(), day, direct, default)).Status);
        var closed = await reports.Read(actor, period, "all", default);
        var byService = await reports.Read(actor, period, "stay", default);
        var ledger = await costs.Read(actor, period, 1, default);
        Assert.NotNull(closed);
        Assert.NotNull(byService);
        Assert.NotNull(ledger);
        Assert.Single(ledger.Rows, r => r.Cost.PlanId == plan);
        Assert.Equal(ledger.Incurred, closed.Current.Cost);
        Assert.Equal(100, closed.Current.CashPaid);
        Assert.Equal(closed.Current.Revenue - closed.Current.Cost, closed.Current.Profit);
        Assert.Equal(125, byService.Current.Cost);
        Assert.Null(byService.Current.Profit);
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<SqlBusinessTrends>().Read(actor, period, "all", default));

        async Task<bool> Generate()
        {
            await using var child = provider.CreateAsyncScope();
            return (await child.ServiceProvider.GetRequiredService<SqlOperatingCosts>().Generate(actor, month, default)).Success;
        }
    }

    private static async Task<WorkspaceActor> CreateAdmin(SqlFixture fixture)
    {
        await using var db = await fixture.CreateAppDbContextAsync();
        var user = SqlFixture.NewActiveUser("m7business");
        var role = await db.Roles.SingleAsync(r => r.NormalizedName == "ADMIN");
        db.Users.Add(user);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        await db.SaveChangesAsync();
        return new(user.Id, user.SecurityStamp!, "ADMIN", Guid.NewGuid().ToString("N"));
    }
}
