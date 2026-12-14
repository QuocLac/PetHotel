using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Web.Controllers;
using PetHotel.Web.Models.Reviews;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "ADMIN"), Route("Admin/Reviews"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(16384)]
public sealed class ReviewsController(SqlReviewWorkspace workspace, SqlReviewLifecycle lifecycle, SqlReviewReplies replies, SqlReviewFollowUp followUp)
    : ReviewWorkspaceController(workspace)
{
    [HttpGet("")] public Task<IActionResult> Index(string? kind, int page = 1, string? filter = null) => QueuePage(kind, page, filter);
    [HttpGet("{kind}/{id:guid}")] public Task<IActionResult> Detail(string kind, Guid id) => DetailPage(kind, id);
    [HttpPost("{kind}/{id:guid}/Moderate")]
    public async Task<IActionResult> Moderate(string kind, Guid id, string version, int revision,
        ReviewDecision decision, ReviewViolation? violation, string? reason)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid || Token(version) is not { } token) return BadRequest();
        var result = await lifecycle.Moderate(ActorId, source, id, token, revision, decision, reason, Ct, violation);
        return result.Status == 200 ? Done(kind, id, result.Message) : await DetailPage(kind, id, error: result.Message, status: result.Status);
    }
    [HttpPost("{kind}/{id:guid}/Reply")]
    public async Task<IActionResult> Reply(string kind, Guid id, string version, int revision, string? text)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid || Token(version) is not { } token) return BadRequest();
        var result = await replies.Reply(ActorId, Role, source, id, token, revision, text, Ct);
        return result.Status == 200 ? Done(kind, id, result.Message) : await DetailPage(kind, id, error: result.Message, status: result.Status);
    }
    [HttpPost("{kind}/{id:guid}/ResolveReport")]
    public async Task<IActionResult> ResolveReport(string kind, Guid id, Guid reportId, bool dismissed, string? reason)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid) return BadRequest();
        var result = await followUp.Resolve(ActorId, source, id, reportId, dismissed, reason, Ct);
        return result.Status == 200 ? Done(kind, id, result.Message) : await DetailPage(kind, id, error: result.Message, status: result.Status);
    }
    [HttpGet("Responders")]
    public async Task<IActionResult> Responders()
    {
        var data = await replies.Staff(ActorId, Ct);
        return data is null ? Forbid() : View("~/Areas/Admin/Views/Reviews/Responders.cshtml", data);
    }
    [HttpPost("Responders")]
    public async Task<IActionResult> Responders(Guid staff, bool enabled)
    {
        if (!ModelState.IsValid || staff == Guid.Empty) return BadRequest();
        var result = await replies.Grant(ActorId, staff, enabled, Ct);
        if (result.Status != 200) return StatusCode(result.Status, result.Message);
        TempData["ReviewNotice"] = result.Message;
        return Redirect("/Admin/Reviews/Responders");
    }
}
