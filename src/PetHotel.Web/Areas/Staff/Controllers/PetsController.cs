using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Web.Areas.Customer.Models.Pets;
using PetHotel.Web.Areas.Staff.Models.Pets;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff"), Authorize(Roles = "STAFF"), AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 12, ValueLengthLimit = 2048)]
public sealed class PetsController(IPetSupportService support, IDataProtectionProvider protection, PetLookupThrottle throttle,PetHotel.Infrastructure.Application.Workspaces.IWorkspaceReader workspace) : PetControllerBase(protection)
{
    [HttpGet("/Staff/Pets/{id:guid}/Portrait/{kind}/{workId:guid}")]
    public async Task<IActionResult> Portrait(Guid id, string kind, Guid workId,
        [FromServices] IAssignedPetPortraitReader portraits, CancellationToken ct)
    {
        if (Request.Query.Count != 0 || kind is not ("BOOKING" or "STAY" or "SUPPORT"))
            return NotFound();
        var result = await portraits.Portrait(Actor(), id, new WorkLink(kind, workId), ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        return result.Success ? File(result.Data!, "image/jpeg") : StatusCode(result.Status);
    }

    [HttpGet("/Staff/Pets/Lookup")]
    [HttpGet("/Staff/Pets/Assigned")]
    public async Task<IActionResult> Lookup(int page=1,CancellationToken ct=default)
    {
        if(!ModelState.IsValid||Request.Query.Any(q=>!string.Equals(q.Key,"page",StringComparison.OrdinalIgnoreCase)||q.Value.Count!=1)||page<1||page>1000)return BadRequest();
        var model=await workspace.Read(PetHotel.Web.Navigation.WorkspaceNavigation.Actor(User,HttpContext.TraceIdentifier),page:page,ct:ct);
        Response.StatusCode=model.Status;return View("Assigned",model);
    }
    [HttpPost("/Staff/Pets/Lookup")]
    public async Task<IActionResult> Lookup([FromForm] StaffPetForm form, CancellationToken ct)
    {
        if (!await Allowed(["PetCode", "Reason", "WorkKind", "WorkId", "Page"], ct)) return BadRequest();
        var retry = throttle.RetryAfter(Actor().UserId);
        if (retry > 0) { Response.Headers.RetryAfter = retry.ToString(System.Globalization.CultureInfo.InvariantCulture); Response.StatusCode = 429; return View(new StaffPetPage(form, Message: "Có quá nhiều lượt tra cứu. Hãy chờ một chút rồi thử lại.")); }
        if (!ModelState.IsValid) { Response.StatusCode = 422; return View(new StaffPetPage(form)); }
        return await Read(form, ct);
    }
    [HttpPost("/Staff/Pets/{id:guid}/CorrectContactPhone")]
    public async Task<IActionResult> CorrectContactPhone(Guid id, [FromForm] StaffPetForm form, CancellationToken ct)
    {
        if (!await Allowed(["PetCode", "Reason", "WorkKind", "WorkId", "PhoneNumber", "AlternatePhone", "Version", "OwnerVersion", "Page"], ct)) return BadRequest();
        if (!ModelState.IsValid) return await Read(form, ct, 422);
        var result = await support.CorrectPhone(Actor(form.Reason), id, form.PetCode, form.Link(), form.PhoneNumber, form.AlternatePhone,
            Unprotect("pet:" + id, form.Version), Unprotect("staff-owner:" + id, form.OwnerVersion), ct);
        if (!result.Success) Errors(result);
        return await Read(form, ct, result.Status, result.Message, result.Success);
    }
    private async Task<IActionResult> Read(StaffPetForm form, CancellationToken ct, int status = 200, string? message = null, bool renew = false)
    {
        var result = await support.Lookup(Actor(form.Reason), form.PetCode, form.Link(), ct);
        if (!result.Success)
        {
            Errors(result); Response.StatusCode = result.Status;
            return View("Lookup", new StaffPetPage(form));
        }
        var version = await support.StaffContactVersion(Actor(form.Reason), result.Data!.Id, form.PetCode, form.Link(), ct);
        if (!version.Success) return Unavailable(version);
        if (status == 200 || renew)
        {
            ModelState.Clear();
            form.Version = Protect("pet:" + result.Data.Id, result.Data.Version);
            form.OwnerVersion = Protect("staff-owner:" + result.Data.Id, version.Data!.Version);
            form.PhoneNumber = result.Data.PreferredContact?.PhoneNumber;
            form.AlternatePhone = result.Data.PreferredContact?.AlternatePhone;
        }
        Response.StatusCode = status;
        return View("Lookup", new StaffPetPage(form, result.Data, message));
    }
}
