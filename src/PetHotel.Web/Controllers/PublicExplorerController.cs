using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Web.Models.Workspace;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Controllers;

/// <summary>Public function discovery only. Never searches accounts or pet records.</summary>
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicExplorerController(IWebHostEnvironment environment) : Controller
{
    [HttpGet("/Explore")]
    public IActionResult Search(string? q, int page = 1)
    {
        if (!ModelState.IsValid || page is < 1 or > 1000 ||
            Request.Query.Any(k => !new[] { "q", "page" }.Contains(k.Key, StringComparer.OrdinalIgnoreCase) || k.Value.Count != 1)) return BadRequest();
        q = Request.Query.TryGetValue("q", out var raw) ? raw.ToString() : "";
        if (q.Length > 100 || q.Any(char.IsControl)) return BadRequest();
        q = q.Trim();
        var search = PlannedModuleCatalog.Fold(q);
        var entries = PlannedModuleCatalog.PublicDestinations.Where(m => search.Length == 0 ||
                PlannedModuleCatalog.Fold(m.SearchText).Contains(search, StringComparison.Ordinal))
            .OrderByDescending(m => m.Available).ThenBy(m => m.Group, StringComparer.Ordinal)
            .ThenBy(m => m.Title, StringComparer.Ordinal).ThenBy(m => m.Href, StringComparer.Ordinal).ToArray();
        page = Math.Min(page, Math.Max(1, (entries.Length + 11) / 12));
        return View("~/Views/Workspace/Search.cshtml", new WorkspaceSearchPage(q, "PUBLIC",
            entries.Skip((page - 1) * 12).Take(12).ToArray(), entries.Length, page, SearchPath: "/Explore"));
    }

    [HttpGet("/Explore/Modules/{featureId}")]
    public IActionResult Module(string featureId)
    {
        if (Request.Query.Count != 0) return BadRequest();
        if(featureId=="PUB-02")return LocalRedirect("/Rooms");
        if(featureId=="PUB-03")return LocalRedirect("/Pricing");
        if(featureId=="PUB-01")return LocalRedirect("/About");
        if(featureId=="PUB-04"||featureId=="NOTI-03")return LocalRedirect("/Contact");
        var module = PlannedModuleCatalog.PublicDestinations.SingleOrDefault(m => !m.Available && m.FeatureId == featureId);
        if (module is null || !environment.IsDevelopment()) return NotFound();
        WorkspaceLink[] liveTools =
        [
            new("Trang MyPet", "/", "home", "Khám phá khách sạn dành cho bé."),
            new("Đăng nhập", "/Account/Login", "user", "Trở lại không gian của bạn."),
            new("Tạo tài khoản", "/Account/Register", "plus", "Bắt đầu cùng MyPet.")
        ];
        return View("~/Views/Workspace/Module.cshtml", new WorkspaceModulePage(module, "PUBLIC", liveTools));
    }
}
