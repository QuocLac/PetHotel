using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Grooming;

internal readonly record struct GroomingBalance(decimal Total, decimal Received, decimal Pending)
{
    internal decimal Unreported => Total - Received - Pending;

    internal static GroomingBalance From(GroomingAppointment appointment) => new(AmountDue(appointment),
        appointment.Payments.Where(p => p.Status == GroomingPaymentStatus.Confirmed)
            .Sum(p => p.Kind == GroomingPaymentKind.Refund ? -p.Amount : p.Amount),
        appointment.Payments.Where(p => p.Status == GroomingPaymentStatus.Pending).Sum(p => p.Amount));

    internal static decimal AmountDue(GroomingAppointment appointment) =>
        Math.Max(0, (appointment.FinalAmount ?? 0) - appointment.Adjustments.Sum(a => a.Reduction));

    internal static decimal CompletedServices(IEnumerable<GroomingLine> lines) =>
        lines.Where(line => line.Status == GroomingLineStatus.Completed).Sum(line => line.Price);

    internal static decimal Refundable(IEnumerable<GroomingPayment> payments, GroomingPayment receipt) =>
        receipt.Amount - payments.Where(p => p.RefundedPaymentId == receipt.Id &&
            p.Status == GroomingPaymentStatus.Confirmed).Sum(p => p.Amount);
}
