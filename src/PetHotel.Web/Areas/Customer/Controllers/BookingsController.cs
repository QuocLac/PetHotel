using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Web.Models.Payments;
using PetHotel.Web.Models.Bookings;
using PetHotel.Web.Areas.Customer.Models.Bookings;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Authorize(Roles = "CUSTOMER"), AutoValidateAntiforgeryToken,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(32768), RequestFormLimits(ValueCountLimit = 512, ValueLengthLimit = 4096)]
public sealed class BookingsController(
    SqlBookingService bookings, SqlStayAvailabilityService availability,
    IDataProtectionProvider protection, TimeProvider clock, SqlBookingChanges changes,
    ILogger<BookingsController> logger) : Controller
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    private IDataProtector Proofs => protection.CreateProtector("PetHotel.M1.BookingQuoteConsent.v1");
    private sealed record QuoteConsent(Guid UserId, string SubmissionKey, string Fingerprint, DateTimeOffset Expires);

    [HttpGet("/Customer/Bookings")]
    public async Task<IActionResult> Index([FromQuery] BookingListQuery query, CancellationToken ct)
    {
        var page = await BookingLists.Read(this, bookings, "CUSTOMER", Actor, query, logger, ct);
        return View("~/Areas/Customer/Views/Bookings/Index.cshtml", page);
    }

    [HttpGet("/Customer/Bookings/New")]
    public async Task<IActionResult> New(Guid? roomTypeId, DateOnly? from, DateOnly? to,
        TimeOnly? dropOff, TimeOnly? pickUp, CancellationToken ct)
    {
        if (Request.Query.Any(x => x.Value.Count != 1 || x.Key is not ("roomTypeId" or "from" or "to" or "dropOff" or "pickUp")))
            return BadRequest();
        if (!ModelState.IsValid || roomTypeId is null || from is null || to is null)
            return Redirect("/Stay/Search");
        var form = new StayBookingForm { RoomTypeId = roomTypeId.Value, From = from.Value,
            To = to.Value, DropOff = dropOff, PickUp = pickUp, AutoPromotion = true, SubmissionKey = Guid.NewGuid().ToString("N")[..24].ToUpperInvariant() };
        if (!form.ValidTiming || !availability.ValidPeriod(form.From, form.Timing?.InventoryEnd ?? form.To, form.Timing))
            return Redirect($"/Stay/Search?roomTypeId={roomTypeId:D}");
        return await Form(form, ct);
    }

    private async Task<IActionResult> Form(StayBookingForm form, CancellationToken ct, int status = 200)
    {
        ViewData["RoomType"] = await availability.PublishedRoomType(form.RoomTypeId, ct);
        var pets = await bookings.OwnPets(Actor, ct);
        ViewData["Pets"] = pets;
        if (ViewData["RoomType"] is not null && form.Timing is { } timing && pets.Count > 0)
            ViewData["PetStayNotices"] = await availability.PetStayNotices(Actor, pets.Select(pet => pet.Id).ToArray(), timing, ct);
        ViewData["PetPortraits"] = await bookings.OwnPetPortraits(Actor, ct);
        Response.StatusCode = status;
        return View("~/Areas/Customer/Views/Bookings/New.cshtml", form);
    }

    private static bool ValidSubmissionKey(string? key) =>
        key is { Length: 24 } && key.All(Uri.IsHexDigit);

    private async Task<bool> Fields(CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !Request.HasFormContentType) return false;
        var posted = await Request.ReadFormAsync(ct);
        string[] allowed = ["RoomTypeId", "From", "To", "DropOff", "PickUp", "PetIds", "Note",
            "SubmissionKey", "QuoteToken", "PriceAccepted", "Promo", "PublicPromo", "AutoPromotion", "AddonKeys", "__RequestVerificationToken"];
        return posted.Files.Count == 0 && posted.All(x =>
            (allowed.Contains(x.Key, StringComparer.Ordinal) ||
                System.Text.RegularExpressions.Regex.IsMatch(x.Key, @"\A(?:Quantities|ServiceDates)\[[0-9a-f]{32}:[0-9a-f]{32}\]\z")) &&
            (x.Key == "PetIds" ? x.Value.Count is >= 1 and <= 10 :
                x.Key == "AddonKeys" ? x.Value.Count is >= 1 and <= 30 : x.Value.Count == 1));
    }

    private string Sign(StayBookingForm form, StayQuote quote) =>
        Proofs.Protect(JsonSerializer.Serialize(new QuoteConsent(Actor, form.SubmissionKey,
            quote.Fingerprint, clock.GetUtcNow().AddMinutes(20))));

    private bool TryVerify(StayBookingForm form, out QuoteConsent? consent)
    {
        consent = null;
        if (string.IsNullOrWhiteSpace(form.QuoteToken)) return false;
        try
        {
            consent = JsonSerializer.Deserialize<QuoteConsent>(Proofs.Unprotect(form.QuoteToken));
            return consent is not null && consent.UserId == Actor &&
                consent.Expires >= clock.GetUtcNow() &&
                string.Equals(consent.SubmissionKey, form.SubmissionKey, StringComparison.Ordinal) &&
                consent.Fingerprint is { Length: 64 };
        }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or JsonException or ArgumentException)
        {
            return false;
        }
    }

    private async Task<IActionResult> Review(StayBookingForm form, CancellationToken ct, string error = "", int status = 200)
    {
        if (form.Options() is not { } options) return BadRequest();
        var timing = form.Timing;
        var priced = await availability.Quote(Actor, form.RoomTypeId, form.From, timing?.InventoryEnd ?? form.To,
            form.PetIds, ct, options, timing: timing);
        if (priced.Quote is not { } quote)
        {
            ModelState.AddModelError("", priced.Message);
            return await Form(form, ct, priced.Status);
        }
        form.QuoteToken = priced.ExtrasValid ? Sign(form, quote) : null;
        form.PriceAccepted = false;
        ViewData["Pets"] = await bookings.OwnPets(Actor, ct);
        ViewData["PetPortraits"] = await bookings.OwnPetPortraits(Actor, ct);
        Response.StatusCode = priced.ExtrasValid ? status : priced.Status;
        return View("~/Areas/Customer/Views/Bookings/Review.cshtml",
            new StayBookingReviewPage(form, quote, priced.ExtrasValid ? error : priced.Message, priced.ExtrasValid));
    }

    [HttpPost("/Customer/Bookings/Edit")]
    public async Task<IActionResult> Edit([FromForm] StayBookingForm form, CancellationToken ct)
    {
        if (!await Fields(ct) || !ModelState.IsValid || !ValidSubmissionKey(form.SubmissionKey))
            return BadRequest();
        return await Form(form, ct);
    }

    [HttpPost("/Customer/Bookings/Quote")]
    public async Task<IActionResult> Quote([FromForm] StayBookingForm form, CancellationToken ct)
    {
        if (!await Fields(ct)) return BadRequest();
        if (!ModelState.IsValid || !form.ValidTiming || !ValidSubmissionKey(form.SubmissionKey) ||
            form.PetIds is not { Count: >= 1 and <= 10 })
        {
            ModelState.AddModelError("", "Kiểm tra ngày, mã biểu mẫu và thú cưng đã chọn.");
            return await Form(form, ct, 422);
        }
        return await Review(form, ct);
    }

    [HttpPost("/Customer/Bookings")]
    public async Task<IActionResult> Create([FromForm] StayBookingForm form, CancellationToken ct)
    {
        if (!await Fields(ct)) return BadRequest();
        if (!ModelState.IsValid || !form.ValidTiming || !ValidSubmissionKey(form.SubmissionKey) ||
            form.PetIds is not { Count: >= 1 and <= 10 } || !form.PriceAccepted ||
            !TryVerify(form, out var consent))
        {
            ModelState.AddModelError("", "Báo giá chưa được xác nhận hoặc biểu mẫu đã hết hạn. Hãy xem lại tổng tiền.");
            return await Form(form, ct, 422);
        }
        if (form.Options() is not { } options) return BadRequest();
        var timing = form.Timing;
        var result = await bookings.Submit(Actor, new BookingSubmission(form.RoomTypeId, form.From, timing?.InventoryEnd ?? form.To,
            form.PetIds, form.Note, form.SubmissionKey, consent!.Fingerprint) { Options = options, Timing = timing }, ct);
        if (result.BookingId is { } id && result.Status is 200 or 201)
            return Redirect("/Customer/Bookings/" + id);
        if (result.Status is 409 or 422)
            return await Review(form, ct, result.Message, result.Status);
        ModelState.AddModelError("", result.Message);
        return await Form(form, ct, result.Status);
    }

    [HttpGet("/Customer/Bookings/{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        if (!BookingPaymentsPanel.IsHistoryQuery(Request.Query)) return BadRequest();
        var result = await bookings.Detail("CUSTOMER", Actor, id, ct);
        if (result is null) return NotFound();
        ViewData["BookingActions"] = await changes.Read(new(Actor, "CUSTOMER"), id, ct);
        return View("~/Areas/Customer/Views/Bookings/Detail.cshtml", result);
    }
}
