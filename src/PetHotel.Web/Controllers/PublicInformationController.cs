using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.PublicInformation;

namespace PetHotel.Web.Controllers;

public sealed class PublicInformationController(IPublicInformationReader information) : Controller
{
    [HttpGet("/About")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await information.Read(ct));
    [HttpGet("/Policies")]
    public async Task<IActionResult> Policies(CancellationToken ct) => View(await information.Read(ct));
    [HttpGet("/Policies/{entryCode}"), HttpGet("/Policies/{entryCode}/{versionTag}")]
    public async Task<IActionResult> Policy(string entryCode, string? versionTag, CancellationToken ct)
    {
        var item = await information.Policy(entryCode, versionTag, ct);
        return item is null ? NotFound() : View(item);
    }
}
