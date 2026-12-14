using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.Controllers;

[Route("Payments/VnPay")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentGatewayController(SqlVnPaySandboxPayments payments) : Controller
{
    [HttpGet("Ipn")]
    public async Task<IActionResult> Ipn(CancellationToken ct)
    {
        if (!payments.CanUseProviderBackOffice) return NotFound();
        var receipt = Callback();
        var code = receipt is null ? "97" : await payments.Receive(receipt, ct);
        return new JsonResult(new { RspCode = code, Message = code switch
        {
            "00" => "Confirm success",
            "01" => "Order not found",
            "02" => "Order already confirmed",
            "04" => "Invalid amount",
            "97" => "Invalid signature",
            _ => "Retry later"
        } }) { SerializerSettings = new System.Text.Json.JsonSerializerOptions() };
    }

    [HttpGet("Return")]
    public IActionResult Return()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var receipt = Callback();
        if (receipt is null) return View("InvalidReturn");
        if (payments.CanQueryProvider) TempData[OnlinePaymentDisplay.ProviderReturnKey] = receipt.RequestId.ToString("D");
        return Redirect($"/Customer/OnlinePayments/{receipt.RequestId:D}");
    }

    private GatewayReceipt? Callback()
    {
        var query = Request.Query;
        if (query.Count > 25 || query.Any(x => x.Value.Count != 1)) return null;
        return payments.Interpret(query.ToDictionary(x => x.Key, x => x.Value[0] ?? "", StringComparer.Ordinal));
    }
}
