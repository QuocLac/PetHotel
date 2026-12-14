using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Web.Areas.Customer.Models.Pets;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Authorize(Roles = "CUSTOMER"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Customer/Pets/{petId:guid}/Care")]
[RequestSizeLimit(2_200_000), RequestFormLimits(ValueCountLimit = 32, ValueLengthLimit = 2048, MultipartBodyLengthLimit = 2_097_152)]
public sealed class PetCareController(SqlPetCareService care, IDataProtectionProvider protection) : PetControllerBase(protection)
{
    [HttpGet("")]
    public Task<IActionResult> Index([FromRoute] Guid petId, CancellationToken ct) => Render(petId, ct);

    [HttpPost("Profile")]
    public async Task<IActionResult> Profile([FromRoute] Guid petId, [FromForm] CareProfileInput input, CancellationToken ct)
    {
        return await Finish(petId, "care-profile", input, ModelState.IsValid
            ? await care.SaveProfile(Actor(), petId, input, ct) : InvalidForm(), ct);
    }

    [HttpPost("Medication/{medicationId:guid?}")]
    public async Task<IActionResult> Medication([FromRoute] Guid petId, [FromRoute] Guid? medicationId, [FromForm] MedicationInput input, CancellationToken ct)
    {
        return await Finish(petId, medicationId is null ? "new-medication" : "medication-" + medicationId, input, ModelState.IsValid
            ? await care.SaveMedication(Actor(), petId, medicationId, input, ct) : InvalidForm(), ct);
    }

    [HttpPost("Medication/{medicationId:guid}/Stop")]
    public async Task<IActionResult> Stop([FromRoute] Guid petId, [FromRoute] Guid medicationId, [FromForm] long version, CancellationToken ct)
    {
        return await Finish(petId, "medication-" + medicationId, null, ModelState.IsValid
            ? await care.StopMedication(Actor(), petId, medicationId, version, ct) : InvalidForm(), ct);
    }

    [HttpPost("Vaccine/{vaccineId:guid?}")]
    public async Task<IActionResult> Vaccine([FromRoute] Guid petId, [FromRoute] Guid? vaccineId, [FromForm] VaccineInput input,
        [FromForm] IFormFile? certificate, CancellationToken ct)
    {
        var anchor = vaccineId is null ? "new-vaccine" : "vaccine-" + vaccineId;
        if (!ModelState.IsValid || Request.Form.Files.Count > 1 ||
            (Request.Form.Files.Count != 0 && certificate is null))
            return await Finish(petId, anchor, input, InvalidForm(), ct);

        await using var stream = certificate?.OpenReadStream();
        var upload = certificate is null || stream is null ? null : new PetPhotoUpload(stream, certificate.FileName, certificate.ContentType);
        return await Finish(petId, anchor, input, await care.SaveVaccine(Actor(), petId, vaccineId, input, upload, ct), ct);
    }

    [HttpPost("Vaccine/{vaccineId:guid}/RemoveCertificate")]
    public async Task<IActionResult> RemoveCertificate([FromRoute] Guid petId, [FromRoute] Guid vaccineId, [FromForm] long version, CancellationToken ct)
    {
        return await Finish(petId, "vaccine-" + vaccineId, null, ModelState.IsValid
            ? await care.RemoveCertificate(Actor(), petId, vaccineId, version, ct) : InvalidForm(), ct);
    }

    [HttpPost("Vaccine/{vaccineId:guid}/Delete")]
    public async Task<IActionResult> DeleteVaccine([FromRoute] Guid petId, [FromRoute] Guid vaccineId, [FromForm] long version, CancellationToken ct)
    {
        return await Finish(petId, "care-vaccines", null, ModelState.IsValid
            ? await care.DeleteDraftVaccine(Actor(), petId, vaccineId, version, ct) : InvalidForm(), ct);
    }

    [HttpGet("Vaccine/{vaccineId:guid}/Certificate")]
    public async Task<IActionResult> Certificate([FromRoute] Guid petId, [FromRoute] Guid vaccineId, CancellationToken ct)
    {
        var result = await care.Certificate(Actor(), petId, vaccineId, null, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return result.Success ? File(result.Data!, "image/jpeg") : NotFound();
    }

    private static PetResult<bool> InvalidForm() => new(422, Message: "Kiểm tra các trường vừa nhập và gửi lại.");

    private async Task<IActionResult> Finish(Guid petId, string anchor, object? input, PetResult<bool> result, CancellationToken ct)
    {
        if (result.Success) return Go($"/Customer/Pets/{petId}/Care#{anchor}", result.Message);
        if (result.Status == 404) return NotFound();
        ViewData["CareError"] = result.Message;
        ViewData["CareAnchor"] = anchor;
        // Preserve the failed values. A stale edit must be reloaded before it can be submitted again.
        ViewData["CareAttempt"] = input;
        return await Render(petId, ct, result.Status);
    }

    private async Task<IActionResult> Render(Guid petId, CancellationToken ct, int status = 200)
    {
        var result = await care.Customer(Actor(), petId, ct);
        if (!result.Success) return NotFound();
        Response.StatusCode = status;
        return View("Index", result.Data);
    }
}
