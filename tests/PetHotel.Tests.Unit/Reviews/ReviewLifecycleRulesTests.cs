using PetHotel.Infrastructure.Application.Reviews;
using Xunit;
using static PetHotel.Infrastructure.Application.Reviews.ReviewLifecycleRules;

namespace PetHotel.Tests.Unit.Reviews;

public sealed class ReviewLifecycleRulesTests
{
    [Theory]
    [InlineData(1, 1, PublicStatus, false, true, true)]
    [InlineData(2, 1, PublicStatus, false, true, false)]
    [InlineData(2, 2, PublicStatus, false, false, false)]
    [InlineData(2, 2, Hidden, false, false, true)]
    [InlineData(2, 2, Hidden, true, false, false)]
    [InlineData(0, 0, Pending, false, true, false)]
    public void VisibilityRequiresCurrentVersionAndValidState(int latest, int expected, string status,
        bool withdrawn, bool hide, bool allowed) =>
        Assert.Equal(allowed, CanChangeVisibility(latest, expected, status, withdrawn, hide));

    [Theory]
    [InlineData(Hidden, true)]
    [InlineData(PublicStatus, false)]
    [InlineData(Pending, false)]
    public void OnlyExplicitlyHiddenReviewRemainsHiddenAfterEdit(string status, bool expected) =>
        Assert.Equal(expected, IsHiddenAfterEdit(status));

    [Fact]
    public void ReasonsAndTitlesRespectStorageLimits()
    {
        Assert.False(ValidReason("   "));
        Assert.False(ValidReason(new string('a', 501)));
        Assert.True(ValidReason(new string('a', 500)));
        Assert.True(ValidTitle(null));
        Assert.False(ValidTitle(new string('a', 151)));
    }
}
