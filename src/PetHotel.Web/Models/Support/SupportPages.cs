using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Web.Security.Auth;
using PetHotel.Web.Security.Support;

namespace PetHotel.Web.Models.Support;

public sealed class SupportScreen
{
    public PublicInformationSnapshot? Information { get; set; }
    public SupportFields Form { get; set; } = new();
    public SupportPage? Page { get; set; }
    public SupportDetail? Detail { get; set; }
    public SupportReceipt? Receipt { get; set; }
    public IReadOnlyList<SupportStaff> Staff { get; set; } = [];
    public Dictionary<string, string> Tokens { get; set; } = new(StringComparer.Ordinal);
    public string Context { get; set; } = "DIRECT";
    public string? Room { get; set; }
    public DateOnly? ArrivalDate { get; set; }
    public string? BackUrl { get; set; }
    public string Role { get; set; } = "ANONYMOUS";
    public bool Posted { get; set; }
    public static string Time(DateTime value) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc),
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    public string Root => Role is "ADMIN" ? "/Admin/Support" : Role == "STAFF" ? "/Staff/Support" : "/Customer/Support";
}

public abstract class SupportMvcController(ISupportService support, SupportFormProtection protection, AuthFingerprint fingerprint) : Controller
{
    protected ISupportService Support => support;
    protected SupportFormProtection Protection => protection;
    protected CancellationToken Ct => HttpContext.RequestAborted;
    protected SupportActor Actor(bool issue = false)
    {
        var roles = User.FindAll(ClaimTypes.Role).Select(x => x.Value).ToArray();
        var authenticated = User.Identity?.IsAuthenticated == true;
        var role = authenticated ? roles.Length == 1 ? roles[0] : "" : "ANONYMOUS";
        Guid? id = authenticated && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var key) ? key : null;
        var stamp = User.FindFirstValue(SessionSecurity.Stamp) ?? "";
        var binding = authenticated ? fingerprint.Hash(id + ":" + stamp) : protection.BrowserKey(HttpContext, issue) ?? "";
        return new(id, role, stamp, binding, fingerprint.Hash(HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"), fingerprint.Version);
    }
    protected bool Query(params string[] names) => Request.Query.All(x => names.Contains(x.Key, StringComparer.Ordinal) && x.Value.Count == 1);
    protected async Task<IActionResult> Safe(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (OperationCanceledException) { return StatusCode(499); }
        catch (Exception e) when (SessionSecurity.Unavailable(e) || e is IOException or TimeoutException)
        { Response.StatusCode = 503; return Content("Hỗ trợ đang tạm gián đoạn. Vui lòng quay lại sau ít phút.", "text/plain; charset=utf-8"); }
    }
    protected async Task<IActionResult> Queue(string view, string? status, Guid? assignee, string? code, int page, int size) => await Safe(async () =>
    {
        if (!ModelState.IsValid || !Query(Actor().Role == "ADMIN" ? ["status", "assignee", "code", "page", "size"] : ["status", "code", "page", "size"])) return BadRequest();
        var actor = Actor(); var result = await support.List(actor, new(string.IsNullOrEmpty(status) ? null : status, assignee, code, page, size), Ct);
        if (!result.Success) return StatusCode(result.Status);
        return View(view, new SupportScreen { Role = actor.Role, Page = result.Value });
    });
    protected async Task<SupportScreen?> Screen(Guid id, SupportFields? fields = null)
    {
        var actor = Actor(); var result = await support.Detail(actor, id, Ct);
        if (!result.Success || result.Value is null) { Response.StatusCode = result.Status; return null; }
        var screen = new SupportScreen { Role = actor.Role, Detail = result.Value, Form = fields ?? new(), Posted = fields is not null };
        var actions = actor.Role switch { "ADMIN" => new[] { result.Value.Row.Assigned ? "REASSIGN" : "ASSIGN", "CLOSE" }, "STAFF" => new[] { "START", "RESOLVE" }, _ => new[] { "CANCEL" } };
        foreach (var action in actions)
        {
            var issued = await support.Form(actor, action, id, Ct);
            if (issued.Success && issued.Value is not null) screen.Tokens[action] = protection.Protect(issued.Value.Intent);
        }
        if (actor.Role == "ADMIN")
        {
            var staff = await support.Staff(actor, Ct); if (staff.Success) screen.Staff = staff.Value ?? [];
        }
        else if (actor.Role == "STAFF")
        {
            var queue = await support.List(actor, new(), Ct);
            if (queue.Success) screen.Page = queue.Value;
        }
        return screen;
    }
    protected Task<IActionResult> Ticket(string view, Guid id) => Safe(async () =>
    {
        if (!Query()) return BadRequest(); var screen = await Screen(id);
        return screen is null ? StatusCode(Response.StatusCode) : View(view, screen);
    });
    protected Task<IActionResult> Change(string view, Guid id, string action) => Safe(async () =>
    {
        string[] names = action switch { "ASSIGN" => ["StaffUserId"], "REASSIGN" => ["StaffUserId", "ReasonCode"], "RESOLVE" => ["StaffResolutionNote"], "CLOSE" => ["ReasonCode"], _ => [] };
        if (!Query()) return BadRequest();
        var fields = await SupportFields.Read(Request, names); if (fields is null) return BadRequest();
        var envelope = protection.Read(fields.Intent); if (envelope is null) return BadRequest();
        Guid? assignee = null;
        if (fields.StaffUserId != "") { if (!Guid.TryParse(fields.StaffUserId, out var sid) || sid == Guid.Empty) return BadRequest(); assignee = sid; }
        var result = await support.Change(Actor(), id, new(action, assignee,
            action is "REASSIGN" or "CLOSE" ? fields.ReasonCode : null, action == "RESOLVE" ? fields.StaffResolutionNote : null), envelope.Intent, Ct);
        if (result.Success)
        {
            var path = Actor().Role == "STAFF" && action == "RESOLVE" ? "/Staff/Support" : new SupportScreen { Role = Actor().Role }.Root + "/" + id;
            Response.StatusCode = 303; Response.Headers.Location = path; return new EmptyResult();
        }
        var screen = await Screen(id, fields);
        if (screen is null) return StatusCode(result.Status);
        fields.Error = result.Message ?? "Chưa thể thực hiện thao tác. Hãy xem lại thông tin."; fields.CommitUnknown = result.CommitUnknown;
        if (result.Errors is not null) foreach (var error in result.Errors) ModelState.AddModelError(error.Key, error.Value);
        // Keep the original operation on validation/outage; stale/expired conflicts offer an explicit fresh read.
        if (result.Status != 409 && screen.Tokens.ContainsKey(action)) screen.Tokens[action] = fields.Intent;
        Response.StatusCode = result.Status; return View(view, screen);
    });
}
