using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Pets;

[Collection("IsolatedSqlServer")]
public sealed class M2IntakeSqlTests(SqlFixture isolatedFixture, BookingLocalDbFixture localFixture) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task RealSqlHoldsThenReceivesEachPetAndKeepsTheReceiptAfterOwnerEdits()
    {
        var fixture = localFixture.Sql ?? isolatedFixture;
        var g = await fixture.SeedIsolatedGraphAsync();
        await using var db = await fixture.CreateAppDbContextAsync();
        var clock = new QaClock();
        var from = PetRules.BusinessDay(clock.GetUtcNow()).AddDays(2);
        var to = from.AddDays(2);

        var staff = Actor(g.StaffUser, "STAFF");
        var owner = Actor(g.CustomerAUser, "CUSTOMER");
        var other = Actor(g.CustomerBUser, "CUSTOMER");
        var adminUser = SqlFixture.NewActiveUser("m2-admin");
        var alternateUser = SqlFixture.NewActiveUser("m2-staff");
        db.Users.AddRange(adminUser, alternateUser);
        foreach (var group in new[] { (Role: "STAFF", Users: new[] {g.StaffUser, alternateUser}),
            (Role: "CUSTOMER", Users: new[] {g.CustomerAUser, g.CustomerBUser}), (Role: "ADMIN", Users: new[] {adminUser}) })
        {
            var role = await db.Roles.SingleOrDefaultAsync(r => r.NormalizedName == group.Role);
            if (role is null)
            {
                role = new ApplicationRole { Id = Guid.NewGuid(), Name = group.Role, NormalizedName = group.Role, Description = "M2 isolated role" };
                db.Roles.Add(role);
            }
            foreach (var user in group.Users) db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        }
        foreach (var user in new[] { g.StaffUser, alternateUser })
        {
            db.StaffProfiles.Add(new StaffProfile
            {
                UserId = user.Id, IsActiveDuty = true,
                CreatedByUserId = adminUser.Id, CreatedAtUtc = clock.GetUtcNow().UtcDateTime, UpdatedAtUtc = clock.GetUtcNow().UtcDateTime
            });
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var locks = new SqlServerApplicationLockManager(db, NullLogger<SqlServerApplicationLockManager>.Instance);
        var availability = new SqlStayAvailabilityService(db, clock);
        var bookings = new SqlBookingService(db, availability, locks, clock);
        var media = new MemoryCertificate();
        var care = new SqlPetCareService(db, locks, clock, Options.Create(new PetCarePolicy
        {
            RequiredVaccines = new() { ["DOG"] = ["RABIES", "DHPP", "BORDETELLA"] }
        }), media, media);
        var intake = new SqlAdmissionService(db, care, availability, clock);

        var quote = (await availability.Quote(owner.UserId, g.RoomType.Id, from, to, [g.PetA1.Id, g.PetA2.Id])).Quote!;
        var submitted = await bookings.Submit(owner.UserId, new BookingSubmission(g.RoomType.Id, from, to,
            [g.PetA1.Id, g.PetA2.Id], null, Guid.NewGuid().ToString("N")[..24], quote.Fingerprint));
        var bookingId = Assert.IsType<Guid>(submitted.BookingId);
        Assert.Equal(200, (await bookings.Confirm(adminUser.Id, bookingId, g.RoomR201.Id, staff.UserId, default)).Status);
        db.ChangeTracker.Clear();
        var items = await db.BookingPetItems.AsNoTracking().Where(i => i.BookingId == bookingId).ToDictionaryAsync(i => i.PetId);
        var first = items[g.PetA1.Id].Id;
        var second = items[g.PetA2.Id].Id;

        Assert.Equal(404, (await intake.Detail(Actor(alternateUser, "STAFF"), bookingId, first, default)).Status);
        Assert.Equal(404, (await intake.Detail(Actor(adminUser, "ADMIN"), bookingId, first, default)).Status);
        var profile = new CareProfileInput("Nửa cốc lúc 8 giờ", "Không dùng thịt gà", null, "Nhạy tiếng ồn",
            null, null, null, 0);
        Assert.Equal(404, (await care.SaveProfile(other, g.PetA1.Id, profile, default)).Status);
        Assert.True((await care.SaveProfile(owner, g.PetA1.Id, profile, default)).Success);
        Assert.True((await care.SaveMedication(owner, g.PetA1.Id,
            null, new MedicationInput("Thuốc QA", "1 viên", "8 giờ", "ORAL", from, to, "Theo nhãn", 0), default)).Success);

        foreach (var pet in new[] { g.PetA1, g.PetA2 })
        {
            var item = items[pet.Id].Id;
            await using var upload = new MemoryStream([1, 2, 3]);
            Assert.True((await care.SaveVaccine(owner, pet.Id, null,
                new VaccineInput("RABIES", "Dại", from.AddMonths(-1), to, null, null, 0),
                new PetPhotoUpload(upload, "rabies.jpg", "image/jpeg"), default)).Success);
            var vaccine = Assert.Single((await care.Customer(owner, pet.Id, default)).Data!.Vaccinations);
            Assert.Equal(404, (await care.Certificate(other, pet.Id, vaccine.Id, null, default)).Status);
            Assert.Equal(404, (await care.Certificate(Actor(alternateUser, "STAFF"), bookingId, vaccine.Id, item, default)).Status);
            Assert.Equal(new byte[] { 1, 2, 3 }, (await care.Certificate(staff, bookingId, vaccine.Id, item, default)).Data);
            var review = await care.Review(staff, bookingId, item, vaccine.Id,
                new VaccineReviewInput("CERTIFICATE", true, vaccine.AdministeredDate, to, null, vaccine.UpdatedAtUtc.Ticks), default);
            Assert.True(review.Success, $"Certificate review returned {review.Status}: {review.Message}");
            foreach (var code in new[] { "DAPP", "BORDETELLA" })
            {
                var paper = await care.RecordPaper(staff, bookingId, item,
                    new VaccineInput(code, code, from.AddMonths(-1), to, null, null, 0), default);
                Assert.True(paper.Success, $"Paper vaccine {code} returned {paper.Status}: {paper.Message}");
            }
        }

        var draft = new IntakeInput(true, g.PetA1.WeightKg, "CLEAR", "Đã quan sát tại quầy", "Khách QA",
            "0901234567", true, "Đã kiểm nhãn và liều gần nhất", [new IntakeBelonging("Dây dắt", 1, "Tốt")], null);
        async Task<PetResult<bool>> Receive(Guid item, IntakeInput input)
        {
            var view = (await intake.Detail(staff, bookingId, item, default)).Data!;
            return await intake.Receive(staff, bookingId, item, input with { Version = view.Version }, default);
        }

        Assert.Equal(409, (await Receive(first, draft)).Status);
        Assert.False(await db.StayRecords.AnyAsync(x => x.BookingPetItemId == first));
        clock.Utc = new DateTimeOffset(from.ToDateTime(new TimeOnly(2, 0)), TimeSpan.Zero);
        Assert.Equal(409, (await Receive(first, draft with { HealthDecision = "REVIEW", ConditionNote = "Quan sát QA cần xem xét" })).Status);
        var admin = Actor(adminUser, "ADMIN") with { Reason = "Đối chiếu ca tại quầy QA" };
        Assert.Equal("Quan sát QA cần xem xét", (await intake.Detail(admin, bookingId, first, default)).Data!.HoldObservation);
        Assert.Equal(409, (await Receive(first, draft with { WeightKg = 25 })).Status);
        var unpaid = await Receive(first, draft);
        Assert.Equal(409, unpaid.Status);
        Assert.Contains("tiền cọc", unpaid.Message);
        var payment = new SqlPaymentService(db, locks, clock);
        var cashier = new PaymentActor(staff.UserId, "STAFF");
        var payer = new PaymentActor(owner.UserId, "CUSTOMER");
        var manager = new PaymentActor(adminUser.Id, "ADMIN");
        var deposit = new RecordPayment(Guid.NewGuid(), ReceiptMethod.Transfer, quote.RequiredDeposit, true, $"FT-{bookingId:N}", false);
        Assert.Equal(PaymentOutcome.Saved, (await payment.RecordAsync(payer, bookingId, deposit)).Outcome);
        Assert.Equal(PaymentOutcome.Saved, (await payment.RecordAsync(payer, bookingId, deposit)).Outcome);
        var pendingDeposit = (await payment.GetAsync(payer, bookingId))!;
        Assert.Equal(0, pendingDeposit.Balance.Received);
        Assert.Equal(quote.RequiredDeposit, pendingDeposit.Balance.Pending);
        Assert.Equal(409, (await Receive(first, draft)).Status);
        var transfer = Assert.Single(pendingDeposit.Entries);
        Assert.Equal(PaymentOutcome.NotFound, (await payment.ReviewAsync(cashier, bookingId, transfer.Id, new(true, true, null))).Outcome);
        Assert.Equal(PaymentOutcome.Saved, (await payment.ReviewAsync(manager, bookingId, transfer.Id, new(true, true, null))).Outcome);
        db.ChangeTracker.Clear();
        var firstReceipt = await Receive(first, draft);
        Assert.True(firstReceipt.Success, $"First intake returned {firstReceipt.Status}: {firstReceipt.Message}");
        Assert.True((await Receive(first, draft)).Success);
        Assert.Equal("CHECKED_IN", (await bookings.Detail("STAFF", staff.UserId, bookingId))!.Status);
        Assert.Equal("ALLOCATED", (await db.BookingPetItems.AsNoTracking().SingleAsync(i => i.Id == second)).StayItemStatus);

        var careView = (await care.Customer(owner, g.PetA1.Id, default)).Data!;
        Assert.True((await care.SaveProfile(owner, g.PetA1.Id, profile with
        {
            FeedingScheduleNote = "Lịch ăn mới", Version = careView.Profile!.UpdatedAtUtc.Ticks
        }, default)).Success);
        var secondReceipt = await Receive(second, draft with { WeightKg = g.PetA2.WeightKg, Belongings = [], MedicationNote = null });
        Assert.True(secondReceipt.Success, $"Second intake returned {secondReceipt.Status}: {secondReceipt.Message}");
        var receipt = (await intake.Detail(staff, bookingId, first, default)).Data!;
        Assert.Equal("Nửa cốc lúc 8 giờ", receipt.Snapshot!.OwnerCare!.FeedingScheduleNote);
        Assert.Equal("Dây dắt", Assert.Single(receipt.Belongings).ItemName);
        Assert.Equal(g.RoomR201.Id, receipt.Stay!.AssignedRoomId);
        Assert.Equal(3, receipt.Snapshot.VerifiedVaccines.Count);
        Assert.Equal(2, await db.StayRecords.CountAsync(s => s.BookingPetItemId == first || s.BookingPetItemId == second));
        Assert.Equal(1, await db.BookingStatusHistories.CountAsync(h => h.BookingId == bookingId && h.ToStatus == "CHECKED_IN"));
        Assert.Equal("DEPOSIT_PAID", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bookingId)).PaymentStatus);
        Assert.StartsWith("STF-", await db.StaffProfiles.Where(p => p.UserId == staff.UserId).Select(p => p.StaffCode).SingleAsync());

        var duringStay = new SqlStayCareService(db, care, clock, media, media, NullLogger<SqlStayCareService>.Instance);
        var notifications = new SqlStayNotifications(db, clock);
        var queue = new SqlStayWorkQueue(db, clock);
        var substitute = Actor(alternateUser, "STAFF");
        var entry = new StayCareInput(Guid.NewGuid(), "FEEDING", "Ăn hết phần được chuẩn bị", "NORMAL", null, false, null, true);
        Assert.Equal(404, (await duringStay.Record(substitute, bookingId, first, entry, default)).Status);
        Assert.True((await duringStay.Record(staff, bookingId, first, entry, default)).Success);
        Assert.True((await duringStay.Record(staff, bookingId, first, entry, default)).Success);
        var instruction = Assert.Single(receipt.Snapshot.MedicationInstructions);
        var medication = entry with { RequestId = Guid.NewGuid(), Type = "MEDICATION", Mood = null,
            Note = "Đã đối chiếu nhãn thuốc và thực hiện", MedicationId = instruction.Id, MedicationGiven = true, Shared = false };
        Assert.Equal(422, (await duringStay.Record(staff, bookingId, first, medication with { MedicationId = Guid.NewGuid() }, default)).Status);
        Assert.True((await duringStay.Record(staff, bookingId, first, medication, default)).Success);

        var incident = new IncidentInput(Guid.NewGuid(), "URGENT", "Quan sát giả lập trong QA", null, null);
        Assert.True((await duringStay.Report(staff, bookingId, first, incident, default)).Success);
        Assert.True((await duringStay.Report(staff, bookingId, first, incident, default)).Success);
        Assert.True(Assert.Single((await queue.Search(staff.UserId, "STAFF", null, "urgent", 1, default)).Items).Urgent);
        Assert.Empty((await queue.Search(substitute.UserId, "STAFF", null, "urgent", 1, default)).Items);
        var followUp = new IncidentActionInput(Guid.NewGuid(), "CALL_OWNER", "Chủ nuôi QA", "NO_ANSWER", "Gọi lần đầu");
        Assert.Equal(404, (await duringStay.FollowUp(owner, bookingId, first, incident.RequestId, followUp, default)).Status);
        Assert.True((await duringStay.FollowUp(staff, bookingId, first, incident.RequestId, followUp, default)).Success);
        Assert.True((await duringStay.FollowUp(admin, bookingId, first, incident.RequestId,
            new(Guid.NewGuid(), "RESOLVE", null, null, "Đã kết thúc tình huống giả lập QA"), default)).Success);
        var adminDetails = (await duringStay.Detail(admin, bookingId, first, 1, default))!;
        Assert.Equal("RESOLVED", Assert.Single(adminDetails.Incidents).Status);
        Assert.Equal(2, Assert.Single(adminDetails.Incidents).Actions.Count);
        Assert.Empty((await queue.Search(adminUser.Id, "ADMIN", null, "urgent", 1, default)).Items);

        var sharedPhoto = Guid.NewGuid();
        var privatePhoto = Guid.NewGuid();
        await using (var photograph = new MemoryStream([7, 8, 9]))
            Assert.True((await duringStay.Upload(staff, bookingId, first, sharedPhoto,
                new(photograph, "shared.jpg", "image/jpeg"), "Ảnh giờ vận động", true, default)).Success);
        await using (var photograph = new MemoryStream([9, 8, 7]))
            Assert.True((await duringStay.Upload(staff, bookingId, first, privatePhoto,
                new(photograph, "private.jpg", "image/jpeg"), "Ảnh nội bộ", false, default)).Success);
        Assert.Null(await duringStay.Detail(other, bookingId, first, 1, default));
        Assert.Null(await duringStay.Photo(other, bookingId, first, sharedPhoto, false, default));
        Assert.Null(await duringStay.Photo(owner, bookingId, first, privatePhoto, false, default));
        Assert.Null(await duringStay.Photo(owner, bookingId, second, sharedPhoto, false, default));
        Assert.Equal(new byte[] { 7, 8, 9 }, await duringStay.Photo(owner, bookingId, first, sharedPhoto, false, default));
        var ownerDetails = (await duringStay.Detail(owner, bookingId, first, 1, default))!;
        Assert.Equal(entry.Note, Assert.Single(ownerDetails.Entries).Note);
        Assert.Empty(ownerDetails.Medications);
        Assert.Empty(ownerDetails.Incidents);
        Assert.Equal(sharedPhoto, Assert.Single(ownerDetails.Photos).Id);
        var ownerJournal = (await bookings.CareJourney("CUSTOMER", owner.UserId, bookingId, default))!.Pets;
        Assert.Equal(2, ownerJournal.Count);
        Assert.All(ownerJournal, pet => Assert.True(pet.IsInCare));
        Assert.Equal(entry.Note, Assert.Single(Assert.Single(ownerJournal, p => p.Pet.ItemId == first).Updates).Note);
        Assert.Empty(Assert.Single(ownerJournal, p => p.Pet.ItemId == second).Updates);
        var staffJournal = (await bookings.CareJourney("STAFF", staff.UserId, bookingId, default))!.Pets;
        Assert.Contains(Assert.Single(staffJournal, p => p.Pet.ItemId == first).Updates, u => !u.Shared && u.Note == medication.Note);
        Assert.All((await bookings.CareJourney("ADMIN", adminUser.Id, bookingId, default))!.Pets, p => Assert.Empty(p.Updates));
        Assert.Null(await bookings.CareJourney("CUSTOMER", other.UserId, bookingId, default));
        Assert.Null(await bookings.CareJourney("STAFF", substitute.UserId, bookingId, default));
        var inbox = await notifications.List(owner.UserId, "CUSTOMER", 1, true, default);
        // M5 added a payment-confirmed notice to the original M2 notification contract.
        // Assert the exact kinds as well as the inbox count so duplicates cannot mask missing notices.
        var unreadKinds = await db.InAppNotifications.AsNoTracking()
            .Where(n => n.RecipientUserId == owner.UserId && !n.IsRead)
            .Select(n => n.NotificationType).ToArrayAsync();
        Assert.Equal(new[] { "BOOKING_CONFIRMED", "CARE_SHARED", "PAYMENT_CONFIRMED", "STAY_PHOTO_SHARED" },
            unreadKinds.OrderBy(kind => kind, StringComparer.Ordinal).ToArray());
        Assert.Equal(4, inbox.Unread);
        var careAlert = Assert.Single(inbox.Items, n => n.Title == "Có cập nhật chăm sóc mới");
        Assert.Equal(first, careAlert.ItemId);
        Assert.False(await notifications.Read(other.UserId, careAlert.Id, default));
        Assert.True(await notifications.Read(owner.UserId, careAlert.Id, default));
        Assert.True(await notifications.Read(owner.UserId, careAlert.Id, default));
        Assert.Equal(3, (await notifications.List(owner.UserId, "CUSTOMER", 1, true, default)).Unread);

        var extra = new AddonService
        {
            Id = Guid.NewGuid(), Code = $"M4-{Guid.NewGuid():N}", Name = "Bữa bổ sung", TargetSpecies = "DOG",
            PricingUnit = "PER_OCCURRENCE", UnitPrice = 40_000,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime, UpdatedAtUtc = clock.GetUtcNow().UtcDateTime
        };
        db.AddonServices.Add(extra);
        db.RoomTypeAddons.Add(new() { RoomTypeId = g.RoomType.Id, AddonServiceId = extra.Id });
        db.SurchargeRules.Add(new()
        {
            Code = $"LATE-{Guid.NewGuid():N}", Name = "Phụ thu trả muộn QA", RuleCategory = "LATE_CHECKOUT",
            CalculationMethod = "PER_HOUR", FlatAmountVnd = 40_000, AppliesFromDate = to, AppliesToDate = to,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime, UpdatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var changes = new SqlBookingChanges(db, availability, locks, clock, new QaStayInformation());
        var customerPayment = new PaymentActor(owner.UserId, owner.Role);
        var adminPayment = new PaymentActor(admin.UserId, admin.Role);
        var staffPayment = new PaymentActor(staff.UserId, staff.Role);
        var changeDate = new StayChangeInput("DATE_CHANGE", from.AddDays(1), to.AddDays(1), null, null, null, null);
        var (_, blockedPreview) = await changes.Preview(customerPayment, bookingId, changeDate, default);
        Assert.NotNull(blockedPreview?.ReviewBlock);
        var blockedId = Guid.NewGuid();
        var blockedSubmit = await changes.Submit(customerPayment, bookingId, blockedId, changeDate,
            blockedPreview!.Fingerprint, "Thử gửi dù đề nghị không áp dụng", default);
        Assert.Equal(409, blockedSubmit.Status);
        Assert.Equal(blockedPreview.ReviewBlock, blockedSubmit.Message);
        Assert.False(await db.BookingChangeRequests.AnyAsync(r => r.Id == blockedId));

        var (_, servicePreview) = await changes.Preview(customerPayment, bookingId,
            new("ADDON", null, null, null, null, first, extra.Id, 2, from), default);
        var serviceRequestId = Guid.NewGuid();
        Assert.Equal(200, (await changes.Submit(customerPayment, bookingId, serviceRequestId, servicePreview!.Input,
            servicePreview.Fingerprint, "Thêm hai lần", default)).Status);
        Assert.Equal(200, (await changes.Review(adminPayment, bookingId, serviceRequestId, true, "Đã duyệt dịch vụ", default)).Status);
        var secondInput = servicePreview.Input with { ItemId = second, Quantity = 1 };
        var (_, secondPreview) = await changes.Preview(customerPayment, bookingId, secondInput, default);
        var secondRequest = Guid.NewGuid();
        Assert.Equal(200, (await changes.Submit(customerPayment, bookingId, secondRequest, secondInput,
            secondPreview!.Fingerprint, "Đặt cho bé còn lại", default)).Status);
        Assert.Equal(200, (await changes.Review(adminPayment, bookingId, secondRequest, true, "Đã duyệt dịch vụ", default)).Status);

        var beforeAdjustment = (await changes.Read(staffPayment, bookingId, default))!;
        Assert.Equal(quote.Total + 120_000, beforeAdjustment.Balance.Total);
        var receiptAmount = beforeAdjustment.Balance.Outstanding;
        Assert.Equal(PaymentOutcome.Conflict, (await payment.RecordAsync(cashier, bookingId,
            new(Guid.NewGuid(), ReceiptMethod.Cash, receiptAmount, false, null, true))).Outcome);
        // Simulate a manual receipt from before M4 required final add-on outcomes before balance collection.
        var previousReceiptId = Guid.NewGuid();
        db.PaymentTransactions.Add(new()
        {
            Id = previousReceiptId, BookingId = bookingId, PaymentPurpose = "BALANCE_SETTLEMENT",
            PaymentMethod = "CASH_AT_COUNTER", EnvironmentMode = "MANUAL", ProviderName = "INTERNAL",
            TransactionStatus = "SUCCEEDED", Amount = receiptAmount, IdempotencyKey = $"prior-collection:{previousReceiptId:N}",
            PaidAtUtc = clock.GetUtcNow().UtcDateTime, CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            UpdatedAtUtc = clock.GetUtcNow().UtcDateTime, ConfirmedByStaffUserId = staff.UserId
        });
        var fullyPaid = await db.Bookings.SingleAsync(b => b.Id == bookingId);
        fullyPaid.PaymentStatus = "PAID_IN_FULL";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var service = Assert.Single(beforeAdjustment.Addons, s => s.Item.BookingPetItemId == first);
        Assert.Equal(200, (await changes.Fulfill(staffPayment, bookingId, service.Item.Id, "COMPLETED",
            "Thực hiện một lần theo tình trạng thực tế", default, 1)).Status);
        Assert.Equal(409, (await changes.Fulfill(staffPayment, bookingId, service.Item.Id, "COMPLETED",
            "Thử đổi kết quả", default, 2)).Status);
        Assert.Equal(40_000, (await changes.Read(customerPayment, bookingId, default))!.Balance.Overpaid);
        var unperformed = Assert.Single(beforeAdjustment.Addons, s => s.Item.BookingPetItemId == second);
        Assert.Equal(200, (await changes.Fulfill(staffPayment, bookingId, unperformed.Item.Id, "CANCELLED",
            "Không thực hiện theo tình trạng thực tế", default)).Status);
        var revised = (await changes.Read(customerPayment, bookingId, default))!;
        Assert.Equal(1, Assert.Single(revised.Addons, s => s.Item.Id == service.Item.Id).Item.FulfilledQuantity);
        Assert.Equal(quote.Total + 40_000, revised.Balance.Total);
        Assert.Equal(revised.Balance.Total, revised.Charges.Sum(x => x.Total));
        Assert.Equal(beforeAdjustment.Balance.Total, revised.Balance.NetReceived);
        Assert.Equal(80_000, revised.Balance.Overpaid);
        Assert.Equal("REFUND_PENDING", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bookingId)).PaymentStatus);

        var lateInput = new StayChangeInput("TIME_CHANGE", null, null, null, new TimeOnly(13, 30), null, null);
        var (_, timePreview) = await changes.Preview(customerPayment, bookingId, lateInput, default);
        Assert.Equal(80_000, timePreview!.TimeFee!.Total);
        var timeRequestId = Guid.NewGuid();
        Assert.Equal(200, (await changes.Submit(customerPayment, bookingId, timeRequestId, lateInput,
            timePreview.Fingerprint, "Dự kiến đón muộn", default)).Status);
        Assert.Equal(200, (await changes.Review(adminPayment, bookingId, timeRequestId, true, "Đã duyệt giờ", default)).Status);

        var checkout = new SqlCheckoutService(db, care, clock);
        var handoff = new CheckoutInput(true, "Người nhận đã xác minh", "0901234567", "Ổn định lúc bàn giao", true, true,
            [new(Assert.Single(receipt.Belongings).Id, "RETURNED", null)]);
        Assert.Equal(409, (await checkout.Complete(staff, bookingId, first, handoff, default)).Status);
        clock.Utc = new DateTimeOffset(to.ToDateTime(new TimeOnly(4, 0)), TimeSpan.Zero);
        Assert.Equal(404, (await checkout.Complete(Actor(alternateUser, "STAFF"), bookingId, first, handoff, default)).Status);
        foreach (var itemId in new[] { first, second })
        {
            var held = (await checkout.Detail(staff, bookingId, itemId, default))!;
            Assert.False(held.CanComplete);
            Assert.Equal(80_000, held.Overpaid);
            Assert.Contains("thu dư", held.HoldReason);
            var rejected = await checkout.Complete(staff, bookingId, itemId,
                itemId == first ? handoff : handoff with { Belongings = [] }, default);
            Assert.Equal(409, rejected.Status);
            Assert.Contains("thu dư", rejected.Message);
            Assert.Null((await db.StayRecords.AsNoTracking().SingleAsync(s => s.BookingPetItemId == itemId)).SettlementConfirmedAtCheckout);
        }
        Assert.Equal(409, (await changes.RequestRefund(adminPayment, bookingId, previousReceiptId, Guid.NewGuid(),
            80_001, "Thử vượt khoản thu dư", default)).Status);
        foreach (var remainingExcess in new[] { 40_000, 0 })
        {
            Assert.Equal(200, (await changes.RequestRefund(adminPayment, bookingId, previousReceiptId, Guid.NewGuid(),
                40_000, "Hoàn phần dịch vụ không thực hiện", default)).Status);
            var refund = Assert.Single((await changes.Read(adminPayment, bookingId, default))!.Refunds,
                r => r.RefundStatus == "PENDING_APPROVAL");
            Assert.Equal(200, (await changes.RefundDecision(adminPayment, bookingId, refund.Id,
                "APPROVE", "Đã duyệt khoản chênh lệch", default)).Status);
            Assert.False((await checkout.Detail(staff, bookingId, first, default))!.CanComplete);
            Assert.Equal(200, (await changes.RefundDecision(adminPayment, bookingId, refund.Id,
                "DISBURSE", $"M4-QA-{refund.Id:N}", default)).Status);
            var afterRefund = (await changes.Read(customerPayment, bookingId, default))!.Balance;
            Assert.Equal(remainingExcess, afterRefund.Overpaid);
            Assert.Equal(remainingExcess == 0 ? "PAID_IN_FULL" : "REFUND_PENDING",
                (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bookingId)).PaymentStatus);
            Assert.Equal(remainingExcess == 0, (await checkout.Detail(staff, bookingId, first, default))!.CanComplete);
        }
        db.ChangeTracker.Clear();
        var firstReturn = await checkout.Complete(staff, bookingId, first, handoff, default);
        Assert.True(firstReturn.Success, firstReturn.Message);
        Assert.False(await db.ReviewInvitations.AnyAsync(i => i.BookingId == bookingId));
        Assert.False(await db.InAppNotifications.AnyAsync(n => n.RecipientUserId == owner.UserId &&
            n.NotificationType == "REVIEW_INVITE" && n.TargetEntityId == bookingId.ToString("D")));
        var splitHandoff = (await bookings.CareJourney("CUSTOMER", owner.UserId, bookingId, default))!.Pets;
        Assert.NotNull(Assert.Single(splitHandoff, p => p.Pet.ItemId == first).CheckedOutAtUtc);
        Assert.True(Assert.Single(splitHandoff, p => p.Pet.ItemId == second).IsInCare);
        Assert.Equal("CHECKED_IN", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bookingId)).BookingStatus);
        Assert.Equal("AVAILABLE", (await db.Rooms.AsNoTracking().SingleAsync(r => r.Id == g.RoomR201.Id)).OperationalStatus);
        var timeHold = await checkout.Complete(staff, bookingId, second, handoff with { Belongings = [] }, default);
        Assert.Equal(409, timeHold.Status);
        Assert.Contains("đối chiếu giờ thực tế", timeHold.Message);
        Assert.Equal(200, (await changes.RecordTimeFee(adminPayment, bookingId, timeRequestId, new(11, 0),
            "Khách đến trong giờ tiêu chuẩn", default)).Status);
        Assert.Equal(200, (await changes.RecordTimeFee(adminPayment, bookingId, timeRequestId, new(11, 0),
            "Gửi lại cùng kết quả", default)).Status);
        var timing = Assert.Single((await changes.Read(customerPayment, bookingId, default))!.Timing);
        Assert.Equal("NO_CHARGE", timing.Result!.Status);
        var secondReturn = await checkout.Complete(staff, bookingId, second, handoff with { Belongings = [] }, default);
        Assert.True(secondReturn.Success, secondReturn.Message);
        Assert.True((await checkout.Complete(staff, bookingId, second, handoff with { Belongings = [] }, default)).Success);
        Assert.Equal("CHECKED_OUT", (await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bookingId)).BookingStatus);
        Assert.Equal(2, await db.StayRecords.CountAsync(s => (s.BookingPetItemId == first || s.BookingPetItemId == second) &&
            s.SettlementConfirmedAtCheckout == true));
        Assert.Equal("CLEANING", (await db.Rooms.AsNoTracking().SingleAsync(r => r.Id == g.RoomR201.Id)).OperationalStatus);
        Assert.Equal(1, await db.BookingStatusHistories.CountAsync(h => h.BookingId == bookingId && h.ToStatus == "CHECKED_OUT"));
        Assert.Equal(2, await db.InAppNotifications.CountAsync(n => n.RecipientUserId == owner.UserId && n.NotificationType == "STAY_CHECKED_OUT"));
        var reviewInvite = await db.ReviewInvitations.AsNoTracking().SingleAsync(i => i.BookingId == bookingId);
        var completedBooking = await db.Bookings.AsNoTracking().SingleAsync(b => b.Id == bookingId);
        Assert.Equal(completedBooking.CustomerId, reviewInvite.CustomerId);
        Assert.Equal(completedBooking.ActualCheckOutAtUtc!.Value, reviewInvite.EligibleAtUtc);
        Assert.Equal(reviewInvite.EligibleAtUtc.AddDays(14), reviewInvite.DeadlineUtc);
        Assert.Equal(1, reviewInvite.Stage);
        var reviewNotice = await db.InAppNotifications.AsNoTracking().SingleAsync(n =>
            n.NotificationType == "REVIEW_INVITE" && n.TargetEntityType == "REVIEW_STAY" &&
            n.TargetEntityId == bookingId.ToString("D"));
        Assert.Equal(owner.UserId, reviewNotice.RecipientUserId);
        Assert.Equal(409, (await duringStay.Record(staff, bookingId, first, entry with { RequestId = Guid.NewGuid() }, default)).Status);
        Assert.NotNull(await duringStay.Detail(owner, bookingId, first, 1, default));
    }

    private static PetActor Actor(ApplicationUser user, string role) => new(user.Id, user.SecurityStamp!, role, "m2-qa");

    private sealed class QaStayInformation : IPublicInformationReader
    {
        public Task<PublicInformationSnapshot> Read(CancellationToken ct = default) => Task.FromResult(new PublicInformationSnapshot(
            new("MyPet QA", "", "", new(14, 0), new(12, 0), null, null, null, null, null, null), [], null, []));

        public Task<PublicPolicy?> Policy(string code, string? version = null, CancellationToken ct = default) =>
            Task.FromResult<PublicPolicy?>(null);
    }

    private sealed class QaClock : TimeProvider
    {
        public DateTimeOffset Utc { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Utc;
    }

    private sealed class MemoryCertificate : IPetImageProcessor, IPetMediaStore
    {
        private readonly Dictionary<string, byte[]> files = new();
        public async Task<ProcessedPetPhoto> Process(PetPhotoUpload file, CancellationToken ct)
        {
            using var buffer = new MemoryStream();
            await file.Input.CopyToAsync(buffer, ct);
            return new(buffer.ToArray(), []);
        }
        public Task<string> Write(ProcessedPetPhoto photo, CancellationToken ct)
        {
            var key = Guid.NewGuid().ToString("N");
            files.Add(key, photo.Image);
            return Task.FromResult(key);
        }
        public Task<byte[]?> Read(string reference, bool thumbnail, CancellationToken ct) =>
            Task.FromResult(files.GetValueOrDefault(reference));
        public Task Delete(string reference, CancellationToken ct)
        {
            files.Remove(reference);
            return Task.CompletedTask;
        }
    }
}
