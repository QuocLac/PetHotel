using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Web.Controllers;
using PetHotel.Web.Models.Grooming;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Route("Customer/Grooming"), Authorize(Roles = "CUSTOMER")]
public sealed class GroomingController(SqlGroomingAppointments appointments, SqlGroomingCatalog catalog,
    IDataProtectionProvider protection, TimeProvider clock, IPetImageProcessor processor, IPetMediaStore media)
    : GroomingWorkspaceController(appointments, clock, processor, media, "Customer")
{
    private IDataProtector Quotes => protection.CreateProtector("PetHotel.Grooming.Quote.v1");
    private sealed record QuoteProof(Guid Actor, Guid Key, Guid Pet, string Coat, Guid[] Services, DateOnly Date,
        string? Note, string Fingerprint, DateTimeOffset Expires);

    [HttpGet("New")]
    public async Task<IActionResult> New(Guid? serviceId, Guid? petId, Guid? repeatId, CancellationToken ct)
    {
        var form = new GroomingForm { Date = Today, PetId = petId ?? Guid.Empty,
            Services = serviceId is Guid id ? [id] : [] };
        if (repeatId is Guid previous)
        {
            var detail = await Appointments.Detail(new(UserId, "CUSTOMER"), previous, ct);
            if (detail is null || detail.Appointment.BookingAddonItemId is not null) return NotFound();
            var item = detail.Appointment;
            form.PetId = item.PetId;
            form.Coat = item.Coat;
            var available = (await catalog.PublicOffers(ct)).Select(s => s.Id).ToHashSet();
            form.Services = item.Lines.Where(l => l.Status == GroomingLineStatus.Completed && available.Contains(l.ServiceId))
                .Select(l => l.ServiceId).Distinct().ToArray();
        }
        return await Booking(form, ct);
    }

    [HttpPost("Quote"), RequestSizeLimit(24_000)]
    public async Task<IActionResult> Quote([FromForm] GroomingForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid || form.Date is not DateOnly date || date < Today ||
            date.DayNumber - Today.DayNumber > GroomingRules.ScheduleHorizonDays || form.Note?.Length > 600)
            return await Booking(form, ct, error: "Chọn ngày trong 90 ngày tới và kiểm tra lại thông tin.", status: 422);
        var quote = await Appointments.Quote(UserId, form.PetId, form.Coat, form.Services, ct, date);
        if (quote is null)
            return await Booking(form, ct, error: "Chưa có báo giá cho tổ hợp dịch vụ, loài, cân nặng và loại lông đã chọn.", status: 422);

        var proof = new QuoteProof(UserId, Guid.NewGuid(), form.PetId, form.Coat, form.Services, date, form.Note,
            SqlGroomingAppointments.Fingerprint(quote), Clock.GetUtcNow().AddMinutes(20));
        form.QuoteProof = Quotes.Protect(JsonSerializer.Serialize(proof));
        return await Booking(form, ct, quote);
    }

    [HttpPost(""), RequestSizeLimit(24_000)]
    public async Task<IActionResult> Submit([FromForm] GroomingForm form, CancellationToken ct)
    {
        if (!ReadProof(form.QuoteProof, out var proof) || proof is null || proof.Actor != UserId)
            return await Booking(new() { Date = Today }, ct, error: "Không thể mở báo giá này. Hãy chọn lại bé và dịch vụ.", status: 422);

        // Restore only the authenticated customer's signed selections, never trust posted price or pet data.
        var selection = new GroomingForm { PetId = proof.Pet, Coat = proof.Coat, Services = proof.Services, Date = proof.Date, Note = proof.Note };
        if (!ModelState.IsValid || !form.Accepted || form.LocalStart is not DateTime localStart ||
            proof.Date != DateOnly.FromDateTime(localStart) || proof.Expires < Clock.GetUtcNow())
            return await Booking(selection, ct, error: "Báo giá hết hạn hoặc chưa được chấp thuận. Lựa chọn của bạn đã được giữ lại; hãy xem giá và chọn giờ lại.", status: 422);

        var result = await Appointments.Submit(UserId, proof.Key, proof.Pet, proof.Coat, proof.Services, localStart,
            proof.Note, proof.Fingerprint, ct);
        if (result.Succeeded) return Redirect($"/Customer/Grooming/{result.Id}");
        if (result.Status == 409)
        {
            var updated = await Appointments.Quote(UserId, proof.Pet, proof.Coat, proof.Services, ct,
                proof.Date, TimeOnly.FromDateTime(localStart));
            if (updated is not null && SqlGroomingAppointments.Fingerprint(updated) != proof.Fingerprint)
            {
                selection.LocalStart = localStart;
                selection.QuoteProof = Quotes.Protect(JsonSerializer.Serialize(proof with
                {
                    Fingerprint = SqlGroomingAppointments.Fingerprint(updated),
                    Expires = Clock.GetUtcNow().AddMinutes(20)
                }));
                return await Booking(selection, ct, updated,
                    "Giá cho giờ đã chọn vừa thay đổi. Kiểm tra tổng tiền và chấp thuận lại để đặt lịch.", 409);
            }
        }
        return await Booking(selection, ct, error: result.Message, status: result.Status);
    }

    private async Task<IActionResult> Booking(GroomingForm form, CancellationToken ct, GroomingQuote? quote = null,
        string? error = null, int status = 200)
    {
        ViewData["WorkspaceNavigationPath"] = "/Customer/Grooming/New";
        ViewData["GroomingToday"] = Today;
        var slots = quote is not null && form.Date is DateOnly date
            ? await Appointments.Slots(date, quote.Pet.Id, quote.Lines, null, ct) : [];
        Response.StatusCode = status;
        return View("Book", new GroomingBookingPage(form,
            await Appointments.OwnPets(UserId, ct), await catalog.PublicOffers(ct), quote, slots, error));
    }

    private bool ReadProof(string? value, out QuoteProof? proof)
    {
        proof = null;
        if (string.IsNullOrEmpty(value)) return false;
        try { proof = JsonSerializer.Deserialize<QuoteProof>(Quotes.Unprotect(value)); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { return false; }
        return proof is not null;
    }
}
