using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Web.Models.Reviews;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.ViewComponents;

public sealed class ReviewSummaryViewComponent(SqlPublicReviews reviews, ILogger<ReviewSummaryViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string? kind = null, Guid? roomTypeId = null)
    {
        try
        {
            var data = await reviews.Read(ReviewDisplay.Parse(kind), 1, 3, HttpContext.RequestAborted, roomTypeId);
            return View("~/Views/Shared/Reviews/_PublicSummary.cshtml", new PublicReviewScreen(data, kind, null, roomTypeId, true));
        }
        catch (Exception error) when (!HttpContext.RequestAborted.IsCancellationRequested && SessionSecurity.Unavailable(error))
        {
            // Reviews are supplemental on Home/room/Spa pages. An unavailable review store
            // must not break the host page, auth forms or booking links. Never turn an outage
            // into a fake zero rating. The dedicated reviews endpoint still fails closed.
            logger.LogWarning("REVIEW_SUMMARY_STORAGE_UNAVAILABLE");
            HttpContext.Response.Headers.CacheControl = "no-store";
            return View("~/Views/Shared/Reviews/_SummaryUnavailable.cshtml", (kind, roomTypeId));
        }
    }
}
