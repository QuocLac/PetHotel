using PetHotel.Infrastructure.Application.Analytics;

namespace PetHotel.Tests.Unit.Analytics;

public sealed class AnalyticsRulesTests
{
    [Fact]
    public void MonthAndYearBoundariesUseVietnamMidnightAndEqualLengthPredecessor()
    {
        var today = new DateOnly(2026, 1, 2);
        Assert.True(AnalyticsPeriod.TryCreate(new(2025, 12, 31), today, today, out var period));
        Assert.Equal(new DateTime(2025, 12, 30, 17, 0, 0, DateTimeKind.Utc), period.StartUtc);
        Assert.Equal(new DateTime(2026, 1, 2, 17, 0, 0, DateTimeKind.Utc), period.EndUtc);
        Assert.Equal(period.Days, period.Previous.Days);
        Assert.Equal(period.StartUtc, period.Previous.EndUtc);
        Assert.False(AnalyticsPeriod.TryCreate(today, today.AddDays(1), today, out _));
        Assert.False(AnalyticsPeriod.TryCreate(today.AddDays(-366), today, today, out _));
        Assert.False(AnalyticsPeriod.TryCreate(today, today.AddDays(-1), today, out _));
    }

    [Fact]
    public void RoomHoursClipBoundaryAndMergePetsOnlyWithinSameRoom()
    {
        var start = new DateTime(2026, 2, 28, 17, 0, 0, DateTimeKind.Utc);
        var room = Guid.NewGuid();
        var otherRoom = Guid.NewGuid();
        var type = Guid.NewGuid();
        RoomUse[] stays =
        [
            new(room, type, start.AddHours(-4), start.AddHours(4)),
            new(room, type, start.AddHours(3), start.AddHours(6)),
            new(room, type, start.AddHours(5), start.AddHours(5.5)),
            new(otherRoom, type, start.AddHours(3), start.AddHours(12)),
            new(otherRoom, type, start.AddHours(9), start.AddHours(16))
        ];
        Assert.Equal(11m, RoomUsage.Hours(stays, start, start.AddHours(8)));
        Assert.Equal(0m, RoomUsage.Hours(stays, start, start));
    }

    [Fact]
    public void CapacityUsesActualRoomTransitionsAndDoesNotMultiplySharedRoomHours()
    {
        var start = new DateTime(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var type = Guid.NewGuid();
        CapacityChange[] history =
        [
            new(1, a, start.AddHours(-1), true),
            new(2, b, start.AddHours(2), true),
            new(3, a, start.AddHours(4), false),
            new(4, a, start.AddHours(6), true),
            new(5, b, start.AddHours(7), false)
        ];
        RoomUse[] stays = [new(a, type, start, start.AddHours(3)),
            new(a, type, start.AddHours(1), start.AddHours(4)),
            new(b, type, start.AddHours(3), start.AddHours(7))];
        var measured = RoomCapacity.Measure(history, stays, start, start.AddHours(8));
        Assert.Equal(11m, measured.AvailableHours);
        Assert.Equal(8m, measured.OccupiedHours);
        Assert.True(measured.Consistent);
        var bad = RoomCapacity.Measure(history, [new(a, type, start.AddHours(4), start.AddHours(5))], start, start.AddHours(8));
        Assert.False(bad.Consistent);
        var before = RoomCapacity.Measure(history, [], start.AddHours(-4), start.AddHours(-2));
        Assert.Equal(0m, before.AvailableHours);
    }

    [Fact]
    public void PartialCapacityUsesMeasuredNumeratorRatherThanFullPeriodHours()
    {
        var summary = new OccupancySummary(100, 20, []) { MeasuredOccupiedHours = 5 };
        Assert.Equal(25m, summary.Percent);
        Assert.Null(new OccupancySummary(100, null, []).Percent);
    }

    [Fact]
    public void ChangeAndTimingReturnUnknownForMissingBaselineRatherThanInventingZero()
    {
        Assert.Null(AnalyticsPeriod.ChangePercent(180, 0));
        Assert.Equal(-25m, AnalyticsPeriod.ChangePercent(75, 100));
        Assert.Equal(50m, AnalyticsPeriod.ChangePercent(-50, -100));
        Assert.Null(AnalyticsPeriod.Median([]));
        Assert.Equal(7m, AnalyticsPeriod.Median([1m, 5m, 9m, 72m]));
    }

    [Fact]
    public void WeightedStarsAndCashExcludeOtherTotalsFromTheirDenominators()
    {
        var quality = new QualitySummary([new(1, 3, 1), new(5, 1, 1)], [], 5, 8, 2, 1);
        Assert.Equal(4, quality.Total);
        Assert.Equal(2, quality.Replied);
        Assert.Equal(2m, quality.Average);
        var finances = new FinancialSummary(850, 60, 25, 650, 150, 50, 35, 30, 0, []);
        Assert.Equal(500, finances.NetCash);
    }
}
