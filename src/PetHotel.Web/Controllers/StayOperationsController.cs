using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Pets;

namespace PetHotel.Web.Controllers;

[Authorize(Roles = "CUSTOMER,STAFF,ADMIN"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("{area:regex(^(Customer|Staff|Admin)$)}")]
public sealed class StayOperationsController(SqlStayNotifications notifications, SqlStayWorkQueue work) : Controller
{
    [HttpGet("Notifications")]
    public async Task<IActionResult> Notifications(string area, int page, bool unread, CancellationToken ct)
    {
        if (UserId(area) is not { } id) return NotFound();
        return View("~/Views/Shared/StayCare/Notifications.cshtml",
            await notifications.List(id, area.ToUpperInvariant(), page, unread, ct));
    }

    [HttpPost("Notifications/{id:guid}/Read"), RequestSizeLimit(4096)]
    public async Task<IActionResult> ReadNotification(string area, Guid id, [FromForm] int page, [FromForm] bool unread, CancellationToken ct)
    {
        if (UserId(area) is not { } user || !await notifications.Read(user, id, ct)) return NotFound();
        return LocalRedirect($"/{area}/Notifications?page={Math.Max(1, page)}&unread={unread.ToString().ToLowerInvariant()}");
    }

    [HttpGet("Work")]
    public async Task<IActionResult> Work(string area, string? q, string? filter, int page, CancellationToken ct)
    {
        if (area.Equals("Customer", StringComparison.OrdinalIgnoreCase) || UserId(area) is not { } id) return NotFound();
        if (!ModelState.IsValid || q?.Length > 100 || q?.Any(char.IsControl) == true ||
            filter is not (null or "urgent" or "incident" or "care" or "arrival" or "departure")) return BadRequest();
        return View("~/Views/Shared/StayCare/Work.cshtml", await work.Search(id, area.ToUpperInvariant(), q, filter, page, ct));
    }

    private Guid? UserId(string area) => User.IsInRole(area.ToUpperInvariant()) &&
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
