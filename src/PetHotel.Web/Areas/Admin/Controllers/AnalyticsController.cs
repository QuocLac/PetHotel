using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Web.Models.Analytics;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AnalyticsController(IDashboardReader dashboards, TimeProvider clock) : Controller
{
    [HttpGet("/Admin/Analytics")]
    public async Task<IActionResult> Index([FromQuery] DashboardFilter filter, CancellationToken ct, string? report = null)
    {
        if (report is not (null or "finance" or "operations" or "quality" or "support")) return BadRequest();
        ViewData["AnalyticsReport"] = report ?? "finance";
        if (!ModelState.IsValid || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await dashboards.Admin(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), period, filter.Service, ct);
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("/Admin/Analytics/Ledger")]
    public async Task<IActionResult> Ledger(DateOnly day, string service, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || service is not ("stay" or "spa") || page is < 1 or > 50 ||
            !AnalyticsPeriod.TryCreate(day, day, AnalyticsPeriod.HotelDate(clock.GetUtcNow()), out var period))
            return BadRequest();
        var model = await dashboards.Ledger(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), period, service, page, ct);
        return model is null ? Forbid() : View(model);
    }

    [HttpGet("/Admin/Analytics/SupportExport")]
    public async Task<IActionResult> SupportExport([FromQuery] DashboardFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await dashboards.Admin(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), period, "all", ct);
        if (model is null) return Forbid();
        var csv = new StringBuilder("\uFEFFNgày,Yêu cầu mới,Yêu cầu kết thúc,Tin nhắn\r\n");
        foreach (var day in model.Support.Activity.OrderBy(x => x.Date))
            csv.Append(day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(day.Created.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(day.Ended.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(day.Messages.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8",
            $"mypet-cham-soc-khach-hang-{period.From:yyyyMMdd}-{period.To:yyyyMMdd}.csv");
    }

    [HttpGet("/Admin/Analytics/Export")]
    public async Task<IActionResult> Export([FromQuery] DashboardFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid || !filter.TryPeriod(clock, out var period)) return BadRequest();
        var model = await dashboards.Admin(WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier), period, filter.Service, ct);
        if (model is null) return Forbid();

        var csv = new StringBuilder("\uFEFFNgày,Dịch vụ,Phương thức,Thực thu (VND),Đã hoàn (VND),Thu ròng (VND)\r\n");
        foreach (var group in model.Current.Daily.GroupBy(d => new { d.Date, d.Service, d.Method }))
        {
            var received = group.Sum(x => x.Received);
            var refunded = group.Sum(x => x.Refunded);
            csv.Append(group.Key.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(AnalyticsDisplay.CsvCell(AnalyticsDisplay.Service(group.Key.Service))).Append(',')
                .Append(AnalyticsDisplay.CsvCell(AnalyticsDisplay.Method(group.Key.Method))).Append(',')
                .Append(received.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(refunded.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append((received - refunded).ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        }
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8",
            $"mypet-dong-tien-{period.From:yyyyMMdd}-{period.To:yyyyMMdd}.csv");
    }
}
