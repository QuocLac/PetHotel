using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Web.Controllers;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff"), Route("Staff/Grooming"), Authorize(Roles = "STAFF")]
public sealed class GroomingController(SqlGroomingAppointments appointments, TimeProvider clock,
    IPetImageProcessor processor, IPetMediaStore media)
    : GroomingWorkspaceController(appointments, clock, processor, media, "Staff")
{
    [HttpPost("{id:guid}/Photos")]
    public Task<IActionResult> Upload(Guid id, [FromForm] string stage, IFormFile? photo, CancellationToken ct) =>
        UploadPhoto(id, stage, photo, ct);
}
