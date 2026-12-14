using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Areas.Customer.Models.Pets;

public class PetForm
{
    public string? Name { get; set; }
    public string? Species { get; set; }
    public string? Sex { get; set; }
    [ModelBinder(BinderType = typeof(PetDecimalBinder))]
    public decimal? WeightKg { get; set; }
    public string? Breed { get; set; }
    public bool? IsNeutered { get; set; }
    public DateOnly? BirthDate { get; set; }
    public int? EstimatedAgeMonths { get; set; }
    public string? CoatColor { get; set; }
    public string? MicrochipNumber { get; set; }
    public Guid? PreferredContactId { get; set; }
    public string? Version { get; set; }
    public string? Reason { get; set; }
    public PetInput Input() => new(Name, Species, Sex, WeightKg, Breed, IsNeutered, BirthDate, EstimatedAgeMonths, CoatColor, MicrochipNumber, PreferredContactId);
    public static PetForm From(PetData p, string version) => new() { Name = p.Name, Species = p.Species, Sex = p.Sex, WeightKg = p.WeightKg,
        Breed = p.Breed, IsNeutered = p.IsNeutered, BirthDate = p.BirthDate, EstimatedAgeMonths = p.EstimatedAgeMonths,
        CoatColor = p.CoatColor, MicrochipNumber = p.MicrochipNumber, PreferredContactId = p.PreferredContactId, Version = version };
    public static readonly string[] Fields = ["Name", "Species", "Sex", "WeightKg", "Breed", "IsNeutered", "BirthDate", "EstimatedAgeMonths", "CoatColor", "MicrochipNumber", "PreferredContactId", "Version", "Reason"];
}
public class ContactPageForm
{
    [System.ComponentModel.DataAnnotations.Range(1,1000)]
    public int Page {get;set;}=1;
    public Guid? PetId {get;set;}
}
public class ContactForm : ContactPageForm
{
    public string? FullName { get; set; }
    public string? Relationship { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AlternatePhone { get; set; }
    public string? Notes { get; set; }
    public string? Version { get; set; }
    public string? Reason { get; set; }
    public ContactInput Input() => new(FullName, Relationship, PhoneNumber, AlternatePhone, Notes);
    public static readonly string[] Fields = ["FullName", "Relationship", "PhoneNumber", "AlternatePhone", "Notes", "Version", "Reason", "Page"];
}
public sealed class PetStateForm { public string? Version { get; set; } public string? Reason { get; set; } }
public sealed class PreferenceForm
{
    public Guid? ContactId { get; set; }
    public string? Version { get; set; }
    public string? OwnerVersion { get; set; }
    public string? Reason { get; set; }
}
public class ContactStateForm : ContactPageForm
{
    public bool? Active { get; set; }
    public Guid? ReplacementId { get; set; }
    public string? Version { get; set; }
    public string? Reason { get; set; }
}
public class ContactOrderForm : ContactPageForm
{
    public Guid? MoveId { get; set; }
    public string? Direction { get; set; }
    public string? Version { get; set; }
    public string? Reason { get; set; }
}
public sealed record PetEditorPage(PetForm Form, IReadOnlyList<ContactData> Contacts, string Action, Guid? PetId = null, Guid? OwnerId = null, string? Message = null, string? Back = null, string? BookingReturn = null);
public sealed record ContactEditorPage(ContactForm Form, string Action, string Back, string? Message = null, Guid? OwnerId = null);
public sealed record PetJournalPage(PetDetail Detail, string PetVersion, string OwnerVersion, bool Admin = false, string? Reason = null, string? Message = null,
    PetPhotoPage? Photos = null, string? MediaVersion = null, string? MediaMessage = null);
public sealed class PetPhotoForm
{
    public List<IFormFile> Files { get; set; } = [];
    public string? Caption { get; set; }
    public string? Version { get; set; }
    public bool UseAsAvatar { get; set; }
}
public sealed class PetPhotoStateForm
{
    public string? Version { get; set; }
    public Guid? PhotoId { get; set; }
}
public sealed record ContactListPage(ContactList List, string Version, bool Admin = false, string? Reason = null, string? Message = null,int Page=1)
{
    public Guid? PetId {get;init;}
    public int PageSize=>12;
    public int TotalPages=>Math.Max(1,(List.Items.Count+PageSize-1)/PageSize);
    public int CurrentPage=>Math.Clamp(Page,1,TotalPages);
    // Retain the complete owner aggregate for replacement choices and atomic
    // reordering across page boundaries; only the visible cards are paginated.
    public IEnumerable<ContactData> VisibleItems=>List.Items.Skip((CurrentPage-1)*PageSize).Take(PageSize);
}

// Shared PET-only HTTP boundary. Identity still comes exclusively from the authenticated principal.
public abstract class PetControllerBase(IDataProtectionProvider protection) : Controller
{
    protected PetActor Actor(string? reason = null) => new(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty,
        User.FindFirstValue(SessionSecurity.Stamp) ?? "", User.FindAll(ClaimTypes.Role).Count() == 1 ? User.FindFirstValue(ClaimTypes.Role) ?? "" : "",
        HttpContext.TraceIdentifier, reason);
    private IDataProtector Protector(string resource) => protection.CreateProtector("PET-001.v1", Actor().UserId.ToString("D"), Actor().Role, resource);
    protected string Protect(string resource, string version) => Protector(resource).Protect(version);
    protected string Unprotect(string resource, string? version)
    {
        if (version is null || version.Length > 1024) return "";
        try { return Protector(resource).Unprotect(version); }
        catch (System.Security.Cryptography.CryptographicException) { return ""; }
    }
    protected async Task<bool> Allowed(IEnumerable<string> fields, CancellationToken ct)
    {
        if (!Request.HasFormContentType || Request.Query.Count != 0) return false;
        var form = await Request.ReadFormAsync(ct);
        var permitted = fields.Append("__RequestVerificationToken").ToHashSet(StringComparer.Ordinal);
        return form.Files.Count == 0 && form.All(x =>
            x.Key == "__Invariant"
                ? x.Value.Count <= 3 && x.Value.All(v => v is "WeightKg" or "BirthDate" or "EstimatedAgeMonths")
                : permitted.Contains(x.Key) && x.Value.Count == 1);
    }
    protected void Errors<T>(PetResult<T> result)
    {
        if (result.Errors is not null) foreach (var (key, message) in result.Errors) ModelState.AddModelError(key, message);
        if (result.Message is not null && !result.Success) ModelState.AddModelError("", result.Message);
    }
    protected IActionResult Go(string path, string? message = null)
    {
        if (message is not null) TempData["PetSuccess"] = message;
        Response.Headers.Location = path;
        return StatusCode(303);
    }
    protected IActionResult Unavailable<T>(PetResult<T> result)
    {
        Response.StatusCode = result.Status;
        return View("~/Views/Shared/Components/MyPet/PetJournal/_Unavailable.cshtml", result.Message ?? "Không thể truy cập hồ sơ này.");
    }
    protected PetJournalPage Journal(PetDetail detail, bool admin = false, string? reason = null, string? message = null)
    {
        var petVersion = Protect("pet:" + detail.Pet.Id, detail.Pet.Version);
        var ownerVersion = Protect("owner:" + detail.Pet.OwnerId, detail.Contacts.Version);
        if (Response.StatusCode == 409 && Request.HasFormContentType)
        {
            // Do not silently upgrade a stale command to the winner's version on an error page.
            if (Request.Form.TryGetValue("Version", out var pet) && pet.Count == 1) petVersion = pet.ToString();
            if (Request.Form.TryGetValue("OwnerVersion", out var owner) && owner.Count == 1) ownerVersion = owner.ToString();
        }
        return new(detail, petVersion, ownerVersion, admin, reason, message);
    }
    protected static IReadOnlyList<Guid>? Move(ContactList list, Guid? id, string? direction)
    {
        var order = list.Items.Where(x => x.IsActive).Select(x => x.Id).ToList();
        int index = id is null ? -1 : order.IndexOf(id.Value), offset = direction == "up" ? -1 : direction == "down" ? 1 : 0;
        if (index < 0 || offset == 0 || index + offset < 0 || index + offset >= order.Count) return null;
        (order[index], order[index + offset]) = (order[index + offset], order[index]);
        return order;
    }
}
