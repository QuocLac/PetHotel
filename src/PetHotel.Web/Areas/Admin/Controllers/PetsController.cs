using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Web.Areas.Admin.Models.Pets;
using PetHotel.Web.Areas.Customer.Models.Pets;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "ADMIN"), AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 25, ValueLengthLimit = 2048)]
public sealed class PetsController(IPetProfileService pets, IEmergencyContactService contacts, IPetSupportService support, IDataProtectionProvider protection) : PetControllerBase(protection)
{
    [HttpGet("/Admin/Pets")]
    public IActionResult Index() => Request.Query.Count == 0 ? View(new AdminSearchPage(new())) : BadRequest();
    [HttpPost("/Admin/Pets/Search")]
    public async Task<IActionResult> Search([FromForm] AdminSearchForm form, CancellationToken ct)
    {
        if (!await Allowed(["Query", "Reason", "Page"], ct)) return BadRequest();
        if (!ModelState.IsValid) { Response.StatusCode = 422; return View("Index", new AdminSearchPage(form)); }
        var result = await support.Search(Actor(form.Reason), new(form.Query, form.Page), ct);
        if (!result.Success) Errors(result);
        Response.StatusCode = result.Status;
        return View("Index", new AdminSearchPage(form, result.Data));
    }
    [HttpGet("/Admin/Pets/New")]
    public IActionResult New() => Request.Query.Count == 0 ? View("New", new AdminPetForm()) : BadRequest();
    [HttpPost("/Admin/Pets")]
    public async Task<IActionResult> Create([FromForm] AdminPetForm form, CancellationToken ct)
    {
        if (!await Allowed(PetForm.Fields.Append("OwnerId"), ct) || form.OwnerId is null || !ModelState.IsValid) return BadRequest();
        // The first reason-bound POST opens the verified owner's form; mutation needs its opaque version.
        var list = await contacts.ListContacts(Actor(form.Reason), form.OwnerId, ct);
        if (!list.Success) return Unavailable(list);
        if (string.IsNullOrEmpty(form.Version))
        {
            form.Version = Protect("owner:" + form.OwnerId, list.Data!.Version); ModelState.Remove("Version");
            return View("Editor", new PetEditorPage(form, list.Data.Items, "/Admin/Pets", OwnerId: form.OwnerId, Back: "/Admin/Pets"));
        }
        var result = await pets.Create(Actor(form.Reason), form.Input(), Unprotect("owner:" + form.OwnerId, form.Version), form.OwnerId, ct);
        if (!result.Success)
        {
            Errors(result); Response.StatusCode = result.Status;
            return View("Editor", new PetEditorPage(form, list.Data!.Items, "/Admin/Pets", OwnerId: form.OwnerId, Back: "/Admin/Pets"));
        }
        ModelState.Clear(); return await RenderDetail(result.Data!.Id, form.OwnerId.Value, form.Reason, ct, message: result.Message);
    }
    [HttpPost("/Admin/Pets/{id:guid}/Detail")]
    public async Task<IActionResult> Detail(Guid id, [FromForm] AdminPetTarget form, CancellationToken ct)
    {
        if (!await Allowed(["OwnerId", "Reason"], ct) || form.OwnerId is null || !ModelState.IsValid) return BadRequest();
        return await RenderDetail(id, form.OwnerId.Value, form.Reason, ct);
    }
    [HttpPost("/Admin/Pets/{id:guid}/Update")]
    public async Task<IActionResult> Update(Guid id, [FromForm] AdminPetForm form, CancellationToken ct)
    {
        if (!await Allowed(PetForm.Fields.Append("OwnerId"), ct) || form.OwnerId is null) return BadRequest();
        var result = ModelState.IsValid ? await pets.Update(Actor(form.Reason), id, form.Input(), Unprotect("pet:" + id, form.Version), form.OwnerId, ct)
            : new PetResult<PetData>(422, Message: "Vui lòng kiểm tra thông tin đã nhập.");
        if (!result.Success) Errors(result); else ModelState.Clear();
        return await RenderDetail(id, form.OwnerId.Value, form.Reason, ct, result.Status, result.Message, form);
    }
    [HttpPost("/Admin/Pets/{id:guid}/Archive")]
    public Task<IActionResult> Archive(Guid id, [FromForm] AdminPetTarget form, CancellationToken ct) => State(id, false, form, ct);
    [HttpPost("/Admin/Pets/{id:guid}/Restore")]
    public Task<IActionResult> Restore(Guid id, [FromForm] AdminPetTarget form, CancellationToken ct) => State(id, true, form, ct);
    private async Task<IActionResult> State(Guid id, bool active, AdminPetTarget form, CancellationToken ct)
    {
        if (!await Allowed(["OwnerId", "Reason", "Version"], ct) || form.OwnerId is null || !ModelState.IsValid) return BadRequest();
        var result = await pets.State(Actor(form.Reason), id, active, Unprotect("pet:" + id, form.Version), form.OwnerId, ct);
        if (!result.Success) Errors(result); else ModelState.Clear();
        return await RenderDetail(id, form.OwnerId.Value, form.Reason, ct, result.Status, result.Message);
    }
    [HttpPost("/Admin/Pets/{id:guid}/PreferredContact")]
    public async Task<IActionResult> Preferred(Guid id, [FromForm] AdminPetTarget form, CancellationToken ct)
    {
        if (!await Allowed(["OwnerId", "Reason", "Version", "OwnerVersion", "ContactId"], ct) || form.OwnerId is null || !ModelState.IsValid) return BadRequest();
        var result = await contacts.Preferred(Actor(form.Reason), id, form.ContactId, Unprotect("pet:" + id, form.Version),
            Unprotect("owner:" + form.OwnerId, form.OwnerVersion), form.OwnerId, ct);
        if (!result.Success) Errors(result); else ModelState.Clear();
        return await RenderDetail(id, form.OwnerId.Value, form.Reason, ct, result.Status, result.Message);
    }
    [HttpPost("/Admin/Customers/{customerId:guid}/Contacts/View")]
    public async Task<IActionResult> Contacts(Guid customerId, [FromForm] string? reason, CancellationToken ct, [FromForm] int page = 1)
    {
        if (!await Allowed(["Reason", "Page"], ct) || !ModelState.IsValid || page is < 1 or > 1000) return BadRequest();
        return await ContactPage(customerId, reason, ct, page: page);
    }
    [HttpPost("/Admin/Customers/{customerId:guid}/Contacts")]
    public Task<IActionResult> CreateContact(Guid customerId, [FromForm] ContactForm form, CancellationToken ct) => SaveContact(customerId, null, form, ct);
    [HttpPost("/Admin/Customers/{customerId:guid}/Contacts/{contactId:guid}/Edit")]
    public Task<IActionResult> EditContact(Guid customerId, Guid contactId, [FromForm] ContactForm form, CancellationToken ct) => SaveContact(customerId, contactId, form, ct);
    private async Task<IActionResult> SaveContact(Guid owner, Guid? id, ContactForm form, CancellationToken ct)
    {
        if (!await Allowed(ContactForm.Fields, ct) || !ModelState.IsValid) return BadRequest();
        var version = Unprotect("owner:" + owner, form.Version);
        var result = id is null ? await contacts.CreateContact(Actor(form.Reason), form.Input(), version, owner, ct)
            : await contacts.UpdateContact(Actor(form.Reason), id.Value, form.Input(), version, owner, ct);
        if (!result.Success) { Errors(result); ViewData["SubmittedContactId"] = id ?? Guid.Empty; ViewData["SubmittedContactForm"] = form; } else ModelState.Clear();
        return await ContactPage(owner, form.Reason, ct, result.Status, result.Message, form.Page);
    }
    [HttpPost("/Admin/Customers/{customerId:guid}/Contacts/{contactId:guid}/State")]
    public async Task<IActionResult> ContactState(Guid customerId, Guid contactId, [FromForm] ContactStateForm form, CancellationToken ct)
    {
        if (!await Allowed(["Active", "ReplacementId", "Version", "Reason", "Page"], ct) || form.Active is null || !ModelState.IsValid) return BadRequest();
        var result = await contacts.ContactState(Actor(form.Reason), contactId, form.Active.Value, form.ReplacementId,
            Unprotect("owner:" + customerId, form.Version), customerId, ct);
        if (!result.Success) Errors(result); else ModelState.Clear();
        return await ContactPage(customerId, form.Reason, ct, result.Status, result.Message, form.Page);
    }
    [HttpPost("/Admin/Customers/{customerId:guid}/Contacts/Reorder")]
    public async Task<IActionResult> Reorder(Guid customerId, [FromForm] ContactOrderForm form, CancellationToken ct)
    {
        if (!await Allowed(["MoveId", "Direction", "Version", "Reason", "Page"], ct) || !ModelState.IsValid) return BadRequest();
        var list = await contacts.ListContacts(Actor(form.Reason), customerId, ct);
        if (!list.Success) return Unavailable(list);
        var order = Move(list.Data!, form.MoveId, form.Direction);
        if (order is null) return BadRequest();
        var result = await contacts.Reorder(Actor(form.Reason), order, Unprotect("owner:" + customerId, form.Version), customerId, ct);
        if (!result.Success) Errors(result); else ModelState.Clear();
        return await ContactPage(customerId, form.Reason, ct, result.Status, result.Message, form.Page);
    }
    private async Task<IActionResult> ContactPage(Guid owner, string? reason, CancellationToken ct, int status = 200, string? message = null, int page = 1)
    {
        var result = await contacts.ListContacts(Actor(reason), owner, ct);
        if (!result.Success) return Unavailable(result);
        Response.StatusCode = status;
        var version = status == 409 && Request.HasFormContentType ? Request.Form["Version"].ToString() : Protect("owner:" + owner, result.Data!.Version);
        return View("Contacts", new ContactListPage(result.Data!, version, true, reason, message, page));
    }
    private async Task<IActionResult> RenderDetail(Guid id, Guid owner, string? reason, CancellationToken ct, int status = 200, string? message = null, PetForm? submitted = null)
    {
        var result = await pets.Detail(Actor(reason), id, owner, ct);
        if (!result.Success) return Unavailable(result);
        Response.StatusCode = status;
        ViewData["SubmittedPetForm"] = submitted;
        return View("Detail", Journal(result.Data!, true, reason, message));
    }
}
