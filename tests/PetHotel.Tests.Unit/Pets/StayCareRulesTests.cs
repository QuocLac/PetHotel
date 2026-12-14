using PetHotel.Infrastructure.Application.Pets;

namespace PetHotel.Tests.Unit.Pets;

public sealed class StayCareRulesTests
{
    [Theory]
    [InlineData("OPEN", "CALL_OWNER", "CONTACTING_OWNER")]
    [InlineData("IN_TREATMENT", "CALL_EMERGENCY_CONTACT", "IN_TREATMENT")]
    [InlineData("CONTACTING_OWNER", "VET_TRANSFER", "IN_TREATMENT")]
    [InlineData("IN_TREATMENT", "RESOLVE", "RESOLVED")]
    public void IncidentActionsPreserveProgress(string before, string action, string after) =>
        Assert.Equal(after, StayCareRules.NextIncidentStatus(before, action));

    [Theory]
    [InlineData(7, 59, false)]
    [InlineData(8, 0, true)]
    [InlineData(8, 30, true)]
    [InlineData(9, 1, false)]
    public void StaffTimeUsesVietnamClockAndCannotPredateIntake(int hour, int minute, bool valid)
    {
        var now = new DateTimeOffset(2026, 11, 22, 2, 0, 0, TimeSpan.Zero);
        var local = new DateTime(2026, 11, 22, hour, minute, 0);
        var result = StayCareRules.EventTime(local, now, now.AddHours(-1).UtcDateTime);
        Assert.Equal(valid, result.HasValue);
        if (result is DateTime utc) Assert.Equal(local.AddHours(-7), utc);
    }

    [Fact]
    public void DefaultTimeIsServerTimeAndInvalidCalendarDoesNotThrow()
    {
        var now = new DateTimeOffset(2026, 11, 22, 2, 0, 0, TimeSpan.Zero);
        Assert.Equal(now.UtcDateTime, StayCareRules.EventTime(null, now, now.AddHours(-1).UtcDateTime));
        Assert.Null(StayCareRules.EventTime(DateTime.MinValue, now, now.AddHours(-1).UtcDateTime));
    }
}
