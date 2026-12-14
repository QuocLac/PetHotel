using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Web.Models.Bookings;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.Controllers;

[Authorize(Roles = "CUSTOMER,STAFF,ADMIN"), AutoValidateAntiforgeryToken,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(8192)]
public sealed class BookingActionsController(SqlBookingChanges changes) : Controller
{
    [HttpGet("/Customer/Bookings/{id:guid}/Terms"), Authorize(Roles = "CUSTOMER")]
    public async Task<IActionResult> Terms(Guid id, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "CUSTOMER");
        if (actor is null) return Forbid();
        var receipt = await changes.AcceptedTerms(actor, id, ct);
        if (receipt is null) return NotFound();
        var (code, terms) = receipt.Value;
        var content = new StringBuilder().AppendLine($"MyPet · Điều kiện đã chấp thuận · {code}")
            .AppendLine($"Bạn đã chấp nhận lúc {PaymentDisplay.Time(terms.AcceptedAtUtc)} (giờ Việt Nam).");
        if (terms.From is { } from && terms.To is { } to)
            content.AppendLine($"Lịch đã báo giá: {BookingDisplay.Date(from)} – {BookingDisplay.Date(to)}");
        if (terms.Total is { } total) content.AppendLine($"Tổng đã báo giá: {BookingDisplay.Money(total)}");
        if (terms.RequiredDeposit is { } deposit) content.AppendLine($"Cọc đã báo giá: {BookingDisplay.Money(deposit)}");
        if (terms.Terms.DropOff is { } drop) content.AppendLine($"Giờ gửi bé: {drop.ToString("HH:mm")}");
        if (terms.Terms.PickUp is { } pick) content.AppendLine($"Giờ đón bé: {pick.ToString("HH:mm")}");
        foreach (var charge in terms.Charges ?? [])
            content.AppendLine($"{charge.Name} {charge.Pet}: {BookingDisplay.Money(charge.Total)}");
        content.AppendLine().AppendLine(terms.Deposit).AppendLine(terms.Changes).AppendLine(terms.Extras);
        foreach (var policy in terms.Terms.Policies)
            content.AppendLine(policy.Title);
        return File(Encoding.UTF8.GetBytes(content.ToString()), "text/plain; charset=utf-8", "dieu-kien-luu-tru-mypet.txt");
    }

    [HttpPost("/Customer/Bookings/{id:guid}/Changes/Preview"), Authorize(Roles = "CUSTOMER")]
    public async Task<IActionResult> Preview(Guid id, [FromForm] StayChangeInput input, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "CUSTOMER");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return Complete("Customer", id, new(422, "Kiểm tra lại các trường ngày, giờ và số lượng."));
        var (result, preview) = await changes.Preview(actor, id, input, ct);
        if (preview is null) return Complete("Customer", id, result);
        var panel = await changes.Read(actor, id, ct);
        return panel is null ? NotFound() : View("~/Areas/Customer/Views/Bookings/ChangePreview.cshtml", new BookingChangeReview(preview, panel.Balance));
    }

    [HttpPost("/Customer/Bookings/{id:guid}/Changes"), Authorize(Roles = "CUSTOMER")]
    public async Task<IActionResult> Submit(Guid id, [FromForm] Guid requestId, [FromForm] StayChangeInput input,
        [FromForm] string fingerprint, [FromForm] string? reason, [FromForm] string? reasonChoice, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "CUSTOMER");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        if (input.Kind == "CANCELLATION" && reasonChoice is not null)
            reason = CancellationReasons.Resolve(reasonChoice, reason);
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            var (_, preview) = await changes.Preview(actor, id, input, ct);
            var panel = preview is null ? null : await changes.Read(actor, id, ct);
            if (preview is null || panel is null) return NotFound();
            ModelState.AddModelError("", "Hãy chọn lý do hủy hoặc mô tả ngắn khi chọn Khác.");
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return View("~/Areas/Customer/Views/Bookings/ChangePreview.cshtml", new BookingChangeReview(preview, panel.Balance));
        }
        return Complete("Customer", id, await changes.Submit(actor, id, requestId, input, fingerprint, reason, ct));
    }

    [HttpGet("/Admin/BookingChanges"), Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Queue(int page, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid || page < 0 || page > 1000) return BadRequest();
        page = Math.Max(page, 1);
        var result = await changes.Queue(actor, page, ct);
        return result is null ? Forbid() : View("~/Areas/Admin/Views/Bookings/ChangeQueue.cshtml",
            new BookingChangeQueue(result.Value.Items, page, result.Value.More && page < 1000));
    }

    [HttpPost("/Admin/Bookings/{id:guid}/Changes/{requestId:guid}/Decision"), Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Decision(Guid id, Guid requestId, [FromForm] bool approve, [FromForm] string reason,
        CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid || !Request.Form.ContainsKey(nameof(approve))) return BadRequest();
        return Complete("Admin", id, await changes.Review(actor, id, requestId, approve, reason, ct));
    }

    [HttpPost("/{role:regex(^(Staff|Admin)$)}/Bookings/{id:guid}/Addons/{addonId:guid}")]
    public async Task<IActionResult> Addon(string role, Guid id, Guid addonId, [FromForm] string stage,
        [FromForm] string reason, [FromForm] int? actualQuantity, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, role.ToUpperInvariant());
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        return Complete(role, id, await changes.Fulfill(actor, id, addonId, stage, reason, ct, actualQuantity));
    }

    [HttpPost("/Admin/Bookings/{id:guid}/Changes/{requestId:guid}/TimeFee"), Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> TimeFee(Guid id, Guid requestId, [FromForm] TimeOnly? observed, [FromForm] string reason,
        [FromForm] DateOnly? observedDate, [FromForm] bool resolvedException, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        return Complete("Admin", id, await changes.RecordTimeFee(actor, id, requestId, observed, reason, ct, observedDate, resolvedException));
    }

    [HttpPost("/Admin/Bookings/{id:guid}/Refunds"), Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Refund(Guid id, [FromForm] Guid receiptId, [FromForm] Guid operation,
        [FromForm] decimal amount, [FromForm] string reason, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        return Complete("Admin", id, await changes.RequestRefund(actor, id, receiptId, operation, amount, reason, ct));
    }

    [HttpPost("/Admin/Bookings/{id:guid}/Refunds/{refundId:guid}"), Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> RefundDecision(Guid id, Guid refundId,
        [FromForm(Name = "decision")] string decision, [FromForm] string evidence, CancellationToken ct)
    {
        var actor = PaymentDisplay.Actor(User, "ADMIN");
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        return Complete("Admin", id, await changes.RefundDecision(actor, id, refundId, decision, evidence, ct));
    }

    private IActionResult Complete(string role, Guid id, BookingOutcome result)
    {
        if (result.Status == 404) return NotFound();
        TempData[result.Status == 200 ? "BookingChangeSuccess" : "BookingChangeError"] = result.Message;
        return LocalRedirect($"/{role}/Bookings/{id}#booking-actions");
    }
}
