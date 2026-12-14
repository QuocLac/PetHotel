using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Grooming;

[Collection("IsolatedSqlServer")]
public sealed class GroomingSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task QualifyingShiftAllowsExactlyOneConfirmationAndReceiptsMatchCompletedServices()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        var staffUser = graph.StaffUser.Id;
        var ownerA = new GroomingActor(graph.CustomerAUser.Id, "CUSTOMER");
        var ownerB = new GroomingActor(graph.CustomerBUser.Id, "CUSTOMER");
        var staff = new GroomingActor(staffUser, "STAFF");
        var adminUser = SqlFixture.NewActiveUser("m6-admin");
        var clock = new GroomingTestClock(new DateTimeOffset(2026, 11, 25, 0, 0, 0, TimeSpan.Zero));
        var date = new DateOnly(2026, 11, 25);
        var slot = date.ToDateTime(new(9, 0));
        var nextDay = date.AddDays(1);
        var serviceId = Guid.NewGuid();
        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            db.Users.Add(adminUser);
            var role = await db.Roles.SingleAsync(r => r.NormalizedName == "STAFF");
            db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = staffUser });
            db.StaffProfiles.Add(new() { UserId = staffUser, StaffCode = ("M6-" + serviceId.ToString("N"))[..16].ToUpperInvariant(),
                CreatedByUserId = adminUser.Id, CreatedAtUtc = clock.UtcNow.UtcDateTime, UpdatedAtUtc = clock.UtcNow.UtcDateTime });
            var offer = new GroomingService { Id = serviceId, Name = "Tắm và sấy",
                Category = new() { Name = "Spa " + serviceId.ToString("N") } };
            foreach (var species in new[] { "DOG", "CAT" })
                offer.Rates.Add(new() { Species = species, Coat = "SHORT", Price = 160_000, Minutes = 60, BufferMinutes = 15 });
            db.Add(offer);
            db.Add(new GroomingCapability { StaffUserId = staffUser, ServiceId = serviceId });
            db.Add(new GroomingShift { StaffUserId = staffUser, StartsAtUtc = GroomingRules.Utc(slot),
                EndsAtUtc = GroomingRules.Utc(date.ToDateTime(new(17, 0))) });
            db.Add(new GroomingShift { StaffUserId = staffUser, StartsAtUtc = GroomingRules.Utc(date.ToDateTime(new(12, 0))),
                EndsAtUtc = GroomingRules.Utc(date.ToDateTime(new(13, 0))), IsUnavailable = true });
            db.Add(new GroomingShift { StaffUserId = staffUser, StartsAtUtc = GroomingRules.Utc(nextDay.ToDateTime(new(9, 0))),
                EndsAtUtc = GroomingRules.Utc(nextDay.ToDateTime(new(17, 0))) });
            await db.SaveChangesAsync();
        }

        var admin = new GroomingActor(adminUser.Id, "ADMIN");
        await using var provider = await fixture.BuildRuntimeServiceProviderAsync(clock);
        async Task<T> Run<T>(Func<SqlGroomingAppointments, Task<T>> work)
        {
            await using var scope = provider.CreateAsyncScope();
            return await work(scope.ServiceProvider.GetRequiredService<SqlGroomingAppointments>());
        }
        var quoteA = await Run(s => s.Quote(ownerA.UserId, graph.PetA1.Id, "SHORT", [serviceId], default));
        var quoteB = await Run(s => s.Quote(ownerB.UserId, graph.PetB1.Id, "SHORT", [serviceId], default));
        Assert.NotNull(quoteA);
        Assert.NotNull(quoteB);
        Assert.Null(await Run(s => s.Quote(ownerB.UserId, graph.PetA1.Id, "SHORT", [serviceId], default)));
        var available = await Run(s => s.Slots(date, graph.PetA1.Id, quoteA.Lines, null, default));
        Assert.Contains(available, s => s.LocalStart.TimeOfDay == new TimeSpan(10, 45, 0));
        Assert.DoesNotContain(available, s => s.LocalStart.TimeOfDay == new TimeSpan(11, 0, 0));

        var key = Guid.NewGuid();
        Task<GroomingResult> Submit(GroomingActor user, GroomingQuote quote, Guid request) => Run(s => s.Submit(
            user.UserId, request, quote.Pet.Id, "SHORT", [serviceId], slot, null, SqlGroomingAppointments.Fingerprint(quote), default));
        var a = await Submit(ownerA, quoteA, key);
        var b = await Submit(ownerB, quoteB, Guid.NewGuid());
        Assert.True(a.Succeeded, a.Message);
        Assert.True(b.Succeeded, b.Message);
        Assert.Equal(a.Id, (await Submit(ownerA, quoteA, key)).Id);
        Assert.Null(await Run(s => s.Detail(ownerB, a.Id!.Value, default)));
        Assert.Null(await Run(s => s.Detail(staff, a.Id!.Value, default)));

        var assignment = new GroomingCommand(GroomingAction.Assign, null, staffUser, slot, null, false, null, null);
        var results = await Task.WhenAll(
            Run(s => s.Operate(admin, a.Id!.Value, assignment, default)),
            Run(s => s.Operate(admin, b.Id!.Value, assignment, default)));
        var won = Assert.Single(results, r => r.Status == 200).Id!.Value;
        Assert.Single(results, r => r.Status == 409);
        var owner = won == a.Id ? ownerA : ownerB;
        var loser = won == a.Id ? b.Id!.Value : a.Id!.Value;
        Assert.Null(await Run(s => s.Detail(staff, loser, default)));

        clock.UtcNow = new(GroomingRules.Utc(slot));
        var appointment = (await Run(s => s.Detail(staff, won, default)))!.Appointment;
        var line = Assert.Single(appointment.Lines);
        Task<GroomingResult> Move(GroomingAction action, Guid? lineId = null) => Run(s => s.Operate(staff, won,
            new(action, "Đã kiểm tra", null, null, appointment.QuotedWeightKg, true, lineId, null), default));
        static async Task ExpectStatus(Task<GroomingResult> operation, int expected, string step)
        {
            var result = await operation;
            Assert.True(result.Status == expected, $"{step}: expected {expected}, got {result.Status}. {result.Message}");
        }

        await ExpectStatus(Move(GroomingAction.Start), 422, "Start before check-in");
        await ExpectStatus(Move(GroomingAction.CheckIn), 200, "Check in");
        var checkedIn = (await Run(s => s.Detail(staff, won, default)))!.Appointment;
        Assert.Equal(GroomingStatus.CheckedIn, checkedIn.Status);
        Assert.Equal(clock.UtcNow.UtcDateTime, checkedIn.CheckedInAtUtc);

        await ExpectStatus(Move(GroomingAction.Start), 200, "Start");
        await ExpectStatus(Move(GroomingAction.Done, line.Id), 200, "Complete service");
        await ExpectStatus(Move(GroomingAction.Ready), 200, "Mark ready");
        await ExpectStatus(Move(GroomingAction.HandOver), 409, "Hand over before payment");
        Assert.Empty(await Run(s => s.Slots(nextDay, appointment.PetId, [line], null, default)));
        var otherPet = owner == ownerA ? graph.PetB1.Id : graph.PetA1.Id;
        var tomorrow = await Run(s => s.Slots(nextDay, otherPet, [line], null, default));
        Assert.Contains(tomorrow, slot => slot.Staff.Any(g => g.UserId == staffUser));

        var receipt = new GroomingPaymentCommand(GroomingPaymentAction.RecordCash, Guid.NewGuid(), 160_000, null, null, true);
        await ExpectStatus(Run(s => s.Payment(staff, won, receipt, default)), 200, "Record cash");
        await ExpectStatus(Run(s => s.Payment(staff, won, receipt, default)), 200, "Repeat cash request");
        await ExpectStatus(Move(GroomingAction.HandOver), 200, "Hand over after payment");
        var final = (await Run(s => s.Detail(owner, won, default)))!;
        Assert.Equal(GroomingStatus.Completed, final.Appointment.Status);
        Assert.Equal(staff.UserId, final.Appointment.PerformedByUserId);
        Assert.Equal(160_000, final.Appointment.FinalAmount);
        Assert.Equal(160_000, final.Received);
        Assert.Single(final.Appointment.Payments);
        Assert.NotNull(final.Appointment.HandedOverAtUtc);

        var paymentId = final.Appointment.Payments.Single().Id;
        var refund = new GroomingPaymentCommand(GroomingPaymentAction.RecordRefund, Guid.NewGuid(),
            30_000, "REFUND-TEST", paymentId, true, "Điều chỉnh chất lượng");
        await ExpectStatus(Run(s => s.Payment(admin, won, refund, default)), 409, "Refund would reopen debt");
        var reduction = new GroomingPaymentCommand(GroomingPaymentAction.ReduceCharge, Guid.NewGuid(),
            30_000, "ADJUST-TEST", null, false, "Điều chỉnh chất lượng");
        await ExpectStatus(Run(s => s.Payment(admin, won, reduction, default)), 200, "Reduce payable amount");
        await ExpectStatus(Run(s => s.Payment(admin, won, reduction, default)), 200, "Retry reduction");
        await ExpectStatus(Run(s => s.Payment(admin, won, refund, default)), 200, "Refund overpayment");
        await ExpectStatus(Run(s => s.Payment(admin, won, refund, default)), 200, "Retry refund");
        var adjusted = (await Run(s => s.Detail(owner, won, default)))!;
        Assert.Equal(160_000, adjusted.Appointment.FinalAmount);
        Assert.Equal(130_000, adjusted.AmountDue);
        Assert.Equal(130_000, adjusted.Received);
        Assert.Equal(0, adjusted.Outstanding);
        Assert.Single(adjusted.Appointment.Adjustments);
        Assert.Equal(2, adjusted.Appointment.Payments.Count);
        Assert.All(final.Appointment.Events, e => Assert.True(e.VisibleToCustomer));
        var confirmation = Assert.Single(final.Appointment.Events, e => e.Kind == GroomingEventKind.Confirmed);
        Assert.Equal(admin.UserId, confirmation.ActorUserId);
    }

    private sealed class GroomingTestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
