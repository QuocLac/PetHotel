using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Persistence.Grooming;
using PetHotel.Web.Models.Grooming;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("Admin/Grooming"), Authorize(Roles = "ADMIN"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(32_000), RequestFormLimits(ValueCountLimit = 64, ValueLengthLimit = 2000)]
public sealed class GroomingSettingsController(SqlGroomingCatalog catalog, SqlGroomingAppointments appointments,
    TimeProvider clock) : Controller
{
    private Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    private DateOnly Today => DateOnly.FromDateTime(GroomingRules.InVietnam(clock.GetUtcNow().UtcDateTime));

    [HttpGet("Settings")]
    public Task<IActionResult> Settings(DateOnly? date, CancellationToken ct) => SettingsPage(date, ct);

    [HttpPost("Settings/Category")]
    public Task<IActionResult> Category(Guid? id, string? name, bool active, CancellationToken ct) =>
        Save(() => catalog.SaveCategory(id, name, active, ct), null, "#categories", ct);

    [HttpPost("Settings/Service")]
    public Task<IActionResult> Service(Guid? id, Guid categoryId, string? name, string? description, string? cover,
        bool package, bool active, Guid? hotelAddonId, Guid[] componentIds, CancellationToken ct) =>
        Save(() => catalog.SaveService(id, categoryId, name, description, cover, package, active, hotelAddonId, componentIds, ct),
            null, "#services", ct);

    [HttpPost("Settings/Rate")]
    public Task<IActionResult> Rate(Guid serviceId, Guid? replace, string species, string coat,
        decimal from, decimal? under, decimal price, int minutes, int buffer, CancellationToken ct) =>
        Save(() => catalog.SaveRate(serviceId, replace, species, coat, from, under, price, minutes, buffer, ct), null, "#services", ct);

    [HttpPost("Settings/RetireRate")]
    public Task<IActionResult> RetireRate(Guid id, CancellationToken ct) =>
        Save(() => catalog.RetireRate(id, ct), null, "#services", ct);

    [HttpPost("Settings/Capability")]
    public Task<IActionResult> Capability(Guid staffId, Guid serviceId, bool enabled, DateOnly? date, CancellationToken ct) =>
        Save(() => catalog.SaveCapability(staffId, serviceId, enabled, ct), date, "#team", ct);

    [HttpPost("Settings/Shift")]
    public Task<IActionResult> Shift(Guid staffId, DateOnly date, TimeOnly start, TimeOnly end, bool unavailable,
        string? note, CancellationToken ct) =>
        Save(() => catalog.SaveShift(staffId, date, start, end, unavailable, note, ct), date, "#shifts", ct);

    [HttpPost("Settings/RemoveShift")]
    public Task<IActionResult> RemoveShift(Guid id, DateOnly? date, CancellationToken ct) =>
        Save(() => catalog.RemoveShift(id, ct), date, "#shifts", ct);

    [HttpGet("Hotel")]
    public Task<IActionResult> Hotel(Guid? bookingId, CancellationToken ct) => HotelPage(bookingId, ct);

    [HttpPost("Hotel")]
    public async Task<IActionResult> Attach(Guid? bookingId, Guid addonId, string coat, Guid staffId,
        DateTime localStart, CancellationToken ct)
    {
        var options = await appointments.HotelOptions(bookingId, ct);
        if (!ModelState.IsValid || !options.Any(s => s.AddonId == addonId))
            return await HotelPage(bookingId, ct, "Chọn dịch vụ, loại lông, groomer và giờ hẹn phù hợp.", 422);
        var result = await appointments.AttachHotel(new(UserId, "ADMIN"), addonId, coat, staffId, localStart, ct);
        return result.Succeeded ? Redirect($"/Admin/Grooming/{result.Id}")
            : await HotelPage(bookingId, ct, result.Message, result.Status);
    }

    private async Task<IActionResult> Save(Func<Task<GroomingResult>> action, DateOnly? date, string section, CancellationToken ct)
    {
        var result = ModelState.IsValid ? await action() : GroomingResult.Invalid("Kiểm tra lại các trường trong biểu mẫu.");
        if (!result.Succeeded) return await SettingsPage(date, ct, result.Message, result.Status);
        TempData["GroomingNotice"] = result.Message;
        var query = date is DateOnly select ? $"?date={GroomingDisplay.Day(select)}" : "";
        return Redirect($"/Admin/Grooming/Settings{query}{section}");
    }

    private async Task<IActionResult> SettingsPage(DateOnly? date, CancellationToken ct, string? error = null, int status = 200)
    {
        var requested = date is { Year: >= 2000 and <= 2100 } valid ? valid : Today;
        ViewData["GroomingError"] = error;
        ViewData["WorkspaceNavigationPath"] = "/Admin/Grooming/Settings";
        Response.StatusCode = status;
        return View("Settings", await catalog.Settings(requested, ct));
    }

    private async Task<IActionResult> HotelPage(Guid? stay, CancellationToken ct, string? error = null, int status = 200)
    {
        var settings = await catalog.Settings(Today, ct);
        Response.StatusCode = status;
        return View("Hotel",
            new GroomingHotelPage(stay, await appointments.HotelOptions(stay, ct), settings.Staff.ToArray(), error));
    }
}
