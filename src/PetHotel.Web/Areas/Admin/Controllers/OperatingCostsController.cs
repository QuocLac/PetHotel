using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Persistence.Analytics;
using PetHotel.Web.Areas.Admin.Models.Business;
using PetHotel.Web.Models.Analytics;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Route("Admin/OperatingCosts"), RequestSizeLimit(32_000)]
public sealed class OperatingCostsController(SqlOperatingCosts costs, TimeProvider clock) : BusinessWorkspaceController
{
    private const string Home = "/Admin/OperatingCosts";
    private DateOnly Today => AnalyticsPeriod.HotelDate(clock.GetUtcNow());

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] DashboardFilter filter, CancellationToken ct, int page = 1)
    {
        if (!ModelState.IsValid || page is < 1 or > 500 || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var result = await costs.Read(Actor, period, page, ct);
        return result is null ? Forbid() : View(new OperatingCostPage(result, Today));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        try
        {
            var detail = await costs.Detail(Actor, id, ct);
            return detail is null ? NotFound() : View(new OperatingCostDetailPage(detail, Today));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("Record")]
    public async Task<IActionResult> Record([FromForm] OperatingCostForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return InvalidForm(Home);
        var result = await costs.Record(Actor, form.RequestId, form.IncurredOn, form.ToInput(), ct);
        return AfterWrite(result, "Đã ghi nhận khoản chi.", result.Success ? $"{Home}/{result.Id}" : Home);
    }

    [HttpPost("{id:guid}/Adjust")]
    public async Task<IActionResult> Adjust(Guid id, [FromForm] Guid requestId, [FromForm] DateOnly day,
        [FromForm] string? amount, [FromForm] string? reason, CancellationToken ct)
    {
        if (!ModelState.IsValid || !InvariantDecimalBinder.TryParse(amount, out var value)) return InvalidForm($"{Home}/{id}");
        return AfterWrite(await costs.Adjust(Actor, requestId, id, day, value, reason, ct),
            "Đã ghi nhận điều chỉnh.", $"{Home}/{id}");
    }

    [HttpPost("{id:guid}/Pay")]
    public async Task<IActionResult> Pay(Guid id, [FromForm] Guid requestId, [FromForm] DateOnly day,
        [FromForm] string? amount, [FromForm] string? reference, CancellationToken ct)
    {
        if (!ModelState.IsValid || !InvariantDecimalBinder.TryParse(amount, out var value)) return InvalidForm($"{Home}/{id}");
        return AfterWrite(await costs.Pay(Actor, requestId, id, day, value, reference, ct),
            "Đã ghi nhận khoản tiền thực chi.", $"{Home}/{id}");
    }

    [HttpPost("Plan")]
    public async Task<IActionResult> Plan([FromForm] OperatingCostForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid || !TryMonth(form.FirstMonth, out var first) || !TryMonth(form.LastMonth, out var last))
            return InvalidForm(Home + "#recurring");
        return AfterWrite(await costs.Plan(Actor, form.RequestId, first, last, form.DueDay, form.ToInput(), ct),
            "Đã thêm khoản chi định kỳ.", Home + "#recurring");
    }

    [HttpPost("Generate")]
    public async Task<IActionResult> Generate([FromForm] string? month, CancellationToken ct)
    {
        if (!ModelState.IsValid || !TryMonth(month, out var date)) return InvalidForm(Home + "#recurring");
        return AfterWrite(await costs.Generate(Actor, date, ct),
            "Đã cập nhật các khoản đến ngày ghi nhận trong tháng.", $"{Home}?from={date:yyyy-MM-dd}&to={EndOfMonth(date):yyyy-MM-dd}#recurring");
    }

    [HttpPost("Close")]
    public async Task<IActionResult> Close([FromForm] string? month, [FromForm] bool confirmed,
        [FromForm] int? stayMinutes, [FromForm] int? spaMinutes, [FromForm] string? staffReference, CancellationToken ct)
    {
        if (!ModelState.IsValid || !TryMonth(month, out var date)) return InvalidForm(Home + "#close");
        StaffAllocationBasis? basis = null;
        if (stayMinutes.HasValue || spaMinutes.HasValue || !string.IsNullOrWhiteSpace(staffReference))
        {
            if (stayMinutes is not int stay || spaMinutes is not int spa || string.IsNullOrWhiteSpace(staffReference))
                return InvalidForm(Home + "#close");
            basis = new(stay, spa, staffReference);
        }
        return AfterWrite(await costs.Close(Actor, date, confirmed, ct, basis), "Đã chốt chi phí tháng.",
            $"{Home}?from={date:yyyy-MM-dd}&to={EndOfMonth(date):yyyy-MM-dd}#close");
    }

    private DateOnly EndOfMonth(DateOnly month) => month >= OperatingCostRules.MonthOf(Today) ? Today : month.AddMonths(1).AddDays(-1);
}
