using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Web.Models.Payments;
using PetHotel.Web.Models.Bookings;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "ADMIN"), AutoValidateAntiforgeryToken,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(SqlBookingService bookings, SqlBookingChanges changes, ILogger<BookingsController> logger) : Controller
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    [HttpGet("/Admin/Bookings")]
    public async Task<IActionResult> Index([FromQuery] BookingListQuery query, CancellationToken ct)
    {
        var page = await BookingLists.Read(this, bookings, "ADMIN", Actor, query, logger, ct);
        return View("~/Areas/Admin/Views/Bookings/Index.cshtml", page);
    }

    [HttpGet("/Admin/Bookings/{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        if (!BookingPaymentsPanel.IsHistoryQuery(Request.Query)) return BadRequest();
        return await ShowBooking(id, ct);
    }

    private async Task<IActionResult> ShowBooking(Guid id, CancellationToken ct, int status = 200, string? error = null)
    {
        if (status == 404) return NotFound();
        var booking = await bookings.Detail("ADMIN", Actor, id, ct);
        if (booking is null) return NotFound();
        ViewData["BookingActions"] = await changes.Read(new(Actor, "ADMIN"), id, ct);
        if (booking.Status == "PENDING") ViewData["Rooms"] = await bookings.RoomsFor(id, ct);
        if (booking.Status is "PENDING" or "CONFIRMED") ViewData["Staff"] = await bookings.Staff(ct);
        if (error is not null) ViewData["ActionError"] = error;
        Response.StatusCode = status;
        return View("~/Areas/Admin/Views/Bookings/Detail.cshtml", booking);
    }

    [HttpPost("/Admin/Bookings/{id:guid}/Confirm"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Confirm(Guid id, [FromForm] Guid roomId, [FromForm] Guid staffId, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !Request.HasFormContentType || !ModelState.IsValid ||
            roomId == Guid.Empty || staffId == Guid.Empty) return BadRequest();
        var result = await bookings.Confirm(Actor, id, roomId, staffId, ct);
        if (result.Status == 200) return Redirect("/Admin/Bookings/" + id);
        return await ShowBooking(id, ct, result.Status, result.Message);
    }

    [HttpPost("/Admin/Bookings/{id:guid}/Reject"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Reject(Guid id, [FromForm] string reason, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !Request.HasFormContentType) return BadRequest();
        var result = await bookings.Reject(Actor, id, reason ?? "", ct);
        if (result.Status == 200) return Redirect("/Admin/Bookings/" + id);
        ViewData["RejectReason"] = reason ?? "";
        return await ShowBooking(id, ct, result.Status, result.Message);
    }

    [HttpPost("/Admin/Bookings/{id:guid}/Reassign"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Reassign(Guid id, [FromForm] Guid staffId, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !Request.HasFormContentType || staffId == Guid.Empty) return BadRequest();
        var result = await bookings.Reassign(Actor, id, staffId, ct);
        return result.Status == 200 ? Redirect("/Admin/Bookings/" + id) : await ShowBooking(id, ct, result.Status, result.Message);
    }
}
