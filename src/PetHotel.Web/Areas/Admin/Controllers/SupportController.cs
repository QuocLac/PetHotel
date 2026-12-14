using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Web.Models.Support;
using PetHotel.Web.Security.Support;
namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "ADMIN"), Route("Admin/Support"), AutoValidateAntiforgeryToken, SupportBodyLimit]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 8, ValueLengthLimit = 8192)]
public sealed class SupportController(ISupportService support, SupportFormProtection protection, AuthFingerprint fingerprint) : SupportMvcController(support, protection, fingerprint)
{
    private const string Root = "~/Areas/Admin/Views/Support/";
    [HttpGet("")] public Task<IActionResult> Index(string? status, Guid? assignee, string? code, int page = 1, int size = 20) => Queue(Root + "Index.cshtml", Request.Query.ContainsKey("status") ? status : "OPEN", assignee, code, page, size);
    [HttpGet("{id:guid}")] public Task<IActionResult> Detail(Guid id) => Ticket(Root + "Detail.cshtml", id);
    [HttpPost("{id:guid}/Assign")] public Task<IActionResult> Assign(Guid id) => Change(Root + "Detail.cshtml", id, "ASSIGN");
    [HttpPost("{id:guid}/Reassign")] public Task<IActionResult> Reassign(Guid id) => Change(Root + "Detail.cshtml", id, "REASSIGN");
    [HttpPost("{id:guid}/Close")] public Task<IActionResult> Close(Guid id) => Change(Root + "Detail.cshtml", id, "CLOSE");
}
