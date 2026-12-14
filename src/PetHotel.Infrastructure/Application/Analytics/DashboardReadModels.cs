using PetHotel.Infrastructure.Application.Workspaces;

namespace PetHotel.Infrastructure.Application.Analytics;

public sealed record DashboardPet(Guid Id, string Name, string Species, Guid? PortraitId,
    bool ContactReady, DateOnly? VaccineExpiry, bool HasVaccination);
public sealed record ActiveCare(Guid Id, Guid PetId, string PetName, Guid? PortraitId, string Service,
    string State, DateTime? StartedAtUtc, DateTime? ExpectedAtUtc, string? Location,
    string? SharedUpdate, DateTime? UpdatedAtUtc);
public sealed record DashboardNotice(string Title, string Priority, DateTime AtUtc, bool Read);
public sealed record DashboardNoticePanel(int Unread, IReadOnlyList<DashboardNotice> Items)
{
    public static DashboardNoticePanel Empty { get; } = new(0, []);
}
public sealed record DashboardAction(string Title, string Detail, string Href, DateTime? DueAtUtc = null);
public sealed record DashboardOffer(string Code, string Name, string? RoomType, decimal Minimum, int Nights, DateTime ExpiresAtUtc)
{
    public decimal? Percent { get; init; }
    public decimal? Flat { get; init; }
    public decimal? Cap { get; init; }
    public bool AllowsHoliday { get; init; }
    public bool? AllowsPrograms { get; init; }
    public bool Automatic { get; init; }
}
public sealed record VoucherUse(Guid BookingId, string BookingCode, string Code, string Name, decimal Discount,
    string Status, DateTime RecordedAtUtc);
public sealed record CustomerVoucherPage(string Tab, int Page, bool More, IReadOnlyList<DashboardOffer> Offers,
    IReadOnlyList<VoucherUse> History);
public sealed record DashboardShift(DateTime StartsAtUtc, DateTime EndsAtUtc, bool Unavailable);
public sealed record StaffDayWork(DateOnly Date, int CareEntries, int Handoffs);
public sealed record CustomerDashboard(string Name, AnalyticsPeriod Period, DateOnly Today, IReadOnlyList<DashboardPet> Pets,
    IReadOnlyList<ActiveCare> CurrentCare, IReadOnlyList<DashboardAction> Actions, FinancialSummary Finances)
{
    public IReadOnlyList<DashboardAction> Upcoming { get; init; } = [];
    public IReadOnlyList<DashboardOffer> Offers { get; init; } = [];
    public IReadOnlyList<DashboardAction> Recent { get; init; } = [];
    public int? CompletedInPeriod { get; init; }
    public int? PetTotal { get; init; }
    public int? CareTotal { get; init; }
    public int? CompletedServices { get; init; }
    public DashboardNoticePanel Notices { get; init; } = DashboardNoticePanel.Empty;
}
public sealed record StaffTask(string Title, string Detail, string Href, string State, DateTime? AtUtc);

public sealed record StaffDashboard(string Name, DateOnly Date, IReadOnlyList<StaffTask> Timeline,
    IReadOnlyList<StaffTask> InProgress, IReadOnlyList<StaffTask> Support, int CareEntries, int CompletedHandoffs)
{
    public IReadOnlyList<DashboardShift> Shifts { get; init; } = [];
    public IReadOnlyList<StaffDayWork> Week { get; init; } = [];
    public int? ArrivalQueue { get; init; }
    public int? DepartureQueue { get; init; }
    public int? SpaQueue { get; init; }
    public int? CareTotal { get; init; }
    public int? UrgentCare { get; init; }
    public int? SupportTotal { get; init; }
    public int? UnreadSupport { get; init; }
    public DashboardNoticePanel Notices { get; init; } = DashboardNoticePanel.Empty;
}

