using PetHotel.Infrastructure.Application.Reviews;
using Xunit;

namespace PetHotel.Tests.Unit.Reviews;
public sealed class ReviewInvitationRulesTests
{
    [Theory]
    [InlineData(-1, 0, false, 0)]
    [InlineData(0, 0, false, 1)]
    [InlineData(2, 1, false, 0)]
    [InlineData(3, 1, false, 2)]
    [InlineData(12, 0, false, 3)]
    [InlineData(12, 2, false, 3)]
    [InlineData(14, 0, false, 0)]
    [InlineData(5, 1, true, 0)]
    public void DueStageSkipsMissedStagesAndHonorsExpiry(int days, int stage, bool stopped, int expected)
    {
        var eligible = new DateTime(2026, 11, 26, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, ReviewInvitationRules.DueStage(eligible, eligible.AddDays(days), stage, stopped));
    }
}
