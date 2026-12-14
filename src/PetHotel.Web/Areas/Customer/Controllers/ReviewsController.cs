using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Web.Controllers;
using PetHotel.Web.Models.Reviews;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Authorize(Roles = "CUSTOMER"), Route("Customer/Reviews"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(12 * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = 12 * 1024 * 1024, ValueCountLimit = 16, ValueLengthLimit = 4096)]
public sealed class ReviewsController(SqlReviewWorkspace workspace, SqlReviewWriter writer, SqlReviewLifecycle lifecycle, SqlReviewInvitations invitations, SqlReviewFollowUp followUp)
    : ReviewWorkspaceController(workspace)
{
    [HttpGet("")] public Task<IActionResult> Index(string? kind, int page = 1, string? filter = null) => QueuePage(kind, page, filter);
    [HttpGet("New")] public Task<IActionResult> New(string kind, Guid sourceId) => DetailPage(kind, sourceId);
    [HttpGet("{kind}/{id:guid}")] public Task<IActionResult> Detail(string kind, Guid id) => DetailPage(kind, id);

    [HttpPost("{kind}/{id:guid}/Submit")]
    public async Task<IActionResult> Submit(string kind, Guid id, ReviewInput input)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid || input.Photos.Count > 5 || input.Photos.Any(p => p.Length is <= 0 or > 2 * 1024 * 1024))
            return await DetailPage(kind, id, input, "Hãy kiểm tra nội dung và ảnh (tối đa 5 ảnh, 2 MB/ảnh).", 422);
        var result = await WithPhotos(input, photos => writer.Submit(ActorId, source, id, input.Rating, input.Comment, Ct, input.Title, photos));
        if (result.Status is 200 or 201) return Done(kind, id, result.Message);
        return await DetailPage(kind, id, input, result.Message, result.Status);
    }

    [HttpPost("{kind}/{id:guid}/Edit")]
    public async Task<IActionResult> Edit(string kind, Guid id, ReviewInput input)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid || Token(input.Version) is not { } token || input.Photos.Count > 5 ||
            input.Photos.Any(p => p.Length is <= 0 or > 2 * 1024 * 1024))
            return await DetailPage(kind, id, input, "Hãy kiểm tra nội dung, phiên bản và ảnh.", 422);
        var result = await WithPhotos(input, photos => lifecycle.Edit(ActorId, source, id, token, input.Rating, input.Title, input.Comment, Ct, photos));
        if (result.Status == 200) return Done(kind, id, result.Message);
        return await DetailPage(kind, id, input, result.Message, result.Status);
    }

    [HttpPost("{kind}/{id:guid}/OptOut")]
    public async Task<IActionResult> OptOut(string kind, Guid id)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        var result = await invitations.OptOut(ActorId, source, id, Ct);
        return result.Status == 200 ? Done(kind, id, result.Message) : await DetailPage(kind, id, error: result.Message, status: result.Status);
    }

    [HttpPost("{kind}/{id:guid}/LinkSupport")]
    public async Task<IActionResult> LinkSupport(string kind, Guid id, Guid ticketId)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid) return BadRequest();
        var result = await followUp.Link(ActorId, source, id, ticketId, Ct);
        return result.Status == 200 ? Done(kind, id, result.Message) : await DetailPage(kind, id, error: result.Message, status: result.Status);
    }

    [HttpPost("{kind}/{id:guid}/Withdraw")]
    public async Task<IActionResult> Withdraw(string kind, Guid id, string version)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        if (!ModelState.IsValid || Token(version) is not { } token) return BadRequest();
        var result = await lifecycle.Withdraw(ActorId, source, id, token, Ct);
        return result.Status == 200 ? Done(kind, id, result.Message) : await DetailPage(kind, id, error: result.Message, status: result.Status);
    }
}
