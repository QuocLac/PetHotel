using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Web.Areas.Customer.Models.Pets;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Authorize(Roles = "CUSTOMER"), AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 24, ValueLengthLimit = 2048)]
public sealed class PetsController(IPetProfileService pets, IEmergencyContactService contacts, IDataProtectionProvider protection, IPetMediaService? media = null) : PetControllerBase(protection)
{
    [HttpGet("/Customer/Pets")]
    public async Task<IActionResult> Index(bool archived = false, int page = 1, CancellationToken ct = default)
    {
        if (Request.Query.Keys.Any(k => k is not ("archived" or "page")) || !ModelState.IsValid) return BadRequest();
        var result = await pets.List(Actor(), archived, page, ct);
        if (!result.Success) return Unavailable(result);
        ViewData["Archived"] = archived;
        return View(result.Data);
    }
    [HttpGet("/Customer/Pets/New")]
    public Task<IActionResult> New(string? returnUrl, CancellationToken ct)
    {
        var booking = BookingReturn(returnUrl);
        if (Request.Query.Any(item => item.Key != "returnUrl" || item.Value.Count != 1) ||
            Request.Query.Count != 0 && booking is null)
            return Task.FromResult<IActionResult>(BadRequest());
        return Editor(null, new(), ct, booking: booking);
    }
    [HttpPost("/Customer/Pets")]
    public async Task<IActionResult> Create([FromForm] PetForm form, [FromForm] string? returnUrl, CancellationToken ct)
    {
        if (!await Allowed(PetForm.Fields.Append("returnUrl"), ct)) return BadRequest();
        var booking = BookingReturn(returnUrl);
        if (!ModelState.IsValid) return await Editor(null, form, ct, 422, booking);
        var list = await contacts.ListContacts(Actor(), ct: ct);
        if (!list.Success) return Unavailable(list);
        var result = await pets.Create(Actor(form.Reason), form.Input(), Unprotect("owner:" + list.Data!.OwnerId, form.Version), ct: ct);
        if (result.Success)
        {
            if (booking is null) return Go("/Customer/Pets/" + result.Data!.Id, result.Message);
            TempData["BookingPetAdded"] = "Đã thêm hồ sơ. Hãy chọn bé để tiếp tục đặt dịch vụ.";
            return Go(booking);
        }
        Errors(result); return await Editor(null, form, ct, result.Status, booking);
    }

