using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Web.Models.Profile;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Controllers;

[Authorize, AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(IPersonalProfileService profiles, IDataProtectionProvider protection) : Controller
{
    private ProfileActor Actor => new(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty,
        User.FindFirstValue(SessionSecurity.Stamp) ?? "", User.FindAll(ClaimTypes.Role).Count() == 1 ? User.FindFirstValue(ClaimTypes.Role) ?? "" : "",
        Admission.Address(HttpContext), HttpContext.TraceIdentifier);
    private ProfilePagePresenter Presenter => new(profiles, protection);

    [HttpGet("/Account/Profile")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (Request.Query.Count != 0) return BadRequest();
        return await Page(ct);
    }
    [HttpPost("/Account/Profile/Personal"), RequestSizeLimit(16384)]
    [RequestFormLimits(ValueCountLimit = 8, ValueLengthLimit = 4096, KeyLengthLimit = 100)]
    public async Task<IActionResult> UpdatePersonal([FromForm] PersonalProfileForm form, CancellationToken ct)
    {
        if (Request.ContentLength > 16384) return StatusCode(413);
        if (!Request.HasFormContentType || Request.Query.Count != 0) return BadRequest();
        if (!PersonalProfileRules.Internal(Actor.Role)) return StatusCode(403);
        var posted = await Request.ReadFormAsync(ct);
        string[] allowed = ["FullName", "PhoneNumber", "Version", "__RequestVerificationToken"];
        if (posted.Files.Count != 0 || posted.Any(x => !allowed.Contains(x.Key, StringComparer.Ordinal) || x.Value.Count != 1)) return BadRequest();
        if (PersonalProfileRules.Name(form.FullName) is null) ModelState.AddModelError(nameof(form.FullName), "Nhập họ tên từ 1 đến 150 ký tự, không có ký tự điều khiển.");
        if (!PersonalProfileRules.Phone(form.PhoneNumber, out _)) ModelState.AddModelError(nameof(form.PhoneNumber), "Số liên hệ gồm 8–15 chữ số, có thể bắt đầu bằng dấu +.");
        if (!ModelState.IsValid) return await Page(ct, 422, form);
        var version = Presenter.Unprotect(Actor, form.Version);
        var result = version is null ? new ProfileResult(409, "Biểu mẫu không còn hợp lệ. Hãy tải lại hồ sơ để kiểm tra thông tin.")
            : await profiles.Update(Actor, new(form.FullName, form.PhoneNumber, version), ct);
        if (result.Status == 403) return StatusCode(403);
        if (result.Status == 200)
        {
            TempData["ProfileSuccess"] = result.Message;
            Response.Headers.Location = "/Account/Profile";
            return StatusCode(303);
        }
        ModelState.AddModelError("", result.Message);
        if (result.Status == 503) Response.Headers.RetryAfter = "5";
        return await Page(ct, result.Status, form);
    }
    [HttpGet("/Account/Profile/Personal")]
    public IActionResult PostOnly() { Response.Headers.Allow = "POST"; return StatusCode(405); }

    private async Task<IActionResult> Page(CancellationToken ct, int status = 200, PersonalProfileForm? submitted = null)
    {
        var model = await Presenter.Build(Actor, ct, submitted, status: status);
        if (model is null) return StatusCode(403);
        Response.StatusCode = status;
        ViewData["SpatialStation"] = "Profile";
        return View("~/Views/Profile/Index.cshtml", model);
    }
}
