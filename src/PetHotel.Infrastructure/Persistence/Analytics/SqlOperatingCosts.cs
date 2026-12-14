using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed class SqlOperatingCosts(AppDbContext db, SqlBusinessAdmin admin)
{
    private const int PageSize = 30;
    private DbSet<OperatingCost> Costs => db.Set<OperatingCost>();
    private DbSet<OperatingCostPayment> Payments => db.Set<OperatingCostPayment>();
    private DbSet<RecurringCostPlan> Plans => db.Set<RecurringCostPlan>();
    private DbSet<ClosedCostMonth> Closures => db.Set<ClosedCostMonth>();

    private IQueryable<OperatingCost> Occurred(AnalyticsPeriod period) => Costs.AsNoTracking()
        .Where(x => x.IncurredOn >= period.From && x.IncurredOn <= period.To);
    private Task<bool> Closed(DateOnly date, CancellationToken ct) =>
        Closures.AnyAsync(x => x.Month == OperatingCostRules.MonthOf(date), ct);
    private static bool ReferenceValid(string? text) =>
        InventoryRules.Clean(text, 500, true, true) && text!.Trim().Length >= 3;
    private bool DateValid(DateOnly day) => day.Year >= 2000 && day <= admin.Today;

    public async Task<CostRegister?> Read(WorkspaceActor actor, AnalyticsPeriod period, int page, CancellationToken ct)
    {
        if (!await admin.CanRead(actor, ct)) return null;
        var entries = Occurred(period);
        var rows = await entries.OrderByDescending(x => x.IncurredOn).ThenBy(x => x.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(x => new
            {
                Cost = x,
                Adjusted = x.Amount + (Costs.Where(a => a.AdjustsId == x.Id).Sum(a => (decimal?)a.Amount) ?? 0),
                Paid = Payments.Where(p => p.CostId == x.Id).Sum(p => (decimal?)p.Amount) ?? 0
            }).ToArrayAsync(ct);
        var plans = await Plans.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1).ToArrayAsync(ct);
        var closed = await Closures.AsNoTracking().Where(x => x.Month >= OperatingCostRules.MonthOf(period.From) &&
                x.Month <= OperatingCostRules.MonthOf(period.To)).OrderBy(x => x.Month).ToArrayAsync(ct);
        var months = closed.Select(month => new CostClosure(month.Month, month.ConfirmedAtUtc,
            JsonSerializer.Deserialize<PeriodCostWeights>(month.AllocationWeights), month.StaffMinutesReference)).ToArray();
        var incurred = await entries.SumAsync(x => x.Amount, ct);
        var paid = await Payments.AsNoTracking().Where(x => x.PaidOn >= period.From && x.PaidOn <= period.To).SumAsync(x => x.Amount, ct);
        return new(period, rows.Take(PageSize).Select(r => new CostRegisterRow(r.Cost, r.Adjusted, r.Paid,
                r.Cost.AdjustsId is null ? r.Adjusted - r.Paid : null)).ToArray(),
            plans.Take(PageSize).ToArray(), months, incurred, paid, page, rows.Length > PageSize || plans.Length > PageSize)
        {
            Promotions = await db.PromotionCodes.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
                .Select(x => new CostPromotion(x.Id, x.Code, x.Name)).Take(200).ToArrayAsync(ct)
        };
    }

    public async Task<CostDetail?> Detail(WorkspaceActor actor, Guid id, CancellationToken ct)
    {
        if (!await admin.CanRead(actor, ct)) throw new UnauthorizedAccessException();
        var row = await Costs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.AdjustsId == null, ct);
        if (row is null) return null;
        var adjustments = await Costs.AsNoTracking().Where(x => x.AdjustsId == id).OrderByDescending(x => x.IncurredOn)
            .ThenBy(x => x.Id).Take(200).ToArrayAsync(ct);
        var payments = await Payments.AsNoTracking().Where(x => x.CostId == id).OrderByDescending(x => x.PaidOn)
            .ThenBy(x => x.Id).Take(200).ToArrayAsync(ct);
        var total = row.Amount + await Costs.Where(x => x.AdjustsId == id).SumAsync(x => x.Amount, ct);
        var paid = await Payments.Where(x => x.CostId == id).SumAsync(x => x.Amount, ct);
        return new(row, adjustments, payments, total, paid);
    }

    public Task<InventoryResult> Record(WorkspaceActor actor, Guid id, DateOnly day, CostInput input, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (id == Guid.Empty || !DateValid(day) || !OperatingCostRules.Valid(input))
                return new(422, "Kiểm tra ngày phát sinh, thông tin khoản chi và cách phân bổ.");
            var previous = await Costs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (previous is not null)
                return previous.RecordedBy == actor.UserId ? new(303, Id: previous.Id) : new(409, "Yêu cầu này đã được sử dụng.");
            if (await Closed(day, ct)) return new(409, "Kỳ đã chốt. Chọn kỳ đang mở để ghi nhận.");
            if (input.PromotionCodeId is Guid promotion && !await db.PromotionCodes.AnyAsync(x => x.Id == promotion, ct))
                return new(422, "Không tìm thấy mã ưu đãi đã chọn.");
            Add(actor, id, day, input);
            return new(303, Id: id);
        }, ct);

    public Task<InventoryResult> Adjust(WorkspaceActor actor, Guid id, Guid costId, DateOnly day, decimal change, string? reason, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (id == Guid.Empty || !DateValid(day) || change is < -OperatingCostRules.MaxEntryAmount or > OperatingCostRules.MaxEntryAmount ||
                change == 0 || decimal.Truncate(change) != change || !ReferenceValid(reason) || reason!.Trim().Length < 10)
                return new(422, "Nhập số tiền điều chỉnh khác 0 và lý do từ 10 ký tự.");
            var previous = await Costs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (previous is not null)
                return previous.AdjustsId == costId && previous.RecordedBy == actor.UserId
                    ? new(303, Id: costId) : new(409, "Yêu cầu này đã được sử dụng.");
            var root = await Costs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == costId && x.AdjustsId == null, ct);
            if (root is null) return new(404);
            if (day < root.IncurredOn || await Closed(day, ct))
                return new(409, "Chọn ngày từ ngày phát sinh và thuộc kỳ đang mở.");
            var adjusted = root.Amount + await Costs.Where(x => x.AdjustsId == costId).SumAsync(x => x.Amount, ct) + change;
            var paid = await Payments.Where(x => x.CostId == costId).SumAsync(x => x.Amount, ct);
            if (adjusted < paid || adjusted < 0 || adjusted > OperatingCostRules.MaxEntryAmount)
                return new(409, "Số tiền sau điều chỉnh phải đủ bù khoản đã thanh toán và nằm trong giới hạn.");
            Add(actor, id, day, new(root.Name, reason, root.Category, root.Behavior, root.Service, root.Driver, change)
            { PromotionCodeId = root.PromotionCodeId }, adjustment: costId);
            return new(303, Id: costId);
        }, ct);

    public Task<InventoryResult> Pay(WorkspaceActor actor, Guid id, Guid costId, DateOnly day, decimal amount, string? reference, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (id == Guid.Empty || !DateValid(day) || !OperatingCostRules.ValidAmount(amount) || !ReferenceValid(reference))
                return new(422, "Kiểm tra số tiền, ngày thanh toán và căn cứ thanh toán.");
            var previous = await Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (previous is not null)
                return previous.CostId == costId && previous.RecordedBy == actor.UserId
                    ? new(303, Id: costId) : new(409, "Yêu cầu này đã được sử dụng.");
            var root = await Costs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == costId && x.AdjustsId == null, ct);
            if (root is null) return new(404);
            if (day < root.IncurredOn || await Closed(day, ct))
                return new(409, "Ngày trả tiền phải nằm trong kỳ đang mở, từ ngày phát sinh khoản chi.");
            var adjusted = root.Amount + await Costs.Where(x => x.AdjustsId == costId).SumAsync(x => x.Amount, ct);
            var paid = await Payments.Where(x => x.CostId == costId).SumAsync(x => x.Amount, ct);
            if (amount > adjusted - paid) return new(409, "Số tiền lớn hơn khoản còn phải trả.");
            Payments.Add(new OperatingCostPayment
            {
                Id = id, CostId = costId, PaidOn = day, Amount = amount, Reference = reference!.Trim(),
                RecordedAtUtc = admin.UtcNow, RecordedBy = actor.UserId
            });
            admin.Audit(actor, "OPERATING_COST_PAID", nameof(OperatingCost), costId, "Ghi nhận khoản đã chi trả.");
            return new(303, Id: costId);
        }, ct);

    public Task<InventoryResult> Plan(WorkspaceActor actor, Guid id, DateOnly first, DateOnly last, int dueDay,
        CostInput input, CancellationToken ct) => admin.Write(actor, async () =>
        {
            if (id == Guid.Empty || first.Year < 2000 || first.Day != 1 || last.Day != 1 || first > last ||
                first > admin.Today.AddYears(5) || last > first.AddYears(5) || dueDay is < 1 or > 31 ||
                input.PromotionCodeId.HasValue || !OperatingCostRules.Valid(input))
                return new(422, "Chọn kỳ theo tháng, ngày phát sinh và cách phân bổ hợp lệ.");
            var previous = await Plans.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (previous is not null)
                return previous.CreatedBy == actor.UserId ? new(303, Id: id) : new(409, "Yêu cầu này đã được sử dụng.");
            if (await Plans.AnyAsync(x => x.Reference == input.Reference.Trim() && x.FirstMonth <= last && x.LastMonth >= first, ct))
                return new(409, "Căn cứ này đã có khoản định kỳ trong một phần của kỳ chọn.");
            Plans.Add(new RecurringCostPlan
            {
                Id = id, Name = input.Name.Trim(), Reference = input.Reference.Trim(), FirstMonth = first, LastMonth = last,
                DueDay = dueDay, Category = input.Category, Behavior = input.Behavior, Service = input.Service,
                Driver = input.Driver, Amount = input.Amount, CreatedAtUtc = admin.UtcNow, CreatedBy = actor.UserId
            });
            admin.Audit(actor, "OPERATING_COST_PLAN", nameof(RecurringCostPlan), id, "Lập khoản chi định kỳ.");
            return new(303, Id: id);
        }, ct);

    private Task<RecurringCostPlan[]> Missing(DateOnly month, CancellationToken ct) =>
        Plans.AsNoTracking().Where(p => p.FirstMonth <= month && p.LastMonth >= month &&
            !Costs.Any(c => c.PlanId == p.Id && c.OccurrenceMonth == month)).OrderBy(p => p.Id).Take(501).ToArrayAsync(ct);

    public Task<InventoryResult> Generate(WorkspaceActor actor, DateOnly month, CancellationToken ct) =>
        admin.Write(actor, async () =>
        {
            if (!DateValid(month) || month.Day != 1) return new(422, "Chọn tháng đã bắt đầu.");
            if (await Closed(month, ct)) return new(409, "Kỳ đã chốt.");
            var plans = await Missing(month, ct);
            if (plans.Length > 500) return new(409, "Kỳ có quá nhiều khoản chi định kỳ. Hãy kiểm tra lại danh sách.");
            foreach (var plan in plans)
            {
                var date = OperatingCostRules.OccurrenceDate(month, plan.DueDay);
                if (date <= admin.Today)
                    Add(actor, Guid.NewGuid(), date, new(plan.Name, plan.Reference, plan.Category, plan.Behavior,
                        plan.Service, plan.Driver, plan.Amount), plan: plan.Id);
            }
            return new(303);
        }, ct);

    public Task<InventoryResult> Close(WorkspaceActor actor, DateOnly month, bool confirmed, CancellationToken ct,
        StaffAllocationBasis? staff = null) =>
        admin.Write(actor, async () =>
        {
            if (!confirmed || month.Year < 2000 || month.Day != 1 || month >= OperatingCostRules.MonthOf(admin.Today))
                return new(422, "Chọn tháng đã kết thúc và xác nhận các khoản chi đã được ghi đầy đủ.");
            if (staff is not null && (staff.StayMinutes is < 0 or > 10_000_000 || staff.SpaMinutes is < 0 or > 10_000_000 ||
                staff.StayMinutes + staff.SpaMinutes == 0 || !ReferenceValid(staff.Reference)))
                return new(422, "Nhập số phút làm việc của hai nhóm cùng căn cứ chấm công.");
            if (await Closed(month, ct)) return new(303);
            if ((await Missing(month, ct)).Length > 0) return new(409, "Ghi nhận đủ khoản chi định kỳ trước khi chốt tháng.");
            var weights = await CostAllocationWeights.Measure(db, month, ct);
            if (staff is not null) weights = weights with { StaffMinutes = new(staff.StayMinutes, staff.SpaMinutes) };
            Closures.Add(new ClosedCostMonth
            {
                Month = month, AllocationWeights = JsonSerializer.Serialize(weights), ConfirmedBy = actor.UserId, ConfirmedAtUtc = admin.UtcNow,
                StaffMinutesReference = staff?.Reference.Trim()
            });
            admin.Audit(actor, "OPERATING_COST_CLOSE", nameof(ClosedCostMonth), Guid.Empty, $"Chốt chi phí tháng {month:MM/yyyy}.");
            return new(303);
        }, ct);

    private void Add(WorkspaceActor actor, Guid id, DateOnly day, CostInput input, Guid? adjustment = null, Guid? plan = null)
    {
        Costs.Add(new OperatingCost
        {
            Id = id, IncurredOn = day, Name = input.Name.Trim(), Reference = input.Reference.Trim(),
            Category = input.Category, Behavior = input.Behavior, Service = input.Service, Driver = input.Driver, Amount = input.Amount,
            AdjustsId = adjustment, PlanId = plan, OccurrenceMonth = plan.HasValue ? OperatingCostRules.MonthOf(day) : null,
            PromotionCodeId = input.PromotionCodeId,
            RecordedBy = actor.UserId, RecordedAtUtc = admin.UtcNow
        });
        admin.Audit(actor, adjustment.HasValue ? "OPERATING_COST_ADJUST" : "OPERATING_COST_RECORD", nameof(OperatingCost), id,
            adjustment.HasValue ? "Ghi nhận điều chỉnh khoản chi." : "Ghi nhận khoản chi.", adjustment.HasValue ? input.Reference.Trim() : null);
    }
}
