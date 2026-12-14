using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Web.Models.Workspace;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Controllers;

[Authorize(Roles = "CUSTOMER,STAFF,ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WorkspaceController(IWebHostEnvironment environment) : Controller
{
    [HttpGet("/Workspace/Search")]
    public IActionResult Search(string? q, int page = 1)
    {
        var role = WorkspaceNavigation.Role(User);
        if (role.Length == 0) return StatusCode(403);
        if (!ModelState.IsValid || page is < 1 or > 1000 ||
            Request.Query.Any(k => !new[] { "q", "page" }.Contains(k.Key, StringComparer.OrdinalIgnoreCase) || k.Value.Count != 1)) return BadRequest();
        // Read the raw query before MVC's string binder converts whitespace to null.
        q = Request.Query.TryGetValue("q",out var raw)?raw.ToString():"";
        if (q.Length > 100 || q.Any(char.IsControl)) return BadRequest();
        q = q.Trim();
        var search = PlannedModuleCatalog.Fold(q);
        var filtered = WorkspaceNavigation.SearchDestinations(role)
            .Where(item => search.Length == 0 || PlannedModuleCatalog.Fold(item.SearchText).Contains(search, StringComparison.Ordinal))
            .OrderBy(m => m.Group, StringComparer.Ordinal)
            .ThenBy(m => m.Title, StringComparer.Ordinal).ThenBy(m => m.Href, StringComparer.Ordinal).ToArray();
        page = Math.Min(page, Math.Max(1, (filtered.Length + 11) / 12));
        return View(new WorkspaceSearchPage(q, role, filtered.Skip((page - 1) * 12).Take(12).ToArray(), filtered.Length, page));
    }

    [HttpGet("/Workspace/Modules/{featureId}")]
    public IActionResult Module(string featureId)
    {
        var role = WorkspaceNavigation.Role(User);
        if (role.Length == 0) return StatusCode(403);
        if (Request.Query.Count != 0) return BadRequest();
        var module = PlannedModuleCatalog.ForRole(role).SingleOrDefault(m => m.FeatureId == featureId);
        if (module is null) return NotFound();
        if (module.Available) return LocalRedirect(module.Href);
        if (!environment.IsDevelopment()) return NotFound();
        return View(new WorkspaceModulePage(module, role, WorkspaceNavigation.Links(role)));
    }
}
