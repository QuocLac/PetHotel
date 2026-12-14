using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Web.Models.Grooming;
using PetHotel.Web.Models.Bookings;

namespace PetHotel.Web.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(14_000_000), RequestFormLimits(ValueCountLimit = 48, ValueLengthLimit = 4096)]
public abstract class GroomingWorkspaceController(SqlGroomingAppointments appointments, TimeProvider clock,
    IPetImageProcessor processor, IPetMediaStore media, string area) : Controller
{
    protected SqlGroomingAppointments Appointments { get; } = appointments;
    protected TimeProvider Clock { get; } = clock;
    protected Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    protected DateOnly Today => DateOnly.FromDateTime(GroomingRules.InVietnam(Clock.GetUtcNow().UtcDateTime));
    private string Root => $"/{area}/Grooming";
    private string Role => area.ToUpperInvariant();
    private bool HasActor => UserId != Guid.Empty;
    private GroomingActor Actor => new(UserId, Role);

    [HttpGet("")]
    public async Task<IActionResult> Index(DateOnly? date, int page = 1, CancellationToken ct = default)
    {
        if (!HasActor) return Forbid();
        if (!ModelState.IsValid || date?.Year is < 2000 or > 2100) return BadRequest();
        return await Schedule(Role == "STAFF" ? date ?? Today : date, page, ct);
    }

    protected async Task<IActionResult> Schedule(DateOnly? date, int page, CancellationToken ct, bool transfers = false)
    {
        ViewData["GroomingRoot"] = Root;
        ViewData["GroomingRole"] = Role;
        return View("~/Views/Shared/Grooming/Index.cshtml", await Appointments.List(Actor, date, page, ct, transfers));
    }

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Detail(Guid id, DateOnly? day, CancellationToken ct) =>
        DetailPage(id, day, ct);

    [HttpPost("{id:guid}/Action"), RequestSizeLimit(24_000)]
    public async Task<IActionResult> Action(Guid id, [FromForm] GroomingCommand command, [FromForm] string? reasonChoice, CancellationToken ct)
    {
        if (!HasActor) return Forbid();
        if (Role == "CUSTOMER" && command.Action == GroomingAction.Cancel && reasonChoice is not null)
        {
            var note = CancellationReasons.Resolve(reasonChoice, command.Note);
            if (string.IsNullOrWhiteSpace(note) || note.Length > 500)
            {
                TempData["GroomingNotice"] = "Hãy chọn lý do hủy hoặc mô tả ngắn khi chọn Khác.";
                return LocalRedirect($"/Customer/Grooming/{id:D}#grooming-cancel");
            }
            command = command with { Note = note };
        }
        if (!ModelState.IsValid || !Request.Form.ContainsKey(nameof(command.Action)) || !Enum.IsDefined(command.Action))
            return await DetailPage(id, null, ct, "Kiểm tra dữ liệu trong biểu mẫu.", 422);
        var result = await Appointments.Operate(Actor, id, command, ct);
        return await Finish(id, result, ct);
    }

    [HttpPost("{id:guid}/Payment"), RequestSizeLimit(24_000)]
    public async Task<IActionResult> Payment(Guid id, [FromForm] GroomingPaymentCommand command, CancellationToken ct)
    {
        if (!HasActor) return Forbid();
        if (!ModelState.IsValid || !Request.Form.ContainsKey(nameof(command.Action)) || !Enum.IsDefined(command.Action))
            return await DetailPage(id, null, ct, "Kiểm tra số tiền, mã tham chiếu và thao tác.", 422);
        return await Finish(id, await Appointments.Payment(Actor, id, command, ct), ct);
    }

    protected async Task<IActionResult> UploadPhoto(Guid id, string stage, IFormFile? photo, CancellationToken ct)
    {
        if (!HasActor) return Forbid();
        if (photo is null || photo.Length is <= 0 or > 2_000_000 || Request.Form.Files.Count != 1)
            return await DetailPage(id, null, ct, "Chọn một ảnh có dung lượng phù hợp.", 422);
        await using var input = photo.OpenReadStream();
        var result = await Appointments.UploadPhoto(Actor, id, stage,
            new(input, photo.FileName, photo.ContentType), processor, media, ct);
        return await Finish(id, result, ct);
    }

    [HttpGet("{id:guid}/Photos/{photoId:guid}")]
    public async Task<IActionResult> Photo(Guid id, Guid photoId, CancellationToken ct)
    {
        if (!HasActor) return Forbid();
        var photo = await Appointments.Photo(Actor, id, photoId, media, ct);
        if (photo is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(photo, "image/jpeg");
    }

    private async Task<IActionResult> DetailPage(Guid id, DateOnly? day, CancellationToken ct,
        string? message = null, int status = 200)
    {
        if (!HasActor) return Forbid();
        var detail = await Appointments.Detail(Actor, id, ct);
        if (detail is null) return NotFound();
        var planned = DateOnly.FromDateTime(GroomingRules.InVietnam(detail.Appointment.StartsAtUtc));
        var chosen = day is { Year: >= 2000 and <= 2100 } provided ? provided : planned < Today ? Today : planned;
        var selectable = Role is ("CUSTOMER" or "ADMIN") &&
            detail.Appointment.Status is (GroomingStatus.Pending or GroomingStatus.Confirmed);
        var slots = selectable ? await Appointments.Slots(chosen, detail.Appointment.PetId,
            detail.Appointment.Lines.Where(l => l.Status == GroomingLineStatus.Agreed).ToArray(), id, ct) : [];
        Response.StatusCode = status;
        return View("~/Views/Shared/Grooming/Detail.cshtml", new GroomingDetailPage(detail, Role, Root, message, chosen, slots));
    }

    private async Task<IActionResult> Finish(Guid id, GroomingResult result, CancellationToken ct)
    {
        if (result.Status == 404) return NotFound();
        if (!result.Succeeded) return await DetailPage(id, null, ct, result.Message, result.Status);
        TempData["GroomingNotice"] = result.Message;
        return Redirect($"{Root}/{id}");
    }
}
