using Microsoft.AspNetCore.Identity;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Support;
using SkiaSharp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Reviews;

[Collection("IsolatedSqlServer")]
public sealed class ReviewSubmissionSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    [SqlServerFact(localBooking: true)]
    [Trait("Category", "SqlServer")]
    public async Task VerifiedSpaReviewUsesOneEntitlementAndPreservesFirstRevision()
    {
        var fixture = local.Sql ?? isolated;
        var graph = await fixture.SeedIsolatedGraphAsync();
        var now = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        var clock = new ReviewClock(now);
        var id = Guid.NewGuid();
        var notServedId = Guid.NewGuid();
        var invitationId=Guid.NewGuid();
        var staff = SqlFixture.NewActiveUser("review-responder");
        var ticketA = Guid.NewGuid(); var ticketB = Guid.NewGuid();
        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            var role = await db.Roles.SingleAsync(r => r.NormalizedName == "CUSTOMER");
            db.UserRoles.AddRange(
                new IdentityUserRole<Guid> { RoleId = role.Id, UserId = graph.CustomerAUser.Id },
                new IdentityUserRole<Guid> { RoleId = role.Id, UserId = graph.CustomerBUser.Id });
            var adminRole = await db.Roles.SingleAsync(r => r.NormalizedName == "ADMIN");
            db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = adminRole.Id, UserId = graph.StaffUser.Id });
            db.Users.Add(staff);
            await db.SaveChangesAsync();
            var staffRole = await db.Roles.SingleAsync(r => r.NormalizedName == "STAFF");
            db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = staffRole.Id, UserId = staff.Id });
            db.StaffProfiles.Add(new() { UserId = staff.Id, StaffCode = "QA-"+Guid.NewGuid().ToString("N")[..16], CreatedByUserId = graph.StaffUser.Id, IsActiveDuty = true, CreatedAtUtc = now.UtcDateTime, UpdatedAtUtc = now.UtcDateTime });
            SupportRequest Ticket(Guid tid, Guid customer) => new() { Id=tid, CustomerId=customer, TicketCode=SupportRules.NewCode(), ContactName="QA", ContactPhone="0901234567", PreferredChannel="PHONE_CALL", SourceContext="CONTACT_PAGE", TopicSummary="Review QA", CreatedAtUtc=now.UtcDateTime };
            db.SupportRequests.AddRange(Ticket(ticketA,graph.CustomerA.Id), Ticket(ticketB,graph.CustomerB.Id));
            var serviceId = Guid.NewGuid();
            var rateId = Guid.NewGuid();
            var service = new GroomingService
            {
                Id = serviceId, Name = "Review QA " + serviceId.ToString("N"),
                Category = new() { Name = "Review QA " + serviceId.ToString("N") }
            };
            service.Rates.Add(new() { Id = rateId, Species = "DOG", Coat = "SHORT", Price = 100_000,
                Minutes = 30, BufferMinutes = 0 });
            db.Add(service);
            var start = now.UtcDateTime.AddHours(-2);
            var appointment = new GroomingAppointment
            {
                Id = id, RequestKey = Guid.NewGuid(), CustomerId = graph.CustomerA.Id, PetId = graph.PetA1.Id,
                PetName = graph.PetA1.Name, Species = "DOG", Coat = "SHORT", QuotedWeightKg = 8.5m,
                Status = GroomingStatus.Completed, StartsAtUtc = start, ReservedUntilUtc = start.AddHours(1),
                CreatedAtUtc = start.AddDays(-1), CheckedInAtUtc = start, StartedAtUtc = start,
                WorkEndedAtUtc = start.AddMinutes(30), HandedOverAtUtc = start.AddHours(1),
                OriginalQuote = 100_000, FinalAmount = 100_000,
                Lines = [new() { ServiceId = serviceId, RateId = rateId, Name = "Tắm", Price = 100_000,
                    Minutes = 30, Status = GroomingLineStatus.Completed }]
            };
            db.Add(appointment);
            db.ReviewInvitations.Add(new ReviewInvitation { Id=invitationId,AppointmentId=id,CustomerId=graph.CustomerA.Id,EligibleAtUtc=start.AddHours(1),DeadlineUtc=start.AddHours(1).AddDays(14),ServiceSnapshotJson="{\"version\":1}" });
            db.Add(new GroomingAppointment
            {
                Id = notServedId, RequestKey = Guid.NewGuid(), CustomerId = graph.CustomerA.Id, PetId = graph.PetA2.Id,
                PetName = graph.PetA2.Name, Species = "DOG", Coat = "SHORT", QuotedWeightKg = 5.2m,
                Status = GroomingStatus.Interrupted, StartsAtUtc = start, ReservedUntilUtc = start.AddHours(1),
                CreatedAtUtc = start.AddDays(-1), CheckedInAtUtc = start, WorkEndedAtUtc = start,
                HandedOverAtUtc = start.AddMinutes(5), OriginalQuote = 100_000, FinalAmount = 0,
                StopReason = "Không đủ điều kiện tiếp nhận"
            });
            await db.SaveChangesAsync();
        }

        await using var provider = await fixture.BuildRuntimeServiceProviderAsync(clock);
        async Task<ReviewSubmitResult> Submit(Guid actor, Guid source, int stars, string? comment, byte[]? photo = null)
        {
            using var stream = photo is null ? null : new MemoryStream(photo);
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SqlReviewWriter>()
                .Submit(actor, ReviewSource.Spa, source, stars, comment, default, photos: stream is null ? null : new ReviewPhotoInput([new PetPhotoUpload(stream,"qa.png","image/png")]));
        }

        var owner = graph.CustomerAUser.Id;
        async Task Tick(){await using var s=provider.CreateAsyncScope();await s.ServiceProvider.GetRequiredService<SqlReviewInvitations>().Tick(default);}
        await Tick();await Tick();
        await using(var db=await fixture.CreateAppDbContextAsync())
        {
            Assert.Equal(1,(await db.ReviewInvitations.SingleAsync(x=>x.Id==invitationId)).Stage);
            Assert.Single(await db.InAppNotifications.Where(x=>x.TargetEntityId==id.ToString("D")&&x.NotificationType=="REVIEW_INVITE").ToArrayAsync());
        }
        Assert.Equal(404, (await Submit(graph.CustomerBUser.Id, id, 5, "Not mine")).Status);
        Assert.Equal(409, (await Submit(owner, notServedId, 5, null)).Status);
        Assert.Equal(422, (await Submit(owner, id, 0, null)).Status);
        Assert.Equal(422, (await Submit(owner,id,4,null,[1,2,3])).Status);
        using var surface = SKSurface.Create(new SKImageInfo(64,64));
        surface.Canvas.Clear(SKColors.Coral);
        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        var png = encoded.ToArray();
        var results = await Task.WhenAll(Submit(owner, id, 4, null,png), Submit(owner, id, 4, null,png));
        var created = Assert.Single(results, r => r.Status == 201);
        var duplicate = Assert.Single(results, r => r.Status == 200);
        Assert.Equal(created.ReviewId, duplicate.ReviewId);
        Assert.NotNull(created.ReviewId);
        await Tick();
        await using(var db=await fixture.CreateAppDbContextAsync())Assert.NotNull((await db.ReviewInvitations.SingleAsync(x=>x.Id==invitationId)).StoppedAtUtc);

        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            var row = await db.GroomingReviews.SingleAsync(r => r.AppointmentId == id);
            Assert.Equal(graph.CustomerA.Id, row.CustomerId);
            Assert.Equal((byte)4, row.Rating);
            Assert.Equal("", row.Comment);
            Assert.Equal("APPROVED_PUBLIC", row.ModerationStatus);
            Assert.Equal(1, row.PublishedRevisionNumber);
            Assert.Equal(now.UtcDateTime, row.PublishedAtUtc);
            Assert.Null(row.ModeratedByUserId);
            var revision = await db.ReviewRevisions.SingleAsync(r => r.GroomingReviewId == row.Id);
            Assert.Null(revision.StayReviewId);
            Assert.Equal(1, revision.RevisionNumber);
            Assert.Equal((byte)4, revision.Rating);
            Assert.Equal(owner, revision.CreatedByUserId);
            Assert.Equal("APPROVED_PUBLIC", revision.ModerationStatus);
            Assert.Null(revision.ModeratedByUserId);
            Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.ActionCode == "REVIEW_SUBMITTED" &&
                a.EntityId == row.Id.ToString("D")));
        }
        async Task<byte[]> Version()
        {
            await using var db = await fixture.CreateAppDbContextAsync();
            return await db.GroomingReviews.Where(r => r.AppointmentId == id).Select(r => r.RowVersion).SingleAsync();
        }
        async Task<PublicReviewPage> Public(ReviewSource? source = ReviewSource.Spa)
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SqlPublicReviews>().Read(source, 1, 50, default);
        }
        async Task<ReviewLifecycleResult> Moderate(Guid actor, byte[] token, int number, ReviewDecision decision, string? reason = null, ReviewViolation? violation = null)
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SqlReviewLifecycle>()
                .Moderate(actor, ReviewSource.Spa, id, token, number, decision, reason, default, violation);
        }
        async Task<ReviewLifecycleResult> Edit(Guid actor, byte[] token, int rating)
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SqlReviewLifecycle>()
                .Edit(actor, ReviewSource.Spa, id, token, rating, null, "Edited", default);
        }
        var admin = graph.StaffUser.Id;
        var reviewId = created.ReviewId!.Value;
        var photoId = Assert.Single(Assert.Single((await Public()).Items,r=>r.Id==reviewId).PhotoIds);
        async Task<byte[]?> PublicPhoto()
        {
            await using var s=provider.CreateAsyncScope();
            return await s.ServiceProvider.GetRequiredService<SqlReviewMedia>().Public(photoId,false,default);
        }
        Assert.NotNull(await PublicPhoto());
        await using (var s=provider.CreateAsyncScope())
        {
            var media=s.ServiceProvider.GetRequiredService<SqlReviewMedia>();
            var access=s.ServiceProvider.GetRequiredService<SqlReviewAccess>();
            var eligibility=s.ServiceProvider.GetRequiredService<SqlReviewEligibilityReader>();
            Assert.NotNull(await media.Private(owner,"CUSTOMER",photoId,true,access,eligibility,default));
            Assert.Null(await media.Private(graph.CustomerBUser.Id,"CUSTOMER",photoId,true,access,eligibility,default));
        }
        async Task<int> Grant(bool enabled)
        {
            await using var s=provider.CreateAsyncScope();
            return (await s.ServiceProvider.GetRequiredService<SqlReviewReplies>().Grant(admin,staff.Id,enabled,default)).Status;
        }
        async Task<int> Reply(int version)
        {
            await using var s=provider.CreateAsyncScope();
            return (await s.ServiceProvider.GetRequiredService<SqlReviewReplies>().Reply(staff.Id,"STAFF",ReviewSource.Spa,id,await Version(),version,"Cảm ơn góp ý",default)).Status;
        }
        async Task<int> Report(int version)
        {
            await using var s=provider.CreateAsyncScope();
            return (await s.ServiceProvider.GetRequiredService<SqlReviewFollowUp>().Report(staff.Id,ReviewSource.Spa,id,version,ReviewViolation.Privacy,"Kiểm tra thông tin riêng tư",default)).Status;
        }
        async Task<int> Link(Guid user,Guid ticket)
        {
            await using var s=provider.CreateAsyncScope();
            return (await s.ServiceProvider.GetRequiredService<SqlReviewFollowUp>().Link(user,ReviewSource.Spa,id,ticket,default)).Status;
        }
        Assert.Equal(403,await Reply(1));
        Assert.Equal(200,await Grant(true));
        Assert.Equal(200,await Reply(1));
        Assert.Equal("Cảm ơn góp ý",Assert.Single((await Public()).Items,r=>r.Id==reviewId).Reply);
        Assert.Equal(404,await Link(owner,ticketB));
        Assert.Equal(404,await Link(graph.CustomerBUser.Id,ticketB));
        Assert.Equal(200,await Link(owner,ticketA));
        Assert.Equal(200,await Link(owner,ticketA));
        var first = await Version();
        var baseline = (await Public()).Summary;
        Assert.Equal((byte)4, Assert.Single((await Public(null)).Items, r => r.Id == reviewId).Rating);
        Assert.Equal(403, (await Moderate(owner, first, 1, ReviewDecision.Hide, "Privacy", ReviewViolation.Privacy)).Status);
        Assert.Equal(404, (await Edit(graph.CustomerBUser.Id, first, 2)).Status);
        Assert.Equal(200, (await Edit(owner, first, 2)).Status);
        Assert.Equal(409, (await Edit(owner, first, 5)).Status);
        Assert.Equal((byte)2, Assert.Single((await Public()).Items, r => r.Id == reviewId).Rating);
        Assert.Equal(baseline.Four - 1, (await Public()).Summary.Four);
        Assert.Equal(baseline.Two + 1, (await Public()).Summary.Two);
        Assert.True(Assert.Single((await Public()).Items,r=>r.Id==reviewId).ReplyForEarlierVersion);
        Assert.Equal(photoId, Assert.Single(Assert.Single((await Public()).Items,r=>r.Id==reviewId).PhotoIds));
        Assert.Equal(409,await Report(1));
        Assert.Equal(200,await Report(2));
        Assert.Equal(200,await Report(2));
        Assert.Equal((byte)2,Assert.Single((await Public()).Items,r=>r.Id==reviewId).Rating);
        await using(var db=await fixture.CreateAppDbContextAsync())
        {
            Assert.Single(await db.ReviewReports.Where(x=>x.ReporterUserId==staff.Id).ToArrayAsync());
            Assert.Single(await db.ReviewSupportLinks.Where(x=>x.SupportRequestId==ticketA).ToArrayAsync());
        }
        Assert.Equal(200,await Grant(false));
        Assert.Equal(403,await Reply(2));
        Assert.Equal(409, (await Moderate(admin, await Version(), 1, ReviewDecision.Hide, "Privacy", ReviewViolation.Privacy)).Status);
        Assert.Equal(422, (await Moderate(admin, await Version(), 2, ReviewDecision.Hide, "Low rating")).Status);
        Assert.Equal(422, (await Moderate(admin, await Version(), 2, ReviewDecision.Hide, null, ReviewViolation.Privacy)).Status);
        var beforeHide = await Version();
        Assert.Equal(200, (await Moderate(admin, beforeHide, 2, ReviewDecision.Hide, "Private information", ReviewViolation.Privacy)).Status);
        var afterHide = await Version();
        Assert.False(beforeHide.SequenceEqual(afterHide));
        Assert.DoesNotContain((await Public()).Items, r => r.Id == reviewId);
        Assert.Equal(baseline.Two, (await Public()).Summary.Two);
        Assert.Null(await PublicPhoto());
        Assert.Equal(200, (await Edit(owner, await Version(), 1)).Status);
        Assert.DoesNotContain((await Public()).Items, r => r.Id == reviewId);
        Assert.Equal(200, (await Moderate(admin, await Version(), 3, ReviewDecision.Restore, "Privacy resolved")).Status);
        Assert.Equal((byte)1, Assert.Single((await Public()).Items, r => r.Id == reviewId).Rating);
        Assert.Equal(baseline.One + 1, (await Public()).Summary.One);
        Assert.NotNull(await PublicPhoto());
        clock.UtcNow = now.AddDays(7);
        Assert.Equal(409, (await Edit(owner, await Version(), 5)).Status);
        await using (var scope = provider.CreateAsyncScope())
        {
            var lifecycle = scope.ServiceProvider.GetRequiredService<SqlReviewLifecycle>();
            Assert.Equal(200, (await lifecycle.Withdraw(owner, ReviewSource.Spa, id, await Version(), default)).Status);
        }
        Assert.DoesNotContain((await Public()).Items, r => r.Id == reviewId);
        Assert.Equal(409, (await Moderate(admin, await Version(), 3, ReviewDecision.Restore, "Restore")).Status);
        Assert.Null(await PublicPhoto());
        await using (var db = await fixture.CreateAppDbContextAsync())
        {
            Assert.Equal(3, await db.ReviewRevisions.CountAsync(r => r.GroomingReviewId == reviewId));
            Assert.Equal((byte)4, (await db.ReviewRevisions.SingleAsync(r => r.GroomingReviewId == reviewId && r.RevisionNumber == 1)).Rating);
        }
        clock.UtcNow = now.AddDays(15);
        Assert.Equal(created.ReviewId, (await Submit(owner, id, 5, "Retry")).ReviewId);
    }

    private sealed class ReviewClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
