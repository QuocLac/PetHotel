using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Persistence.Payments;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Web.ViewComponents;

public sealed class BookingPaymentsViewComponent(IPaymentService payments, SqlVnPaySandboxPayments onlinePayments,
    IConfiguration configuration, TimeProvider clock) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(Guid bookingId, string area)
    {
        var actor = PaymentDisplay.Actor(UserClaimsPrincipal, area.ToUpperInvariant());
        if (actor is null) return Content(string.Empty);
        var ct = HttpContext.RequestAborted;
        var payment = await payments.GetAsync(actor, bookingId, ct);
        if (payment is null) return Content(string.Empty);
        var stay = ViewData["BookingActions"] as StayChangePanel;
        var online = await onlinePayments.ForBookingOrder(actor, bookingId, ct);
        Guid? returned = null;
        if (Guid.TryParse(ViewContext.TempData.Peek(OnlinePaymentDisplay.ReturnedPaymentKey) as string, out var id) &&
            online.Any(row => row.Id == id))
        {
            returned = id;
            ViewContext.TempData.Remove(OnlinePaymentDisplay.ReturnedPaymentKey);
        }
        var now = clock.GetUtcNow().UtcDateTime;
        return View(new BookingPaymentsPanel(payment, area, BookingPaymentsPanel.ReadHistoryPage(Request.Query))
        {
            Charges = stay?.Charges ?? [],
            HasOpenTiming = stay?.Timing.Any(x => x.Result is null) == true,
            TransferDestination = area == "Customer" ? ManualTransferDestination.Read(configuration) : null,
            OnlinePayments = online.Select(row => OnlinePaymentDisplay.ForOrder(row, now, area == "Customer" && onlinePayments.CanQueryProvider)).ToArray(),
            ReturnedPayment = returned
        });
    }
}
