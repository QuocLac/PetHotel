using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Web.Controllers;
using PetHotel.Web.Models.Reviews;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff"), Authorize(Roles = "STAFF"), Route("Staff/Reviews"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(16384)]
public sealed class ReviewsController(SqlReviewWorkspace workspace, SqlReviewReplies replies, SqlReviewFollowUp followUp) : ReviewWorkspaceController(workspace)
{
    [HttpGet("")] public Task<IActionResult> Index(string? kind, int page = 1, string? filter = null) => QueuePage(kind, page, filter);
    [HttpGet("{kind}/{id:guid}")] public Task<IActionResult> Detail(string kind, Guid id) => DetailPage(kind, id);
    [HttpPost("{kind}/{id:guid}/Report")]
    public async Task<IActionResult> Report(string kind, Guid id, int revision, ReviewViolation? violation, string? reason)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid || violation is null) return BadRequest();
        var result = await followUp.Report(ActorId, source, id, revision, violation.Value, reason, Ct);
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
}
