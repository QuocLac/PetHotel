using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Unit.Analytics;

public sealed class OperatingCostTests
{
    [Theory]
    [InlineData(101, 51, 50)]
    [InlineData(-101, -51, -50)]
    [InlineData(100, 50, 50)]
    public void SplitPreservesVndAndSignedAdjustments(int amount, int stay, int spa)
    {
        var split = OperatingCostRules.Allocate(amount, CostService.Shared, new(1, 1));
        Assert.Equal(new CostSplit(stay, spa, 0), split);
        Assert.Equal(amount, split.Stay + split.Spa + split.Unallocated);
    }

    [Fact]
    public void MissingBasisDoesNotAssignSharedCostAndLastDayWorksAcrossLeapYears()
    {
        Assert.Equal(new CostSplit(0, 0, 300), OperatingCostRules.Allocate(300, CostService.Shared, new(0, 0)));
        Assert.Equal(new CostSplit(0, 300, 0), OperatingCostRules.Allocate(300, CostService.Spa, new(0, 0)));
        Assert.Equal(new DateOnly(2028, 2, 29), OperatingCostRules.OccurrenceDate(new(2028, 2, 1), 31));
        Assert.Equal(new DateOnly(2027, 2, 28), OperatingCostRules.OccurrenceDate(new(2027, 2, 1), 31));
        Assert.False(OperatingCostRules.Valid(new("Tiền điện", "Hóa đơn điện tháng 11", CostCategory.Utilities,
            CostBehavior.Variable, CostService.Shared, CostDriver.Direct, 100_000)));
    }

    [Fact]
    public void PriceCapacityOnlyPairsComparableDaysAndWeightedNightPrice()
    {
        var first = new DateOnly(2026, 11, 1);
        var points = RoomPriceCapacityRules.Pair(
            [new(first, 450_000, 2), new(first.AddDays(1), 0, 1), new(first.AddDays(2), 1, 0), new(first.AddDays(4), 100, 1)],
            [new(first, 12, 24), new(first.AddDays(1), 0, 24), new(first.AddDays(2), 5, 24), new(first.AddDays(4), 25, 24)]);
        Assert.Equal(2, points.Count);
        Assert.Equal(225_000m, points[0].AveragePrice);
        Assert.Equal(50m, points[0].Percent);
        Assert.Equal(0m, points[1].AveragePrice);
        Assert.Equal(0m, points[1].Percent);
    }

    [Fact]
    public void RetentionUsesOriginalCohortSizeAndDistinguishesUnobservedMonths()
    {
        var jan = new DateOnly(2026, 1, 1);
        var feb = jan.AddMonths(1);
        var mar = feb.AddMonths(1);
        var result = Assert.IsType<CohortRetention>(RetentionRules.Build(jan, mar.AddDays(20), mar.AddDays(20),
            [new(jan, jan, 10), new(jan, feb, 4), new(feb, feb, 5)]));
        Assert.Equal(2, result.Months);
        Assert.Equal(10, result.Rows[0].Customers);
        Assert.Equal(40m, result.Rows[0].Cells[1].Percent);
        Assert.Null(result.Rows[1].Cells[1].Percent);
        var zero = Assert.IsType<CohortRetention>(RetentionRules.Build(jan, mar.AddDays(-1), mar,
            [new(jan, jan, 10)]));
        Assert.Equal(0m, zero.Rows[0].Cells[1].Percent);
        Assert.Null(RetentionRules.Build(jan.AddDays(1), feb.AddDays(5), feb.AddDays(5), []));
    }

    [Fact]
    public void AdjustmentOnlyDaysRemainTraceableAndTruncatedProfitIsUnavailable()
    {
        var date = new DateOnly(2026, 11, 30);
        Assert.True(AnalyticsPeriod.TryCreate(date, date, date, out var period));
        var adjustment = new OperatingDay(date, 0, -100, -100, 0, 0, 0, true);
        var zeroAdjustment = new OperatingDay(date, 0, 0, 0, 0, 0, 0, true) { HasRecognizedEntries = true };
        Assert.True(adjustment.HasOrderDetail);
        Assert.True(zeroAdjustment.HasOrderDetail);
        Assert.False((zeroAdjustment with { HasRecognizedEntries = false }).HasOrderDetail);
        var truncated = new OperatingTotals(period, [adjustment], true, true, [], 0) { ExpenseLimitReached = true };
        Assert.Null(truncated.Profit);
        Assert.Null(truncated.Contribution);
    }

    [Fact]
    public void ProfitStaysUnavailableUntilCoverageAndPeriodVarianceReconciles()
    {
        var date = new DateOnly(2026, 11, 30);
        Assert.True(AnalyticsPeriod.TryCreate(date, date, date, out var period));
        var days = new OperatingDay[] { new(date, 7, 740, 720, 310, 200, 0, true) };
        var current = new OperatingTotals(period, days, true, true, [], 100);
        Assert.Equal(20, current.Discount);
        Assert.Equal(410, current.Profit);
        Assert.Equal(520, current.Contribution);
        Assert.Null((current with { CostsComplete = false }).Profit);
        Assert.Null((current with { AllocationComplete = false }).Margin);
        Assert.Null(OperatingCostRules.Margin(200, 0));
        var before = current with { Days = [new(date, 4, 500, 493, 110, 90, 0, true)] };
        var change = Assert.IsType<BusinessVariance>(BusinessVariance.Between(before, current));
        Assert.Equal(current.Revenue, before.Revenue + change.Volume + change.AverageValue);
        Assert.Null(BusinessVariance.Between(before with { Days = [] }, current));
    }
}
