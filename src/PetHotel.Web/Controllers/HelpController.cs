using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Web.Models.Help;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Controllers;

public sealed class HelpController(IPublicInformationReader information, ILogger<HelpController> logger) : Controller
{
    [HttpGet("/Help")]
    public async Task<IActionResult> Index(string? q, CancellationToken ct)
    {
        if (!ModelState.IsValid || q?.Length > 100 || Request.Query.Any(x => x.Key != "q" || x.Value.Count != 1)) return BadRequest();
        var query = q?.Trim() ?? "";
        PublicPolicy[] faq = [];
        var unavailable = false;
        try
        {
            var snapshot = await information.Read(ct);
            faq = snapshot.Policies.Where(x => x.ContentType == "FAQ_ITEM" && x.Current)
                .Where(x => HelpCatalog.Matches(query, x.Title, x.Body, x.Category)).ToArray();
        }
        catch (Exception error) when (!ct.IsCancellationRequested && SessionSecurity.Unavailable(error))
        {
            // Usage guides are static and safe. Do not present unavailable approved FAQ as empty.
            unavailable = true;
            logger.LogWarning("HELP_APPROVED_FAQ_UNAVAILABLE");
            Response.Headers.CacheControl = "no-store";
        }
        var articles = HelpCatalog.Articles.Where(x => HelpCatalog.Matches(query, x.Question, x.Answer, x.Category, string.Join(" ", x.Steps))).ToArray();
        return View(new HelpScreen(query, articles, faq, unavailable));
    }
}
