using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Web.Models.Reviews;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Controllers;

public abstract class ReviewWorkspaceController(SqlReviewWorkspace workspace) : Controller
{
    protected Guid ActorId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    protected string Role => WorkspaceNavigation.Role(User);
    protected string Root => $"/{(Role == "ADMIN" ? "Admin" : Role == "STAFF" ? "Staff" : "Customer")}/Reviews";
    protected const string Views = "~/Views/Shared/Reviews/";
    protected CancellationToken Ct => HttpContext.RequestAborted;

    protected async Task<IActionResult> QueuePage(string? kind, int page, string? filter = null)
    {
        var source = ReviewDisplay.Parse(kind);
        if (!ModelState.IsValid || kind is not null && source is null) return BadRequest();
        if (filter is not null && !(Role == "CUSTOMER" ? new[] { "pending", "submitted", "expired" } : Role == "ADMIN" ? new[] { "low", "unanswered", "answered", "hidden", "withdrawn", "reported" } : new[] { "low", "unanswered", "answered" }).Contains(filter)) return BadRequest();
        var list = await workspace.List(ActorId, Role, source, page, Ct, filter);
        return list is null ? Forbid() : View(Views + "Index.cshtml", new ReviewIndexPage(Role, list, kind, filter));
    }
    protected async Task<IActionResult> DetailPage(string kind, Guid id, ReviewInput? draft = null, string? error = null, int status = 200)
    {
        if (ReviewDisplay.Parse(kind) is not ReviewSource source) return NotFound();
        var detail = await workspace.Detail(ActorId, Role, source, id, Ct);
        if (detail is null) return NotFound();
        Response.StatusCode = status;
        return View(Views + "Detail.cshtml", new ReviewDetailPage(Role, detail, draft, error));
    }
    protected IActionResult Done(string kind, Guid id, string message)
    {
        TempData["ReviewNotice"] = message;
        return Redirect($"{Root}/{kind}/{id:D}");
    }
    protected static byte[]? Token(string? text)
    {
        if (text is not { Length: 12 }) return null;
        try { var bytes = Convert.FromBase64String(text); return bytes.Length == 8 ? bytes : null; }
        catch (FormatException) { return null; }
    }
    protected static async Task<T> WithPhotos<T>(ReviewInput input, Func<ReviewPhotoInput, Task<T>> action)
    {
        var streams = new List<Stream>();
        try
        {
            var uploads = new List<PetPhotoUpload>();
            foreach (var photo in input.Photos)
            {
                var stream = photo.OpenReadStream();
                streams.Add(stream);
                uploads.Add(new(stream, photo.FileName, photo.ContentType));
            }
            return await action(new(uploads, input.ReplacePhotos));
        }
        finally { foreach (var stream in streams) await stream.DisposeAsync(); }
    }
}
