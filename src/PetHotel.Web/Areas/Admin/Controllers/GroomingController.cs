using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Web.Controllers;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("Admin/Grooming"), Authorize(Roles = "ADMIN")]
public sealed class GroomingController(SqlGroomingAppointments appointments, TimeProvider clock,
    IPetImageProcessor processor, IPetMediaStore media)
    : GroomingWorkspaceController(appointments, clock, processor, media, "Admin")
{
    [HttpPost("{id:guid}/Photos")]
    public Task<IActionResult> Upload(Guid id, [FromForm] string stage, IFormFile? photo, CancellationToken ct) =>
        UploadPhoto(id, stage, photo, ct);

    [HttpGet("Transfers")]
    public Task<IActionResult> Transfers(int page, CancellationToken ct) =>
        Schedule(null, page, ct, transfers: true);
}
