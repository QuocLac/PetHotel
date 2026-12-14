using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Workspaces;
using PetHotel.Web.Navigation;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "ADMIN"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class BusinessWorkspaceController : Controller
{
    protected WorkspaceActor Actor => WorkspaceNavigation.Actor(User, HttpContext.TraceIdentifier);

    protected IActionResult AfterWrite(InventoryResult result, string success, string path)
    {
        if (result.Status == 403) return Forbid();
        if (result.Status == 404) return NotFound();
        TempData[result.Success ? "BusinessSuccess" : "BusinessError"] = result.Success ? success : result.Message;
        return LocalRedirect(path);
    }

    protected IActionResult InvalidForm(string path) =>
        AfterWrite(new(422, "Kiểm tra các thông tin đã nhập rồi gửi lại."), "", path);

    protected static bool TryMonth(string? value, out DateOnly month) =>
        DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out month);
}
