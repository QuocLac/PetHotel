using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Reviews;
using PetHotel.Infrastructure.Persistence.Reviews;
using PetHotel.Web.Models.Reviews;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.ViewComponents;

public sealed class ReviewEntryViewComponent(SqlReviewWorkspace workspace, ILogger<ReviewEntryViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string kind, Guid sourceId)
    {
        if (!UserClaimsPrincipal.IsInRole("CUSTOMER") ||
            !Guid.TryParse(UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier), out var user) ||
            ReviewDisplay.Parse(kind) is not ReviewSource source)
            return Content("");

        try
        {
            var detail = await workspace.Detail(user, "CUSTOMER", source, sourceId, HttpContext.RequestAborted);
            if (detail is null || detail.ReviewId is null && detail.Eligibility?.State == ReviewEligibilityState.NotEligible)
                return Content("");
            return View("~/Views/Shared/Reviews/_Entry.cshtml", detail);
        }
        catch (Exception ex) when (SessionSecurity.Unavailable(ex))
        {
            logger.LogWarning(ex, "Optional review action unavailable on {ReviewSource} details", source);
            return Content("");
        }
    }
}
