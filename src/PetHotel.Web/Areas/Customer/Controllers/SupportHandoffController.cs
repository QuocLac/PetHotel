using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Web.Models.Support;
using PetHotel.Web.Security.Support;

namespace PetHotel.Web.Areas.Customer.Controllers;

// The dock uses the same G02 ticket/consent/authorization path as Contact. No guest
// conversation or invented online presence; only an explicit customer submission creates a ticket.
[Area("Customer"), Authorize(Roles = "CUSTOMER"), Route("Customer/Support/Handoff")]
[AutoValidateAntiforgeryToken, SupportBodyLimit, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 16, ValueLengthLimit = 8192)]
public sealed class SupportHandoffController(ISupportService support, SupportFormProtection protection,
    AuthFingerprint fingerprint, IPublicInformationReader information, SupportAdmission admission)
    : SupportMvcController(support, protection, fingerprint)
{
    [HttpGet("")]
    public Task<IActionResult> Options() => Safe(async () =>
    {
        if (!Query()) return BadRequest();
        var actor = Actor();
        var open = await Support.List(actor, new(Status: "OPEN"), Ct);
        var active = await Support.List(actor, new(Status: "IN_PROGRESS"), Ct);
        if (!open.Success) return StatusCode(open.Status);
        if (!active.Success) return StatusCode(active.Status);
        var tickets = (open.Value?.Rows ?? []).Concat(active.Value?.Rows ?? [])
            .Where(t => t.HasConversation).OrderByDescending(t => t.UnreadMessages > 0)
            .ThenByDescending(t => t.CreatedAt).ThenBy(t => t.Id).Take(5)
            .Select(t => new { t.Id, t.Code, t.Topic, t.Status, t.UnreadMessages }).ToArray();
        var info = await information.Read(Ct);
        var issued = info.IntakeEnabled ? await Support.Form(actor, "CREATE", Guid.Empty, Ct) : null;
        var form = issued?.Success == true && issued.Value is { } value && info.Purpose is { } purpose
            ? new { intent = Protection.Protect(value.Intent), name = value.Name ?? "", phone = value.Phone ?? "",
                email = value.Email ?? "", channels = info.SupportedChannels.Select(x => new { value = x, label = SupportRules.Channel(x) }),
                purposeUrl = "/Policies/" + Uri.EscapeDataString(purpose.Code) + "/" + Uri.EscapeDataString(purpose.Version) }
            : null;
        return Json(new { tickets, total = (open.Value?.Total ?? 0) + (active.Value?.Total ?? 0), form });
    });

    [HttpPost("")]
    public Task<IActionResult> Create() => Safe(async () =>
    {
        if (!Query()) return BadRequest();
        var fields = await SupportFields.Read(Request, "ContactName", "ContactPhone", "ContactEmail", "PreferredChannel", "TopicSummary", "PurposeAcknowledged");
        if (fields is null || Protection.Read(fields.Intent) is not { } envelope) return BadRequest();
        var actor = Actor();
        if (actor.Role != "CUSTOMER") return Forbid();
        var delay = admission.Admit("ip:" + (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"));
        if (delay == 0) delay = admission.Admit("actor:" + actor.Binding, 5);
        if (delay > 0) { Response.Headers.RetryAfter = delay.ToString(); return StatusCode(429, new { message = "Bạn đã gửi nhiều yêu cầu liên tiếp. Vui lòng thử lại sau ít phút." }); }
        var result = await Support.Create(actor, fields.Submission(), envelope.Intent, Ct);
        if (!result.Success || result.Value is null)
            return StatusCode(result.Status, new { result.Message, result.Errors, result.CommitUnknown });
        return Json(new { id = result.Value.Id, code = result.Value.Code });
    });

    [HttpGet("Live")]
    public Task<IActionResult> LiveIntent() => Safe(async () =>
    {
        if (!Query()) return BadRequest();
        var actor = Actor();
        if (actor.Role != "CUSTOMER") return Forbid();
        var info = await information.Read(Ct);
        if (info.Purpose is not { } purpose) return StatusCode(503);
        var issued = await Support.Form(actor, "CREATE_CHAT", Guid.Empty, Ct);
        if (!issued.Success || issued.Value is null) return StatusCode(issued.Status);
        return Json(new { intent = Protection.Protect(issued.Value.Intent),
            purposeUrl = "/Policies/" + Uri.EscapeDataString(purpose.Code) + "/" + Uri.EscapeDataString(purpose.Version) });
    });

    [HttpPost("Live")]
    public Task<IActionResult> CreateLive() => Safe(async () =>
    {
        if (!Query()) return BadRequest();
        var fields = await SupportFields.Read(Request, "TopicSummary", "PurposeAcknowledged");
        if (fields is null || Protection.Read(fields.Intent) is not { } envelope) return BadRequest();
        var actor = Actor();
        if (actor.Role != "CUSTOMER") return Forbid();
        var delay = admission.Admit("ip:" + (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"));
        if (delay == 0) delay = admission.Admit("actor:" + actor.Binding, 5);
        if (delay > 0) { Response.Headers.RetryAfter = delay.ToString(); return StatusCode(429, new { message = "Bạn đã gửi nhiều yêu cầu. Vui lòng thử lại sau." }); }
        var result = await Support.CreateLive(actor, fields.TopicSummary, fields.PurposeAcknowledged, envelope.Intent, Ct);
        if (!result.Success || result.Value is null) return StatusCode(result.Status, new { result.Message, result.Errors, result.CommitUnknown });
        return Json(new { id = result.Value.Id, code = result.Value.Code });
    });

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Conversation(Guid id) => Safe(async () =>
    {
        if (!Query()) return BadRequest();
        var result = await Support.Detail(Actor(), id, Ct);
        if (!result.Success || result.Value is null || !result.Value.Row.HasConversation) return StatusCode(result.Success ? 404 : result.Status);
        ViewData["EmbeddedSupportChat"] = true;
        return PartialView("~/Views/Shared/Components/MyPet/Support/_Conversation.cshtml",
            new SupportScreen { Role = "CUSTOMER", Detail = result.Value });
    });
}
