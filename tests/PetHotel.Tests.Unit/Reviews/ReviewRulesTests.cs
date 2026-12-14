using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Unit.Reviews;

public sealed class ReviewRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 10, 0, 0, DateTimeKind.Utc);

    private static Booking CompletedBooking() => new()
    {
        Id = Guid.NewGuid(), CustomerId = Guid.NewGuid(), BookingStatus = "CHECKED_OUT",
        ActualCheckOutAtUtc = Now, PaymentStatus = "UNPAID"
    };

    private static BookingPetItem Item(Booking booking, string status = "CHECKED_OUT") => new()
    {
        Id = Guid.NewGuid(), BookingId = booking.Id, CustomerId = booking.CustomerId, StayItemStatus = status
    };

    private static StayRecord Stay(BookingPetItem item) => new()
    {
        BookingPetItemId = item.Id, StayStatus = "CHECKED_OUT",
        CheckedInAtUtc = Now.AddDays(-1), CheckedOutAtUtc = Now
    };

    private static GroomingAppointment Appointment() => new()
    {
        CustomerId = Guid.NewGuid(), Status = GroomingStatus.Completed,
        CheckedInAtUtc = Now.AddHours(-2), StartedAtUtc = Now.AddHours(-1),
        WorkEndedAtUtc = Now.AddMinutes(-15), HandedOverAtUtc = Now,
        Lines = [new() { Status = GroomingLineStatus.Completed }]
    };

    [Fact]
    public void FinalStayHandoverRequiresActualServiceAndEveryPetReturned()
    {
        var booking = CompletedBooking();
        var first = Item(booking);
        var second = Item(booking, "CHECKED_IN");
        Assert.Null(ReviewRules.StayEligibleAt(booking, [first, second], [Stay(first)], false));
        second.StayItemStatus = "CHECKED_OUT";
        Assert.Null(ReviewRules.StayEligibleAt(booking, [first, second], [Stay(first)], false));
        Assert.Null(ReviewRules.StayEligibleAt(booking, [first, second], [Stay(first), Stay(second)], true));
        Assert.Equal(Now, ReviewRules.StayEligibleAt(booking, [first, second], [Stay(first), Stay(second)], false));
    }

    [Fact]
    public void CancelledPetDoesNotBlockActualCompletedStayButCancelledOnlyIsNotEligible()
    {
        var booking = CompletedBooking();
        var served = Item(booking);
        var cancelled = Item(booking, "CANCELLED");
        Assert.Equal(Now, ReviewRules.StayEligibleAt(booking, [served, cancelled], [Stay(served)], false));
        Assert.Null(ReviewRules.StayEligibleAt(booking, [cancelled], [], false));
        booking.BookingStatus = "CANCELLED";
        Assert.Null(ReviewRules.StayEligibleAt(booking, [served], [Stay(served)], false));
    }

    [Fact]
    public void UnrelatedStayEvidenceDoesNotOpenEligibility()
    {
        var booking = CompletedBooking();
        var served = Item(booking);
        var other = Item(CompletedBooking());
        Assert.Null(ReviewRules.StayEligibleAt(booking, [served], [Stay(other)], false));
    }

    [Fact]
    public void SpaRequiresRealWorkAndHandover()
    {
        var a = Appointment();
        Assert.Equal(Now, ReviewRules.GroomingEligibleAt(a, null, null));
        a.Status = GroomingStatus.ReadyForPickup;
        Assert.Null(ReviewRules.GroomingEligibleAt(a, null, null));
        a.Status = GroomingStatus.Interrupted;
        a.StartedAtUtc = null;
        a.Lines.Clear();
        Assert.Null(ReviewRules.GroomingEligibleAt(a, null, null));
        a.StartedAtUtc = Now.AddHours(-1);
        a.Events.Add(new() { Kind = GroomingEventKind.Started, OccurredAtUtc = a.StartedAtUtc.Value });
        Assert.Equal(Now, ReviewRules.GroomingEligibleAt(a, null, null));
        a.HandedOverAtUtc = null;
        Assert.Null(ReviewRules.GroomingEligibleAt(a, null, null));
    }

    [Fact]
    public void LinkedSpaWaitsForFinalCustomerHandover()
    {
        var a = Appointment();
        var b = CompletedBooking();
        b.CustomerId = a.CustomerId;
        b.ActualCheckOutAtUtc = Now.AddDays(1);
        a.BookingPetItemId = Guid.NewGuid();
        a.BookingAddonItemId = Guid.NewGuid();
        Assert.Null(ReviewRules.GroomingEligibleAt(a, null, null));
        Assert.Null(ReviewRules.GroomingEligibleAt(a, b, null));
        Assert.Equal(b.ActualCheckOutAtUtc, ReviewRules.GroomingEligibleAt(a, b, b.ActualCheckOutAtUtc));
        b.CustomerId = Guid.NewGuid();
        Assert.Null(ReviewRules.GroomingEligibleAt(a, b, b.ActualCheckOutAtUtc));
    }

    [Fact]
    public void SubmissionAndEditingWindowsAreHalfOpen()
    {
        Assert.False(ReviewRules.Evaluate(Now, false, Now.AddTicks(-1)).CanSubmit);
        Assert.True(ReviewRules.Evaluate(Now, false, Now).CanSubmit);
        Assert.True(ReviewRules.Evaluate(Now, false, Now.AddDays(14).AddTicks(-1)).CanSubmit);
        Assert.Equal(ReviewEligibilityState.Expired, ReviewRules.Evaluate(Now, false, Now.AddDays(14)).State);
        Assert.Equal(ReviewEligibilityState.Submitted, ReviewRules.Evaluate(Now, true, Now.AddDays(20)).State);
        Assert.True(ReviewRules.CanEdit(Now, Now.AddDays(7).AddTicks(-1), false));
        Assert.False(ReviewRules.CanEdit(Now, Now.AddDays(7), false));
        Assert.False(ReviewRules.CanEdit(Now, Now, true));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void RatingBoundaries(int value, bool valid) => Assert.Equal(valid, ReviewRules.ValidRating(value));

    [Fact]
    public void CommentIsOptionalAndTrimmed()
    {
        Assert.True(ReviewRules.ValidComment(null));
        Assert.Equal("", ReviewRules.NormalizeComment("  "));
        Assert.True(ReviewRules.ValidComment(new string('a', 1500)));
        Assert.False(ReviewRules.ValidComment(new string('a', 1501)));
    }

    [Fact]
    public void RatingSummaryIsWeightedAndEmptyIsNotFiveStars()
    {
        var empty = ReviewRatingSummary.FromRatings([]);
        Assert.Null(empty.Average);
        Assert.Null(empty.Percentage(5));
        var summary = ReviewRatingSummary.FromRatings([5, 5, 5, 1]);
        Assert.Equal(4, summary.Count);
        Assert.Equal(4m, summary.Average);
        Assert.Equal(75m, summary.Percentage(5));
        Assert.Equal(25m, summary.Percentage(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReviewRatingSummary.FromRatings([6]));
    }
}
