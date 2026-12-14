using PetHotel.Infrastructure.Application.Admin;

namespace PetHotel.Tests.Unit.Admin;

public sealed class StaffCodeCorrectionRulesTests
{
    [Theory]
    [InlineData(" STF-001 ", "STF-001")]
    [InlineData("CARE-001", "CARE-001")]
    [InlineData("nhân-viên-01", "nhân-viên-01")]
    [InlineData("1", "1")]
    public void ValidCodeIsTrimmedWithoutInventingFormat(string input, string expected) =>
        Assert.Equal(expected, StaffCodeCorrectionRules.NormalizeCode(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("code\nnew")]
    public void InvalidCodeIsRejected(string? input) =>
        Assert.Null(StaffCodeCorrectionRules.NormalizeCode(input));

    [Fact]
    public void MaximumCodeLengthIsExactly32()
    {
        Assert.NotNull(StaffCodeCorrectionRules.NormalizeCode(new string('S', 32)));
        Assert.Null(StaffCodeCorrectionRules.NormalizeCode(new string('S', 33)));
    }

    [Fact]
    public void ReasonIsRequiredAfterTrimWithTenToFiveHundredCharacters()
    {
        Assert.Null(StaffCodeCorrectionRules.NormalizeReason("         "));
        Assert.Null(StaffCodeCorrectionRules.NormalizeReason(new string('x', 9)));
        Assert.Equal(new string('x', 10), StaffCodeCorrectionRules.NormalizeReason(" " + new string('x', 10) + " "));
        Assert.NotNull(StaffCodeCorrectionRules.NormalizeReason(new string('x', 500)));
        Assert.Null(StaffCodeCorrectionRules.NormalizeReason(new string('x', 501)));
    }

    [Fact]
    public void OldCodeMustMatchExactlyAndIdenticalCodeIsNoOp()
    {
        Assert.False(StaffCodeCorrectionRules.IsStale("STF-001", "STF-001"));
        Assert.True(StaffCodeCorrectionRules.IsStale("STF-002", "STF-001"));
        Assert.True(StaffCodeCorrectionRules.IsStale("stf-001", "STF-001"));
        Assert.True(StaffCodeCorrectionRules.IsNoOp("STF-001", "STF-001"));
        Assert.False(StaffCodeCorrectionRules.IsNoOp("STF-001", "STF-002"));
    }
}
