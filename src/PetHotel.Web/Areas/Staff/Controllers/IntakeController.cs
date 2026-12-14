using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Persistence.Pets;
using PetHotel.Web.Areas.Customer.Models.Pets;

namespace PetHotel.Web.Areas.Staff.Controllers;

[Area("Staff"), Authorize(Roles = "STAFF"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Staff/Bookings/{bookingId:guid}/Intake/{itemId:guid}")]
[RequestSizeLimit(24_576), RequestFormLimits(ValueCountLimit = 56, ValueLengthLimit = 2048)]
public sealed class IntakeController(SqlAdmissionService intake, SqlPetCareService care, IDataProtectionProvider protection)
    : PetControllerBase(protection)
{
    [HttpGet("")]
    public Task<IActionResult> Index([FromRoute] Guid bookingId, [FromRoute] Guid itemId, CancellationToken ct) => Render(bookingId, itemId, ct);

    [HttpPost("")]
    public async Task<IActionResult> Receive([FromRoute] Guid bookingId, [FromRoute] Guid itemId, [FromForm] IntakeForm form, CancellationToken ct)
    {
        var input = form.Input();
        var result = ModelState.IsValid ? await intake.Receive(Actor(), bookingId, itemId, input, ct) : InvalidForm();
        ViewData["IntakeAttempt"] = form;
        return await Finish(bookingId, itemId, "intake-form", result, ct);
    }

    [HttpPost("Vaccine/{vaccineId:guid}/Review")]
    public async Task<IActionResult> Review([FromRoute] Guid bookingId, [FromRoute] Guid itemId, [FromRoute] Guid vaccineId, [FromForm] VaccineReviewInput input, CancellationToken ct)
    {
        var result = ModelState.IsValid ? await care.Review(Actor(), bookingId, itemId, vaccineId, input, ct) : InvalidForm();
        ViewData["CareAttempt"] = input;
        return await Finish(bookingId, itemId, "vaccine-" + vaccineId, result, ct);
    }

    [HttpPost("Vaccine/Paper")]
    public async Task<IActionResult> Paper([FromRoute] Guid bookingId, [FromRoute] Guid itemId, [FromForm] VaccineInput input, [FromForm] bool paperSeen, CancellationToken ct)
    {
        var result = ModelState.IsValid && paperSeen
            ? await care.RecordPaper(Actor(), bookingId, itemId, input, ct)
            : new PetResult<bool>(422, Message: "Xác nhận đã xem sổ giấy và kiểm tra các trường vừa nhập.");
        ViewData["CareAttempt"] = input;
        return await Finish(bookingId, itemId, "paper-vaccine", result, ct);
    }

    [HttpGet("Vaccine/{vaccineId:guid}/Certificate")]
    public async Task<IActionResult> Certificate([FromRoute] Guid bookingId, [FromRoute] Guid itemId, [FromRoute] Guid vaccineId, CancellationToken ct)
    {
        var result = await care.Certificate(Actor(), bookingId, vaccineId, itemId, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return result.Success ? File(result.Data!, "image/jpeg") : NotFound();
    }

    private async Task<IActionResult> Finish(Guid bookingId, Guid itemId, string anchor, PetResult<bool> result, CancellationToken ct)
    {
        if (result.Success) return Go($"/Staff/Bookings/{bookingId}/Intake/{itemId}#{anchor}", result.Message);
        if (result.Status == 404) return NotFound();
        ViewData["CareError"] = result.Message;
        ViewData["CareAnchor"] = anchor;
        return await Render(bookingId, itemId, ct, result.Status);
    }

    private async Task<IActionResult> Render(Guid bookingId, Guid itemId, CancellationToken ct, int status = 200)
    {
        var result = await intake.Detail(Actor(), bookingId, itemId, ct);
        if (!result.Success) return NotFound();
        Response.StatusCode = status;
        return View("Index", result.Data);
    }

    private static PetResult<bool> InvalidForm() => new(422, Message: "Kiểm tra cân nặng, ngày và các trường đã nhập.");

    public sealed class IntakeForm
    {
        public bool IdentityConfirmed { get; set; }
        public string? WeightKg { get; set; }
        public string? HealthDecision { get; set; }
        public string? ConditionNote { get; set; }
        public string? HandoffName { get; set; }
        public string? HandoffPhone { get; set; }
        public bool MedicationConfirmed { get; set; }
        public string? MedicationNote { get; set; }
        public string? Version { get; set; }
        public List<BelongingForm> Belongings { get; set; } = [];

        public IntakeInput Input()
        {
            var validWeight = decimal.TryParse(WeightKg?.Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var weight);
            return new(IdentityConfirmed, validWeight ? weight : null, HealthDecision, ConditionNote, HandoffName,
                HandoffPhone, MedicationConfirmed, MedicationNote,
                Belongings.Select(b => new IntakeBelonging(b.Name, b.Quantity, b.Condition)).ToArray(), Version);
        }
    }

    public sealed class BelongingForm
    {
        public string? Name { get; set; }
        public int? Quantity { get; set; }
        public string? Condition { get; set; }
    }
}
