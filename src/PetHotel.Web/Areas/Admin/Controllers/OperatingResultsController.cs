using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Persistence.Analytics;
using PetHotel.Web.Models.Analytics;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Route("Admin/OperatingResults")]
public sealed class OperatingResultsController(SqlOperatingResults reporting, SqlBusinessTrends trends, TimeProvider clock) : BusinessWorkspaceController
{
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] DashboardFilter filter, CancellationToken ct, string? comparison = null)
    {
        if (!ModelState.IsValid || comparison is not (null or "year") || !filter.TryPeriod(clock, out var period) ||
            comparison == "year" && period.From.Year <= 2000) return BadRequest();
        var model = await reporting.Read(Actor, period, filter.Service, ct, comparison == "year");
        ViewData["CompareYear"] = comparison == "year";
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("Orders")]
    public async Task<IActionResult> Orders([FromQuery] DashboardFilter filter, DateOnly day, string source, CancellationToken ct, int page = 1)
    {
        if (!ModelState.IsValid || page is < 1 or > 500 || !filter.TryPeriod(clock, out var period) ||
            day < period.From || day > period.To || source is not ("stay" or "spa") || filter.Service != "all" && filter.Service != source)
            return BadRequest();
        var model = await reporting.Detail(Actor, period, day, source, page, ct);
        ViewData["ServiceFilter"] = filter.Service;
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("Trends")]
    public async Task<IActionResult> Trends([FromQuery] DashboardFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await trends.Read(Actor, period, filter.Service, ct);
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("Campaign/{id:guid}")]
    public async Task<IActionResult> Campaign(Guid id, [FromQuery] DashboardFilter filter,
        bool promotion, CancellationToken ct, int page = 1)
    {
        if (!ModelState.IsValid || page is < 1 or > 500 || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await trends.Detail(Actor, period, filter.Service, id, promotion, page, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("Export")]
    public async Task<IActionResult> Export([FromQuery] DashboardFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await reporting.Read(Actor, period, filter.Service, ct);
        if (model is null) return Forbid();
        var csv = new StringBuilder("\uFEFFNgày,Lượt hoàn thành,Giá trị trước giảm trừ (VND),Giảm trừ (VND),Doanh thu thuần (VND),Chi phí ghi nhận (VND),Chưa phân bổ (VND),Lợi nhuận (VND)\r\n");
        foreach (var row in model.Current.Days)
        {
            csv.Append(row.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(Number(row.Services)).Append(',').Append(Number(row.Gross)).Append(',')
                .Append(Number(row.Discount)).Append(',').Append(Number(row.Revenue)).Append(',')
                .Append(Number(model.Current.ExpenseLimitReached ? null : row.Cost)).Append(',')
                .Append(Number(model.Current.ExpenseLimitReached ? null : row.Unallocated)).Append(',')
                .Append(Number(row.Profit)).Append("\r\n");
        }
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8",
            $"mypet-ket-qua-{filter.Service}-{period.From:yyyyMMdd}-{period.To:yyyyMMdd}.csv");

        static string Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
    }
}
