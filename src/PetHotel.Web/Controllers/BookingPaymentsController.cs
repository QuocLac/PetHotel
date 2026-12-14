using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.Controllers;

[Authorize(Roles = "CUSTOMER,STAFF,ADMIN")]
[ValidateAntiForgeryToken]
[RequestSizeLimit(8192)]
public sealed class BookingPaymentsController(IPaymentService payments) : Controller
{
    [HttpPost("/{role:regex(^(Customer|Staff|Admin)$)}/Bookings/{id:guid}/Payments")]
    public async Task<IActionResult> Record(string role, Guid id, [FromForm] RecordPayment request, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, role.ToUpperInvariant());
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        return Complete(role, id, await payments.RecordAsync(actor, id, request, ct));
    }

    private IActionResult Complete(string role, Guid id, PaymentResult result)
    {
        if (result.Outcome == PaymentOutcome.NotFound) return NotFound();
        TempData[result.Outcome == PaymentOutcome.Saved ? "PaymentSuccess" : "PaymentError"] = result.Message;
        return LocalRedirect($"/{role}/Bookings/{id}#booking-payment");
    }
}
