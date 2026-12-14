using PetHotel.Infrastructure.Domain;
using PetHotel.Web.Models.Grooming;

namespace PetHotel.Tests.Integration.Grooming;

public sealed class GroomingCustomerJourneyTests
{
    [Theory]
    [InlineData(GroomingStatus.Pending, 0)]
    [InlineData(GroomingStatus.Confirmed, 1)]
    [InlineData(GroomingStatus.CheckedIn, 2)]
    [InlineData(GroomingStatus.InProgress, 2)]
    [InlineData(GroomingStatus.ReadyForPickup, 3)]
    [InlineData(GroomingStatus.Completed, 4)]
    public void NormalProgressUsesOperationalState(GroomingStatus status, int step)
        => Assert.Equal(step, GroomingCustomerJourney.From(new() { Status = status }).Step);

    [Theory]
    [InlineData(GroomingStatus.Cancelled)]
    [InlineData(GroomingStatus.Rejected)]
    [InlineData(GroomingStatus.NoShow)]
    [InlineData(GroomingStatus.Interrupted)]
    public void ExceptionalStatesDoNotPretendToBeCompleted(GroomingStatus status)
        => Assert.Null(GroomingCustomerJourney.From(new() { Status = status }).Step);

    [Fact]
    public void LinkedSpaDoesNotAskForSeparatePaymentOrPickup()
    {
        var journey = GroomingCustomerJourney.From(new() { Status = GroomingStatus.ReadyForPickup, BookingAddonItemId = Guid.NewGuid() });
        Assert.Contains("kỳ lưu trú", journey.Message);
        Assert.DoesNotContain("hoàn tất thanh toán", journey.Message);
    }
}
