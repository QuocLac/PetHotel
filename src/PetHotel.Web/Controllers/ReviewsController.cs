using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Web.Models.Reviews;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReviewsController(SqlPublicReviews reviews, SqlReviewMedia media,
    SqlReviewAccess access, SqlReviewEligibilityReader eligibility) : Controller
{
    [AllowAnonymous, HttpGet("/Reviews")]
    public async Task<IActionResult> Index(string? kind, int? stars, Guid? roomTypeId, int page = 1)
    {
        var source = ReviewDisplay.Parse(kind);
        if (!ModelState.IsValid || kind is not null && source is null || stars is < 1 or > 5 ||
            roomTypeId.HasValue && source == ReviewSource.Spa) return BadRequest();
        var data = await reviews.Read(source, page, 12, HttpContext.RequestAborted, roomTypeId, stars);
        return View(new PublicReviewScreen(data, kind, stars, roomTypeId));
    }
    [AllowAnonymous, HttpGet("/ReviewPhotos/{id:guid}/{variant}")]
    public async Task<IActionResult> Photo(Guid id, string variant)
    {
        if (variant is not ("thumb" or "full")) return NotFound();
        var bytes = await media.Public(id, variant == "thumb", HttpContext.RequestAborted);
        return Image(bytes);
    }
    [Authorize(Roles = "CUSTOMER,STAFF,ADMIN"), HttpGet("/PrivateReviewPhotos/{id:guid}/{variant}")]
    public async Task<IActionResult> PrivatePhoto(Guid id, string variant)
    {
        if (variant is not ("thumb" or "full") || !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var user)) return NotFound();
        var bytes = await media.Private(user, WorkspaceNavigation.Role(User), id, variant == "thumb", access, eligibility, HttpContext.RequestAborted);
        return Image(bytes);
    }
    private IActionResult Image(byte[]? bytes)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return bytes is null ? NotFound() : File(bytes, "image/jpeg");
    }
}
