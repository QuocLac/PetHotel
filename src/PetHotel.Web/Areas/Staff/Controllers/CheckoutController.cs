using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff"), Authorize(Roles = "STAFF"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Staff/Bookings/{bookingId:guid}/Checkout/{itemId:guid}")]
[RequestSizeLimit(24_576), RequestFormLimits(ValueCountLimit = 45, ValueLengthLimit = 1024)]
public sealed class CheckoutController(SqlCheckoutService checkout) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(Guid bookingId, Guid itemId, CancellationToken ct)
    {
        var page = await checkout.Detail(Actor(), bookingId, itemId, ct);
        return page is null ? NotFound() : View(page);
    }

    [HttpPost("")]
    public async Task<IActionResult> Complete(Guid bookingId, Guid itemId, [FromForm] CheckoutForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid || form.Belongings.Count > 8) return BadRequest();
        var result = await checkout.Complete(Actor(), bookingId, itemId,
            new(form.RecipientVerified, form.RecipientName, form.RecipientPhone, form.HealthNote, form.CareExplained,
                form.SettlementReviewed, form.Belongings.Select(x => new CheckoutBelonging(x.Id, x.Status ?? "", x.Note)).ToArray()), ct);
        if (result.Status == 404) return NotFound();
        if (result.Success) return RedirectToAction(nameof(Index), new { bookingId, itemId });

        var page = await checkout.Detail(Actor(), bookingId, itemId, ct);
        if (page is null) return NotFound();
        Response.StatusCode = result.Status;
        ViewData["CheckoutError"] = result.Message;
        ViewData["CheckoutForm"] = form;
        return View(nameof(Index), page);
    }

    private PetActor Actor() => new(
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : Guid.Empty,
        User.FindFirstValue(SessionSecurity.Stamp) ?? "", "STAFF", HttpContext.TraceIdentifier);

    public sealed class CheckoutForm
    {
        public bool RecipientVerified { get; set; }
        public string? RecipientName { get; set; }
        public string? RecipientPhone { get; set; }
        public string? HealthNote { get; set; }
        public bool CareExplained { get; set; }
        public bool SettlementReviewed { get; set; }
        public List<BelongingForm> Belongings { get; set; } = [];
    }

    public sealed class BelongingForm
    {
        public Guid Id { get; set; }
        public string? Status { get; set; }
        public string? Note { get; set; }
    }
}
