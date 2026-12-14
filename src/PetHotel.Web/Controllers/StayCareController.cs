using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Controllers;

[Authorize(Roles = "CUSTOMER,STAFF,ADMIN"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("{area:regex(^(Customer|Staff|Admin)$)}/Bookings/{bookingId:guid}/Care/{itemId:guid}")]
[RequestSizeLimit(16_384), RequestFormLimits(ValueCountLimit = 18, ValueLengthLimit = 6500)]
public sealed class StayCareController(SqlStayCareService care) : Controller
{
    private const string Timeline = "~/Views/Shared/StayCare/Timeline.cshtml";
    private const string Reason = "~/Views/Shared/StayCare/Reason.cshtml";

    [HttpGet("")]
    public Task<IActionResult> Index(string area, Guid bookingId, Guid itemId, [FromQuery] int page, CancellationToken ct)
    {
        var actor = Actor(area);
        if (actor is null) return Task.FromResult<IActionResult>(NotFound());
        if (actor.Role == "ADMIN") return Task.FromResult<IActionResult>(View(Reason, (bookingId, itemId, Math.Max(1, page))));
        return Show(actor, bookingId, itemId, page, ct);
    }

    [HttpPost("")]
    public async Task<IActionResult> Inspect(string area, Guid bookingId, Guid itemId, [FromForm] string? reason,
        [FromForm] int page, CancellationToken ct)
    {
        var actor = Actor(area, reason);
        if (actor?.Role != "ADMIN") return NotFound();
        if (!PetRules.Reason(actor))
        {
            Response.StatusCode = 422;
            ViewData["CareError"] = "Nhập lý do truy cập hồ sơ, tối đa 500 ký tự.";
            return View(Reason, (bookingId, itemId, Math.Max(1, page)));
        }
        return await Show(actor, bookingId, itemId, page, ct);
    }

    [HttpPost("Entry")]
    public async Task<IActionResult> Entry(string area, Guid bookingId, Guid itemId, [FromForm] StayCareInput input, CancellationToken ct)
    {
        var actor = Actor(area);
        if (actor?.Role != "STAFF") return NotFound();
        var result = ModelState.IsValid ? await care.Record(actor, bookingId, itemId, input, ct) : InvalidForm();
        ViewData["CareDraft"] = input;
        return await Changed(actor, bookingId, itemId, result, "care-timeline", ct);
    }

    [HttpPost("Incident")]
    public async Task<IActionResult> Incident(string area, Guid bookingId, Guid itemId, [FromForm] IncidentInput input, CancellationToken ct)
    {
        var actor = Actor(area);
        if (actor?.Role != "STAFF") return NotFound();
        var result = ModelState.IsValid ? await care.Report(actor, bookingId, itemId, input, ct) : InvalidForm();
        ViewData["IncidentDraft"] = input;
        return await Changed(actor, bookingId, itemId, result, "stay-incidents", ct);
    }

    [HttpPost("Incident/{incidentId:guid}")]
    public async Task<IActionResult> FollowUp(string area, Guid bookingId, Guid itemId, Guid incidentId,
        [FromForm] IncidentActionInput input, [FromForm] string? reason, CancellationToken ct)
    {
        var actor = Actor(area, reason);
        if (actor is null || actor.Role == "CUSTOMER" || actor.Role == "ADMIN" && !PetRules.Reason(actor)) return NotFound();
        var result = ModelState.IsValid ? await care.FollowUp(actor, bookingId, itemId, incidentId, input, ct) : InvalidForm();
        ViewData["FollowUpDraft"] = input;
        ViewData["FollowUpId"] = incidentId;
        return await Changed(actor, bookingId, itemId, result, $"incident-{incidentId:N}", ct);
    }

    [HttpPost("Photo"), RequestSizeLimit(2_113_536), RequestFormLimits(MultipartBodyLengthLimit = 2_113_536, ValueCountLimit = 8, ValueLengthLimit = 1600)]
    public async Task<IActionResult> Upload(string area, Guid bookingId, Guid itemId, [FromForm] Guid requestId,
        [FromForm] IFormFile? image, [FromForm] string? caption, [FromForm] bool shared, CancellationToken ct)
    {
        var actor = Actor(area);
        if (actor?.Role != "STAFF") return NotFound();
        PetResult<bool> result;
        if (!ModelState.IsValid || image is null || image.Length is <= 0 or > 2_097_152)
            result = new(422, Message: "Chọn một ảnh JPEG hoặc PNG tối đa 2 MB.");
        else
        {
            await using var stream = image.OpenReadStream();
            result = await care.Upload(actor, bookingId, itemId, requestId, new(stream, image.FileName, image.ContentType), caption, shared, ct);
        }
        ViewData["PhotoRequest"] = requestId;
        ViewData["PhotoCaption"] = caption;
        ViewData["PhotoShared"] = shared;
        return await Changed(actor, bookingId, itemId, result, "stay-photos", ct);
    }

    [HttpGet("Photo/{id:guid}")]
    public async Task<IActionResult> Photo(string area, Guid bookingId, Guid itemId, Guid id, [FromQuery] bool thumb, CancellationToken ct)
    {
        var actor = Actor(area);
        return actor is null || actor.Role == "ADMIN" ? NotFound() : await Image(actor, bookingId, itemId, id, thumb, ct);
    }

    [HttpPost("Photo/{id:guid}")]
    public async Task<IActionResult> InspectPhoto(string area, Guid bookingId, Guid itemId, Guid id,
        [FromForm] string? reason, CancellationToken ct)
    {
        var actor = Actor(area, reason);
        return actor?.Role != "ADMIN" || !PetRules.Reason(actor) ? NotFound() : await Image(actor, bookingId, itemId, id, false, ct);
    }

    private async Task<IActionResult> Changed(PetActor actor, Guid bookingId, Guid itemId,
        PetResult<bool> result, string anchor, CancellationToken ct)
    {
        if (result.Status == 404) return NotFound();
        if (result.Success && actor.Role == "STAFF")
        {
            TempData["StayCareMessage"] = result.Message;
            return LocalRedirect($"/Staff/Bookings/{bookingId}/Care/{itemId}#{anchor}");
        }
        ViewData[result.Success ? "CareMessage" : "CareError"] = result.Message;
        Response.StatusCode = result.Status;
        return await Show(actor, bookingId, itemId, 1, ct);
    }

    private async Task<IActionResult> Show(PetActor actor, Guid bookingId, Guid itemId, int page, CancellationToken ct)
    {
        var model = await care.Detail(actor, bookingId, itemId, page, ct);
        if (model is null) return NotFound();
        ViewData["CareReason"] = actor.Reason;
        return View(Timeline, model);
    }

    private async Task<IActionResult> Image(PetActor actor, Guid bookingId, Guid itemId, Guid id, bool thumb, CancellationToken ct)
    {
        var result = await care.Photo(actor, bookingId, itemId, id, thumb, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return result is null ? NotFound() : File(result, "image/jpeg");
    }

    private PetActor? Actor(string area, string? reason = null)
    {
        var role = area.ToUpperInvariant();
        return User.IsInRole(role) && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? new(id, User.FindFirstValue(SessionSecurity.Stamp) ?? "", role, HttpContext.TraceIdentifier, reason) : null;
    }

    private static PetResult<bool> InvalidForm() => new(422, Message: "Kiểm tra định dạng thông tin trước khi gửi lại.");
}
