using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Web.Models.Payments;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Areas.Customer.Controllers;

[Area("Customer"), Route("Customer/OnlinePayments"), Authorize(Roles = "CUSTOMER"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OnlinePaymentsController(SqlVnPaySandboxPayments payments) : Controller
{
    private Guid Customer => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    [HttpGet("")]
    public IActionResult Index() => LocalRedirect("/Customer/Bookings");

    [HttpPost("Start")]
    public async Task<IActionResult> Start(Guid target, string? purpose, CancellationToken ct)
    {
        var row = ModelState.IsValid && purpose is not null ? await payments.Start(Customer, target, purpose, false, ct) : null;
        if (row is not null) return Redirect(payments.Link(row, Admission.Address(HttpContext)).AbsoluteUri);

        const string notice = "Chưa thể mở phiên thanh toán. Hãy kiểm tra số tiền còn phải trả hoặc chọn phương thức khác.";
        if (target != Guid.Empty && purpose is "DEPOSIT" or "BALANCE")
        {
            TempData["PaymentError"] = notice;
            return LocalRedirect($"/Customer/Bookings/{target:D}#booking-payment");
        }
        if (target != Guid.Empty && purpose == "GROOMING")
        {
            TempData["GroomingNotice"] = notice;
            return LocalRedirect($"/Customer/Grooming/{target:D}#grooming-payment");
        }
        return BadRequest();
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        var row = await payments.Detail(id, Customer, false, ct);
        if (row is null || row.IsSimulated) return NotFound();
        if (TempData.Peek(OnlinePaymentDisplay.ProviderReturnKey) is string returned && returned == id.ToString("D"))
        {
            TempData.Remove(OnlinePaymentDisplay.ProviderReturnKey);
            if (row.Status == "PENDING_PROVIDER") await payments.Query(id, Customer, false, ct);
        }
        return ShowInOrder(row);
    }

    [HttpPost("{id:guid}/Query")]
    public async Task<IActionResult> Query(Guid id, CancellationToken ct)
    {
        var row = await payments.Detail(id, Customer, false, ct);
        if (row is null || row.IsSimulated) return NotFound();
        await payments.Query(id, Customer, false, ct);
        return ShowInOrder(row);
    }

    private IActionResult ShowInOrder(VnPaySandboxPayment payment)
    {
        if (payments.CanOpenCheckout) TempData[OnlinePaymentDisplay.ReturnedPaymentKey] = payment.Id.ToString("D");
        return LocalRedirect(OnlinePaymentDisplay.CustomerOrderPath(payment, payments.CanOpenCheckout));
    }
}
