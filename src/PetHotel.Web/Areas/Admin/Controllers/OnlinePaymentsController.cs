using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("Admin/OnlinePayments"), Authorize(Roles = "ADMIN"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OnlinePaymentsController(SqlVnPaySandboxPayments payments, TimeProvider clock) : Controller
{
    private Guid Admin => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    [HttpGet("")]
    public async Task<IActionResult> Index(int page, CancellationToken ct) =>
        View("~/Views/Shared/OnlinePayments/Index.cshtml", new OnlinePaymentPage(await payments.ListForReconciliation(page, ct), Math.Clamp(page, 1, 1000)));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        var row = await payments.Detail(id, Admin, true, ct);
        return row is null ? NotFound() : View("~/Views/Shared/OnlinePayments/Detail.cshtml",
            new OnlinePaymentDetail(row, payments.CanRefundProvider, payments.CanSimulate, clock.GetUtcNow().UtcDateTime));
    }

    [HttpPost("{id:guid}/Query")]
    public async Task<IActionResult> Query(Guid id, CancellationToken ct)
    {
        await payments.Query(id, Admin, true, ct);
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("{id:guid}/Refund")]
    public async Task<IActionResult> Refund(Guid id, Guid refundId, decimal amount, string? reason, bool confirm, CancellationToken ct)
    {
        if (!ModelState.IsValid || !confirm || Admin == Guid.Empty ||
            !await payments.Refund(id, refundId, Admin, amount, reason, ct))
            TempData["OnlinePaymentNotice"] = "Chưa thể tạo yêu cầu hoàn. Kiểm tra số có thể hoàn và yêu cầu đang xử lý.";
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost("{id:guid}/Refund/{refundId:guid}/Query")]
    public async Task<IActionResult> QueryRefund(Guid id, Guid refundId, string? providerRefundId, CancellationToken ct)
    {
        await payments.QueryRefund(id, refundId, providerRefundId?.Trim(), ct);
        return RedirectToAction(nameof(Detail), new { id });
    }
}
