using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Web.Models.Support;
using PetHotel.Web.Security.Support;

namespace PetHotel.Web.Controllers;

[AllowAnonymous, AutoValidateAntiforgeryToken, SupportBodyLimit, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 16, ValueLengthLimit = 8192)]
public sealed class ContactController(ISupportService support, SupportFormProtection protection, AuthFingerprint fingerprint,
    IPublicInformationReader information, IPublicRoomCatalogReader catalog, SupportAdmission admission) : SupportMvcController(support, protection, fingerprint)
{
    private async Task<SupportScreen> ContactScreen(SupportFields? posted = null, string context = "DIRECT", string? room = null, DateOnly? arrivalDate = null, Guid? publicTypeId = null)
    {
        var actor = Actor(true); PublicInformationSnapshot snapshot;
        try { snapshot = await information.Read(Ct); }
        catch (Exception e) when (posted is not null && (PetHotel.Web.Security.Auth.SessionSecurity.Unavailable(e) || e is IOException or TimeoutException))
        {
            // Preserve only the caller's submitted draft, never stale commercial facts or a success receipt.
            snapshot = new(null, [], null, ["PHONE_CALL", "EMAIL"]);
        }
        var screen = new SupportScreen { Role = actor.Role, Information = snapshot, Form = posted ?? new(), Context = context, Room = room, ArrivalDate = arrivalDate, Posted = posted is not null };
        var dateQuery = arrivalDate is { } day ? "arrivalDate=" + day.ToString("yyyy-MM-dd") : "";
        screen.BackUrl = context switch { "ABOUT" => "/About", "ROOMS" => room is null ? "/Rooms" : "/Rooms/" + Uri.EscapeDataString(room) + (dateQuery == "" ? "" : "?" + dateQuery),
            "PRICING" => "/Pricing" + (publicTypeId is { } typeId ? "?typeId=" + typeId + (dateQuery == "" ? "" : "&" + dateQuery) : dateQuery == "" ? "" : "?" + dateQuery), "POLICIES" => "/Policies", _ => null };
        if (posted is null && actor.Role is "CUSTOMER" or "ANONYMOUS")
        {
            var issued = await Support.Form(actor, "CREATE", Guid.Empty, Ct);
            if (issued.Success && issued.Value is not null)
            {
                screen.Form.Intent = Protection.Protect(issued.Value.Intent, context, room, arrivalDate, publicTypeId);
                screen.Form.ContactName = issued.Value.Name ?? ""; screen.Form.ContactPhone = issued.Value.Phone ?? ""; screen.Form.ContactEmail = issued.Value.Email ?? "";
            }
            else if (issued.Status == 503) Response.StatusCode = 503;
        }
        return screen;
    }
    [HttpGet("/Contact")]
    public Task<IActionResult> Index(string? context, string? room, string? arrivalDate) => Safe(async () =>
    {
        if (!Query("context", "room", "arrivalDate") || context is not (null or "DIRECT" or "ABOUT" or "ROOMS" or "PRICING" or "POLICIES")) return BadRequest();
        DateOnly? date = null; Guid? publicTypeId = null;
        if (arrivalDate is not null) { if (context is not ("ROOMS" or "PRICING") || !DateOnly.TryParseExact(arrivalDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day)) return BadRequest(); date = day; }
        if (room is not null)
        {
            if (context is not ("ROOMS" or "PRICING") || room.Length > 160) return BadRequest();
            var selected = await catalog.Detail(room, date, Ct); if (selected is null) return BadRequest(); publicTypeId = selected.Type.Id;
        }
        return View(await ContactScreen(context: context ?? "DIRECT", room: room, arrivalDate: date, publicTypeId: publicTypeId));
    });
    [HttpPost("/Contact/SupportRequests")]
    public Task<IActionResult> Submit() => Safe(async () =>
    {
        if (!Query()) return BadRequest();
        var fields = await SupportFields.Read(Request, "ContactName", "ContactPhone", "ContactEmail", "PreferredChannel", "TopicSummary", "PurposeAcknowledged");
        if (fields is null) return BadRequest(); var envelope = Protection.Read(fields.Intent); if (envelope is null) return BadRequest();
        var actor = Actor(); if (actor.Role is not ("ANONYMOUS" or "CUSTOMER")) return Forbid();
        var delay = admission.Admit("ip:" + (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"));
        if (delay == 0) delay = admission.Admit("actor:" + actor.Binding, 5);
        SupportResult<SupportReceipt> result;
        if (delay > 0) { Response.Headers.RetryAfter = delay.ToString(); result = new(429, Message: "Bạn đã gửi liên tiếp nhiều yêu cầu. Vui lòng đợi một phút; nội dung đang nhập vẫn được giữ."); }
        else result = await Support.Create(actor, fields.Submission(), envelope.Intent, Ct);
        if (result.Success && result.Value is not null)
        { Protection.Receipt(HttpContext, result.Value); Response.StatusCode = 303; Response.Headers.Location = "/Contact/Received"; return new EmptyResult(); }
        var screen = await ContactScreen(fields, envelope.Context, envelope.Room, envelope.ArrivalDate, envelope.PublicTypeId);
        fields.Error = result.Message ?? "Hãy kiểm tra các thông tin bên dưới."; fields.CommitUnknown = result.CommitUnknown;
        if (result.Errors is not null) foreach (var item in result.Errors) ModelState.AddModelError(item.Key, item.Value);
        if (result.Status == 409 && !result.CommitUnknown)
        {
            var current = await Support.Form(actor, "CREATE", Guid.Empty, Ct);
            if (current.Success && current.Value is not null) fields.Intent = Protection.Protect(current.Value.Intent, envelope.Context, envelope.Room, envelope.ArrivalDate, envelope.PublicTypeId);
            fields.PurposeAcknowledged = false;
        }
        Response.StatusCode = result.Status; return View("Index", screen);
    });
    [HttpGet("/Contact/Received")]
    public IActionResult Received()
    {
        if (!Query()) return BadRequest(); var receipt = Protection.Receipt(HttpContext);
        if (receipt is null) return NotFound(); return View(new SupportScreen { Receipt = receipt, Role = Actor().Role });
    }
}
