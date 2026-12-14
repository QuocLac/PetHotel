using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Web.Areas.Customer.Models.Pets;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "ADMIN"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Admin/Bookings/{bookingId:guid}/Intake/{itemId:guid}")]
[RequestSizeLimit(8000), RequestFormLimits(ValueCountLimit = 4, ValueLengthLimit = 700)]
public sealed class IntakeController(SqlAdmissionService intake, SqlPetCareService care, IDataProtectionProvider protection)
    : PetControllerBase(protection)
{
    [HttpGet("")]
    public IActionResult Index([FromRoute] Guid bookingId, [FromRoute] Guid itemId) => View("Reason", (bookingId, itemId));

    [HttpPost("")]
    public async Task<IActionResult> Inspect([FromRoute] Guid bookingId, [FromRoute] Guid itemId, [FromForm] string? reason, CancellationToken ct)
    {
        if (!PetRules.Reason(Actor(reason)))
        {
            Response.StatusCode = 422;
            ViewData["CareError"] = "Nhập lý do xem hồ sơ, tối đa 500 ký tự.";
            return View("Reason", (bookingId, itemId));
        }
        var result = await intake.Detail(Actor(reason), bookingId, itemId, ct);
        if (!result.Success) return NotFound();
        ViewData["CareReason"] = reason;
        return View("~/Areas/Staff/Views/Intake/Index.cshtml", result.Data);
    }

    [HttpPost("Vaccine/{vaccineId:guid}/Certificate")]
    public async Task<IActionResult> Certificate([FromRoute] Guid bookingId, [FromRoute] Guid itemId, [FromRoute] Guid vaccineId, [FromForm] string? reason, CancellationToken ct)
    {
        var result = await care.Certificate(Actor(reason), bookingId, vaccineId, itemId, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return result.Success ? File(result.Data!, "image/jpeg") : NotFound();
    }
}
