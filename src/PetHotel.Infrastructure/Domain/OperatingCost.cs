namespace PetHotel.Infrastructure.Domain;

public enum CostCategory { Staffing, StaySupplies, SpaSupplies, Rent, Utilities, Maintenance, Marketing, TransactionFees, Other }
public enum CostBehavior { Fixed, Variable }
public enum CostService { Shared, Stay, Spa }
public enum CostDriver { Direct, Revenue, Services, ServiceMinutes, StaffMinutes }

public sealed class OperatingCost
{
    public Guid Id { get; set; }
    public Guid? PlanId { get; set; }
    public Guid? AdjustsId { get; set; }
    public Guid? PromotionCodeId { get; set; }
    public DateOnly? OccurrenceMonth { get; set; }
    public DateOnly IncurredOn { get; set; }
    public string Name { get; set; } = "";
    public string Reference { get; set; } = "";
    public CostCategory Category { get; set; }
    public CostBehavior Behavior { get; set; }
    public CostService Service { get; set; }
    public CostDriver Driver { get; set; }
    public decimal Amount { get; set; }
    public Guid RecordedBy { get; set; }
    public DateTime RecordedAtUtc { get; set; }
}

public sealed class OperatingCostPayment
{
    public Guid Id { get; set; }
    public Guid CostId { get; set; }
    public DateOnly PaidOn { get; set; }
    public decimal Amount { get; set; }
    public string Reference { get; set; } = "";
    public Guid RecordedBy { get; set; }
    public DateTime RecordedAtUtc { get; set; }
}

public sealed class RecurringCostPlan
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Reference { get; set; } = "";
    public DateOnly FirstMonth { get; set; }
    public DateOnly LastMonth { get; set; }
    public int DueDay { get; set; }
    public CostCategory Category { get; set; }
    public CostBehavior Behavior { get; set; }
    public CostService Service { get; set; }
    public CostDriver Driver { get; set; }
    public decimal Amount { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class ClosedCostMonth
{
    public DateOnly Month { get; set; }
    public Guid ConfirmedBy { get; set; }
    public DateTime ConfirmedAtUtc { get; set; }
    public string AllocationWeights { get; set; } = "";
    public string? StaffMinutesReference { get; set; }
}
