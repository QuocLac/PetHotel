using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Web.Areas.Customer.Models.Pets;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Authorize(Roles = "CUSTOMER"), AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 15, ValueLengthLimit = 2048)]
public sealed class ContactsController(IEmergencyContactService contacts, IDataProtectionProvider protection) : PetControllerBase(protection)
{
    [HttpGet("/Customer/Contacts")]
    public async Task<IActionResult> Index(int page=1,Guid? petId=null,CancellationToken ct=default)
    {
        if (!ValidPageQuery(page,petId)) return BadRequest();
        var result = await contacts.ListContacts(Actor(), ct: ct);
        return result.Success ? View(new ContactListPage(result.Data!, Protect("owner:" + result.Data!.OwnerId, result.Data.Version),Page:page){PetId=petId}) : Unavailable(result);
    }
    [HttpGet("/Customer/Contacts/New")]
    public Task<IActionResult> New(int page=1,Guid? petId=null,CancellationToken ct=default) => Editor(null, null, ct,page:page,petId:petId);
    [HttpPost("/Customer/Contacts/New")]
    public Task<IActionResult> New([FromForm] ContactForm form, CancellationToken ct) => Save(null, form, ct);
    [HttpGet("/Customer/Contacts/{id:guid}/Edit")]
    public Task<IActionResult> Edit(Guid id,int page=1,Guid? petId=null,CancellationToken ct=default) => Editor(id, null, ct,page:page,petId:petId);
    [HttpPost("/Customer/Contacts/{id:guid}/Edit")]
    public Task<IActionResult> Edit(Guid id, [FromForm] ContactForm form, CancellationToken ct) => Save(id, form, ct);
    private async Task<IActionResult> Save(Guid? id, ContactForm form, CancellationToken ct)
    {
        if (!await Allowed(ContactForm.Fields.Append("PetId"), ct) || form.PetId==Guid.Empty) return BadRequest();
        if (!ModelState.IsValid) return await Editor(id, form, ct, 422);
        var list = await contacts.ListContacts(Actor(), ct: ct);
        if (!list.Success) return Unavailable(list);
        var version = Unprotect("owner:" + list.Data!.OwnerId, form.Version);
        var result = id is null ? await contacts.CreateContact(Actor(form.Reason), form.Input(), version, ct: ct)
            : await contacts.UpdateContact(Actor(form.Reason), id.Value, form.Input(), version, ct: ct);
        if (result.Success) return Go(ListUrl(form.Page,form.PetId), result.Message);
        Errors(result); return await Editor(id, form, ct, result.Status);
    }
    [HttpPost("/Customer/Contacts/{id:guid}/State")]
    public async Task<IActionResult> State(Guid id, [FromForm] ContactStateForm form, CancellationToken ct)
    {
        if (!await Allowed(["Active", "ReplacementId", "Version", "Reason", "Page", "PetId"], ct) || !ModelState.IsValid || form.Active is null || form.PetId==Guid.Empty) return BadRequest();
        var list = await contacts.ListContacts(Actor(), ct: ct);
        if (!list.Success) return Unavailable(list);
        var result = await contacts.ContactState(Actor(form.Reason), id, form.Active.Value, form.ReplacementId, Unprotect("owner:" + list.Data!.OwnerId, form.Version), ct: ct);
        return ContactOutcome(result,form.Page,form.PetId);
    }
    [HttpPost("/Customer/Contacts/Reorder")]
    public async Task<IActionResult> Reorder([FromForm] ContactOrderForm form, CancellationToken ct)
    {
        if (!await Allowed(["MoveId", "Direction", "Version", "Reason", "Page", "PetId"], ct) || !ModelState.IsValid || form.PetId==Guid.Empty) return BadRequest();
        var list = await contacts.ListContacts(Actor(), ct: ct);
        if (!list.Success) return Unavailable(list);
        var order = Move(list.Data!, form.MoveId, form.Direction);
        if (order is null) return BadRequest();
        var result = await contacts.Reorder(Actor(form.Reason), order, Unprotect("owner:" + list.Data!.OwnerId, form.Version), ct: ct);
        return ContactOutcome(result,form.Page,form.PetId);
    }
    private IActionResult ContactOutcome(PetResult<ContactList> result,int page,Guid? petId)
    {
        if (result.Success) return Go(ListUrl(page,petId), result.Message);
        return Unavailable(result);
    }
    private static string ListUrl(int page,Guid? petId)=>petId is {} pet?"/Customer/Contacts?page="+page+"&petId="+pet.ToString("D"):page==1?"/Customer/Contacts":"/Customer/Contacts?page="+page;
    private bool ValidPageQuery(int page,Guid? petId)=>ModelState.IsValid&&page is >=1 and <=1000&&petId!=Guid.Empty&&Request.Query.All(q=>(string.Equals(q.Key,"page",StringComparison.OrdinalIgnoreCase)||string.Equals(q.Key,"petId",StringComparison.OrdinalIgnoreCase))&&q.Value.Count==1);
    private async Task<IActionResult> Editor(Guid? id, ContactForm? form, CancellationToken ct, int status = 200,int page=1,Guid? petId=null)
    {
        page=form?.Page??page;petId=form?.PetId??petId;
        if (page is <1 or >1000||petId==Guid.Empty||Request.Method=="GET"&&!ValidPageQuery(page,petId))return BadRequest();
        var list = await contacts.ListContacts(Actor(), ct: ct);
        if (!list.Success) return Unavailable(list);
        if (id is { } value)
        {
            var row = list.Data!.Items.SingleOrDefault(x => x.Id == value);
            if (row is null) return Unavailable(PetResult<ContactList>.Denied());
            form ??= new() { FullName = row.FullName, Relationship = row.Relationship, PhoneNumber = row.PhoneNumber, AlternatePhone = row.AlternatePhone, Notes = row.Notes };
        }
        form ??= new();form.Page=page;form.PetId=petId;
        if (status == 200) form.Version = Protect("owner:" + list.Data!.OwnerId, list.Data.Version);
        Response.StatusCode = status;
        return View("Editor", new ContactEditorPage(form, id is null ? "/Customer/Contacts/New" : $"/Customer/Contacts/{id}/Edit", ListUrl(page,petId)));
    }
}
