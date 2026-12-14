using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Web.Models.Support;
using PetHotel.Web.Security.Support;
namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Authorize(Roles = "CUSTOMER"), Route("Customer/Support"), AutoValidateAntiforgeryToken, SupportBodyLimit]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 8, ValueLengthLimit = 8192)]
public sealed class SupportController(ISupportService support, SupportFormProtection protection, AuthFingerprint fingerprint) : SupportMvcController(support, protection, fingerprint)
{
    private const string Root = "~/Areas/Customer/Views/Support/";
    [HttpGet("")] public Task<IActionResult> Index(string? status, string? code, int page = 1, int size = 20) => Queue(Root + "Index.cshtml", status, null, code, page, size);
    [HttpGet("{id:guid}")] public Task<IActionResult> Detail(Guid id) => Ticket(Root + "Detail.cshtml", id);
    [HttpPost("{id:guid}/Cancel")] public Task<IActionResult> Cancel(Guid id) => Change(Root + "Detail.cshtml", id, "CANCEL");
}
