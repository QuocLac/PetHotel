using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.DataProtection;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Web.Models.Profile;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Controllers;

[Authorize, AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(AvatarRules.MaxBytes + 16384)]
[RequestFormLimits(MultipartBodyLengthLimit = AvatarRules.MaxBytes + 16384, ValueCountLimit = 4, ValueLengthLimit = 4096, MultipartHeadersLengthLimit = 4096)]
public sealed class AvatarController(IAvatarService avatars, IWebHostEnvironment environment, IPersonalProfileService profiles, IDataProtectionProvider protection) : Controller
{
    private AvatarActor Actor => new(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty,
        User.FindFirstValue(SessionSecurity.Stamp) ?? "", User.FindAll(ClaimTypes.Role).Count() == 1 ? User.FindFirstValue(ClaimTypes.Role) ?? "" : "",
        Admission.Address(HttpContext), HttpContext.TraceIdentifier);

    [HttpGet("/Account/Avatar/{id:guid?}")]
    public async Task<IActionResult> Image(Guid? id, CancellationToken ct)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        try
        {
            var bytes = await avatars.Image(Actor, id ?? Actor.Id, ct);
            return bytes is null
                ? PhysicalFile(Path.Combine(environment.WebRootPath, "images", "site", "avatar-default.svg"), "image/svg+xml")
                : File(bytes, "image/jpeg");
        }
        catch (AvatarDeniedException) { return StatusCode(403); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return StatusCode(503); }
    }
    [HttpPost("/Account/Profile/Avatar")]
    public async Task<IActionResult> Upload(AvatarForm form, CancellationToken ct)
    {
        if (Request.ContentLength > AvatarRules.MaxBytes + 16384) return StatusCode(413);
        if (form.Image is null || !AvatarRules.ValidLength(form.Image.Length))
            ModelState.AddModelError(nameof(form.Image), "Vui lòng chọn ảnh JPG hoặc PNG tối đa 2 MB.");
        if (!ModelState.IsValid) return await Page(ct, 422, form);
        try
        {
            await using var stream = form.Image!.OpenReadStream();
            return await Complete(await avatars.Replace(Actor, form.Version, stream, form.Image.FileName, form.Image.ContentType, ct), ct, form);
        }
        catch (AvatarInvalidException ex) { ModelState.AddModelError(nameof(form.Image), ex.Message); return await Page(ct, 422, form); }
        catch (AvatarBusyException) { return await Busy(ct, 429, form); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || SessionSecurity.Unavailable(ex)) { return await Busy(ct, 503, form); }
    }
    [HttpPost("/Account/Profile/Avatar/Delete")]
    public async Task<IActionResult> Delete(AvatarForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await Page(ct, 422, form);
        try { return await Complete(await avatars.Remove(Actor, form.Version, ct), ct, form); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || SessionSecurity.Unavailable(ex)) { return await Busy(ct, 503, form); }
    }
    [HttpGet("/Account/Profile/Avatar"), HttpGet("/Account/Profile/Avatar/Delete")]
    public IActionResult PostOnly() { Response.Headers.Allow = "POST"; return StatusCode(405); }
    private async Task<IActionResult> Complete(AvatarResult result, CancellationToken ct, AvatarForm form)
    {
        if (result.Status == 403) return StatusCode(403);
        if (result.Status != 200) { ModelState.AddModelError("", result.Message); return await Page(ct, result.Status, form); }
        TempData["AvatarSuccess"] = result.Message;
        return RedirectToAction("Index", "Profile", new { area = "" });
    }
    private Task<IActionResult> Busy(CancellationToken ct, int status, AvatarForm form)
    {
        Response.Headers.RetryAfter = "5";
        ModelState.AddModelError("", "Tạm thời chưa thể lưu ảnh. Hãy tải lại hồ sơ để kiểm tra trước khi thử lại.");
        return Page(ct, status, form);
    }
    private async Task<IActionResult> Page(CancellationToken ct, int status = 200, AvatarForm? submitted = null)
    {
        if (ModelState[nameof(AvatarForm.Version)]?.Errors.Count > 0)
        {
            ModelState.Remove(nameof(AvatarForm.Version));
            ModelState.AddModelError(nameof(AvatarForm.Version), "Biểu mẫu không còn hợp lệ. Vui lòng tải lại hồ sơ.");
        }
        var actor = Actor;
        var profile = await new ProfilePagePresenter(profiles, protection).Build(new(actor.Id, actor.Stamp, actor.Role, actor.Ip, actor.Correlation), ct, submittedAvatar: submitted, status: status);
        if (profile is null) return StatusCode(403);
        Response.StatusCode = status;
        ViewData["SpatialStation"] = "Profile";
        return View("~/Views/Profile/Index.cshtml", profile);
    }
}