public sealed record FinancialDay(DateOnly Date, string Service, string Method, decimal Received, decimal Refunded);
public sealed record FinancialSummary(decimal Delivered, decimal Addons, decimal Discount, decimal Received,
    decimal Refunded, decimal? Outstanding, decimal Pending, decimal RefundPending, int MissingSettlementTime,
    IReadOnlyList<FinancialDay> Daily)
{
    public decimal NetCash => Received - Refunded;
}
public sealed record ServiceStatus(string Service, string Status, int Count);
public sealed record ServiceCount(string Name, int Count);
public sealed record ServiceDemand(string Service, int Weekday, int Hour, int Count);
public sealed record UsageByRoomType(string Name, decimal OccupiedHours, int Rooms)
{
    public Guid TypeId { get; init; }
}
public sealed record RoomPlanDay(DateOnly Day, decimal Booked, decimal Occupied);
public sealed record RoomPlanType(Guid TypeId, decimal BookedHours, IReadOnlyList<RoomPlanDay> Days);
public sealed record RoomPlanSummary(decimal? BookedHours, int? MissingWindows, IReadOnlyList<RoomPlanDay> Days)
{
    public IReadOnlyList<RoomPlanType> Types { get; init; } = [];
}
public sealed record RoomCapacityDay(DateOnly Day, decimal OccupiedHours, decimal AvailableHours)
{
    public decimal? Percent => AvailableHours > 0 && OccupiedHours >= 0 && OccupiedHours <= AvailableHours
        ? 100m * OccupiedHours / AvailableHours : null;
}
public sealed record OccupancySummary(decimal? OccupiedHours, decimal? AvailableHours,
    IReadOnlyList<UsageByRoomType> Types)
{
    public RoomPlanSummary? Planned { get; init; }
    public IReadOnlyList<RoomCapacityDay> DailyCapacity { get; init; } = [];
    public DateTime? CoverageStartUtc { get; init; }
    public DateTime? CoverageEndUtc { get; init; }
    public decimal? MeasuredOccupiedHours { get; init; }
    public string? UnavailableReason { get; init; }
    public decimal? Percent => AvailableHours > 0
        ? 100 * (MeasuredOccupiedHours ?? OccupiedHours) / AvailableHours : null;
}
public sealed record SpaCapacitySummary(decimal? StaffHoursAvailable, decimal? HoursBooked,
    decimal? HoursUsed, decimal? Percent, string? UnavailableReason)
{
    public int StaffWithCapacity { get; init; }
}

public sealed record StarCount(int Rating, int Count, int Replied);
public sealed record ReviewTrend(DateOnly Date, string Service, int Count, decimal Average);
public sealed record QualitySummary(IReadOnlyList<StarCount> Stars, IReadOnlyList<ReviewTrend> Trend,
    int Hidden, int Withdrawn, int Reports, int LinkedSupport)
{
    public int Total => Stars.Sum(x => x.Count);
    public int Replied => Stars.Sum(x => x.Replied);
    public decimal? Average => Total == 0 ? null : (decimal)Stars.Sum(x => x.Rating * (long)x.Count) / Total;
}
public sealed record SupportActivityDay(DateOnly Date, int Created, int Ended, int Messages);
public sealed record SupportSummary(int New, int Resolved, int Open, int Unassigned, int HandedOff,
    int Messages, int ResponsesMeasured, int ResolutionsMeasured, decimal? ResponseMedian,
    decimal? ResponseAverage, decimal? ResolutionMedian, decimal? ResolutionAverage,
    IReadOnlyList<ServiceCount> Assigned)
{
    public IReadOnlyList<SupportActivityDay> Activity { get; init; } = [];
    public IReadOnlyList<ServiceCount> Channels { get; init; } = [];
}
public sealed record AdminDashboard(AnalyticsPeriod Period, string Service, DateTimeOffset CapturedAt,
    FinancialSummary Current, FinancialSummary Previous, IReadOnlyList<ServiceStatus> OrderStatus,
    IReadOnlyList<ServiceCount> PopularSpa, IReadOnlyList<ServiceDemand> Demand, OccupancySummary Occupancy,
    int Registered, int Served, int Returning, decimal? AverageStayHours, decimal? AverageGroomingMinutes,
    QualitySummary Quality, SupportSummary Support, int CareEntries, int Arrivals, int Departures,
    int OpenIncidents, int ResolvedIncidents)
{
    public OperatingTotals? Operating { get; init; }
    public SpaCapacitySummary? SpaCapacity { get; init; }
    public DashboardNoticePanel Notices { get; init; } = DashboardNoticePanel.Empty;
}

public sealed record CashLedgerRow(Guid OrderId, string Code, DateTime AtUtc, string Method, decimal Amount, bool Refund);
public sealed record CashLedgerPage(DateOnly Day, string Service, int Page, int Pages, int Total, IReadOnlyList<CashLedgerRow> Rows);

public interface IDashboardReader
{
    Task<CustomerDashboard?> Customer(WorkspaceActor actor, AnalyticsPeriod period, CancellationToken ct);
    Task<CustomerVoucherPage?> CustomerVouchers(WorkspaceActor actor, string tab, int page, CancellationToken ct) =>
        Task.FromResult<CustomerVoucherPage?>(null);
    Task<StaffDashboard?> Staff(WorkspaceActor actor, CancellationToken ct);
    Task<CashLedgerPage?> Ledger(WorkspaceActor actor, AnalyticsPeriod period, string service, int page, CancellationToken ct);
    Task<AdminDashboard?> Admin(WorkspaceActor actor, AnalyticsPeriod period, string service, CancellationToken ct);
    Task<IReadOnlyList<RoomCapacityDay>> RoomCapacityDays(WorkspaceActor actor, AnalyticsPeriod period, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<RoomCapacityDay>>([]);
}