    private string? BookingReturn(string? url) =>
        url is not null && Url.IsLocalUrl(url) &&
        (url == "/Customer/Grooming/New" || url.StartsWith("/Customer/Grooming/New?", StringComparison.Ordinal) ||
            url.StartsWith("/Customer/Bookings/New?", StringComparison.Ordinal)) ? url : null;
    [HttpGet("/Customer/Pets/{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct, int albumPage = 1)
    {
        if (!ModelState.IsValid || albumPage is < 1 or > 1000 || Request.Query.Any(k => k.Key != "albumPage" || k.Value.Count != 1)) return BadRequest();
        var result = await pets.Detail(Actor(), id, ct: ct);
        return result.Success ? View("Detail", await MediaJournal(result.Data!, albumPage, ct)) : Unavailable(result);
    }
    private async Task<PetJournalPage> MediaJournal(PetDetail detail, int albumPage, CancellationToken ct, string? message = null)
    {
        var page = Journal(detail, message: message);
        if (media is null) return page with { MediaMessage = "Chưa tải được album của bé. Hãy quay lại sau." };
        var photos = await media.List(Actor(), detail.Pet.Id, albumPage, ct);
        var token = photos.Success ? Protect("pet-media:" + detail.Pet.Id, photos.Data!.Version) : null;
        if (Response.StatusCode == 409 && Request.HasFormContentType && Request.Form.TryGetValue("Version", out var stale)) token = stale.ToString();
        return page with { Photos = photos.Data, MediaVersion = token, MediaMessage = photos.Message ?? (photos.Success ? null : "Chưa tải được album. Hãy thử lại sau.") };
    }
    [HttpGet("/Customer/Pets/{id:guid}/Photos/{photoId:guid}")]
    public async Task<IActionResult> Photo(Guid id, Guid photoId, string size = "thumb", CancellationToken ct = default)
    {
        if (size is not ("thumb" or "full") || Request.Query.Any(k => k.Key != "size" || k.Value.Count != 1)) return BadRequest();
        if (media is null) return StatusCode(503);
        var result = await media.Image(Actor(), id, photoId, size == "thumb", ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        return result.Success ? File(result.Data!, "image/jpeg") : StatusCode(result.Status);
    }
    private async Task<bool> MediaFields(string[] fields, bool files, CancellationToken ct)
    {
        if (!Request.HasFormContentType || Request.Query.Count != 0) return false;
        var form = await Request.ReadFormAsync(ct);
        return form.All(k => fields.Contains(k.Key, StringComparer.Ordinal) && k.Value.Count == 1 || k.Key == "__RequestVerificationToken" && k.Value.Count == 1)
            && (files ? form.Files.Count is >= 1 and <= PetMediaRules.MaxFiles && form.Files.All(f => f.Name == "Files" && f.Length is > 0 and <= 2 * 1024 * 1024) : form.Files.Count == 0);
    }
    [HttpPost("/Customer/Pets/{id:guid}/Photos")]
    [RequestSizeLimit(11 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 11 * 1024 * 1024, ValueCountLimit = 8, ValueLengthLimit = 2048)]
    public async Task<IActionResult> UploadPhotos(Guid id, [FromForm] PetPhotoForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await MediaFields(["Version", "Caption", "UseAsAvatar"], true, ct)) return BadRequest();
        if (media is null) return StatusCode(503);
        var streams = new List<Stream>();
        try
        {
            var files = form.Files.Select(f => { var stream = f.OpenReadStream(); streams.Add(stream); return new PetPhotoUpload(stream, f.FileName, f.ContentType); }).ToArray();
            var result = await media.Upload(Actor(), id, Unprotect("pet-media:" + id, form.Version), files, form.Caption, form.UseAsAvatar, ct);
            return await MediaResult(id, result, ct);
        }
        finally { foreach (var stream in streams) await stream.DisposeAsync(); }
    }
    [HttpPost("/Customer/Pets/{id:guid}/Avatar")]
    public async Task<IActionResult> SelectAvatar(Guid id, [FromForm] PetPhotoStateForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await MediaFields(["Version", "PhotoId"], false, ct)) return BadRequest();
        if (media is null) return StatusCode(503);
        return await MediaResult(id, await media.SelectAvatar(Actor(), id, form.PhotoId, Unprotect("pet-media:" + id, form.Version), ct), ct);
    }
    [HttpPost("/Customer/Pets/{id:guid}/Photos/{photoId:guid}/Remove")]
    public async Task<IActionResult> RemovePhoto(Guid id, Guid photoId, [FromForm] PetPhotoStateForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await MediaFields(["Version"], false, ct)) return BadRequest();
        if (media is null) return StatusCode(503);
        return await MediaResult(id, await media.Remove(Actor(), id, photoId, Unprotect("pet-media:" + id, form.Version), ct), ct);
    }
    private async Task<IActionResult> MediaResult(Guid id, PetResult<bool> result, CancellationToken ct)
    {
        if (result.Success) return Go("/Customer/Pets/" + id + "#pet-album", result.Message);
        if (result.Status is 403 or 404) return Unavailable(result);
        var detail = await pets.Detail(Actor(), id, ct: ct); if (!detail.Success) return Unavailable(detail);
        Errors(result); Response.StatusCode = result.Status;
        return View("Detail", await MediaJournal(detail.Data!, 1, ct, result.Message));
    }
    [HttpGet("/Customer/Pets/{id:guid}/Edit")]
    public Task<IActionResult> Edit(Guid id, CancellationToken ct) => Editor(id, null, ct);
    [HttpPost("/Customer/Pets/{id:guid}/Edit")]
    public async Task<IActionResult> Edit(Guid id, [FromForm] PetForm form, CancellationToken ct)
    {
        if (!await Allowed(PetForm.Fields, ct)) return BadRequest();
        if (!ModelState.IsValid) return await Editor(id, form, ct, 422);
        var result = await pets.Update(Actor(form.Reason), id, form.Input(), Unprotect("pet:" + id, form.Version), ct: ct);
        if (result.Success) return Go("/Customer/Pets/" + id, result.Message);
        Errors(result); return await Editor(id, form, ct, result.Status);
    }
    [HttpPost("/Customer/Pets/{id:guid}/Archive")]
    public Task<IActionResult> Archive(Guid id, [FromForm] PetStateForm form, CancellationToken ct) => ChangeState(id, false, form, ct);
    [HttpPost("/Customer/Pets/{id:guid}/Restore")]
    public Task<IActionResult> Restore(Guid id, [FromForm] PetStateForm form, CancellationToken ct) => ChangeState(id, true, form, ct);
    private async Task<IActionResult> ChangeState(Guid id, bool active, PetStateForm form, CancellationToken ct)
    {
        if (!await Allowed(["Version", "Reason"], ct) || !ModelState.IsValid) return BadRequest();
        var result = await pets.State(Actor(form.Reason), id, active, Unprotect("pet:" + id, form.Version), ct: ct);
        return result.Success ? Go("/Customer/Pets/" + id, result.Message) : await FailedJournal(id, result, ct);
    }
    [HttpPost("/Customer/Pets/{id:guid}/PreferredContact")]
    public async Task<IActionResult> PreferredContact(Guid id, [FromForm] PreferenceForm form, CancellationToken ct)
    {
        if (!await Allowed(["ContactId", "Version", "OwnerVersion", "Reason"], ct) || !ModelState.IsValid) return BadRequest();
        var detail = await pets.Detail(Actor(), id, ct: ct);
        if (!detail.Success) return Unavailable(detail);
        var result = await contacts.Preferred(Actor(form.Reason), id, form.ContactId, Unprotect("pet:" + id, form.Version),
            Unprotect("owner:" + detail.Data!.Pet.OwnerId, form.OwnerVersion), ct: ct);
        return result.Success ? Go("/Customer/Pets/" + id + "#pet-contacts", result.Message) : await FailedJournal(id, result, ct);
    }
    private async Task<IActionResult> FailedJournal(Guid id, PetResult<PetData> result, CancellationToken ct)
    {
        var current = await pets.Detail(Actor(), id, ct: ct);
        if (!current.Success) return Unavailable(current);
        Errors(result); Response.StatusCode = result.Status;
        // Stale tokens stay in ModelState; a deliberate reload is required before retry.
        return View("Detail", await MediaJournal(current.Data!, 1, ct, result.Message));
    }
    private async Task<IActionResult> Editor(Guid? id, PetForm? form, CancellationToken ct, int status = 200, string? booking = null)
    {
        if (Request.Query.Count != 0 && booking is null) return BadRequest();
        var list = await contacts.ListContacts(Actor(), ct: ct);
        if (!list.Success) return Unavailable(list);
        if (id is { } value)
        {
            var detail = await pets.Detail(Actor(), value, ct: ct);
            if (!detail.Success) return Unavailable(detail);
            if (!detail.Data!.Pet.IsActive) return Unavailable(new PetResult<PetData>(422, Message: "Hồ sơ đã lưu trữ. Hãy khôi phục trước khi chỉnh sửa."));
            form ??= PetForm.From(detail.Data.Pet, Protect("pet:" + value, detail.Data.Pet.Version));
        }
        else if (string.IsNullOrEmpty(form?.Version) && status == 200) { form ??= new(); form.Version = Protect("owner:" + list.Data!.OwnerId, list.Data.Version); }
        Response.StatusCode = status;
        return View("Editor", new PetEditorPage(form ?? new(), list.Data!.Items, id is null ? "/Customer/Pets" : $"/Customer/Pets/{id}/Edit", id,
            Message: status == 409 ? "Hãy mở lại hồ sơ hiện tại trước khi thử lưu. Nội dung chưa lưu của bạn vẫn ở bên dưới." : null,
            Back: booking ?? (id is null ? "/Customer/Pets" : "/Customer/Pets/" + id), BookingReturn: booking));
    }
}
