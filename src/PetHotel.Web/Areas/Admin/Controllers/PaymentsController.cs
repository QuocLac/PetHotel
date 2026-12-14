using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = "ADMIN")]
public sealed class PaymentsController(IPaymentService payments) : Controller
{
    [HttpGet("/Admin/Payments")]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        var queue = await payments.GetTransfersAsync(actor, page, ct);
        return queue is null ? Forbid() : View(queue);
    }

    [HttpPost("/Admin/Payments/{bookingId:guid}/{paymentId:guid}/Review")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Review(Guid bookingId, Guid paymentId,
        [FromForm] string decision, [FromForm] bool statementMatched, [FromForm] string? reason, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid || decision is not ("approve" or "reject")) return BadRequest();
        var result = await payments.ReviewAsync(actor, bookingId, paymentId, new(decision == "approve", statementMatched, reason), ct);
        if (result.Outcome == PaymentOutcome.NotFound) return NotFound();
        TempData[result.Outcome == PaymentOutcome.Saved ? "PaymentSuccess" : "PaymentError"] = result.Message;
        return RedirectToAction(nameof(Index));
    }
}
