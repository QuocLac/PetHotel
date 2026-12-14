using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Grooming;

public sealed record GroomingSlot(DateTime LocalStart, IReadOnlyList<GroomingStaff> Staff);
public sealed record GroomingSchedule(DateOnly Date, bool Calendar, GroomingAppointment[] Appointments,
    IReadOnlyDictionary<Guid, string> StaffNames, int Page, bool HasNext, GroomingShift[] Shifts, bool Transfers);
public sealed record GroomingDetail(GroomingAppointment Appointment, string? StaffName, Guid? HotelBookingId,
    PetHealthProfile? Health, GroomingStaff[] AssignableStaff, GroomingService[] Offers, decimal Received, decimal Pending)
{
    public bool IncludesOnlineReceipts { get; init; }
    public bool HasOnlineSettlementHold { get; init; }
    public bool HasOnlineReconciliation { get; init; }
    public decimal AmountDue => GroomingBalance.AmountDue(Appointment);
    public decimal Outstanding => Math.Max(0, AmountDue - Received);
    public decimal Overpaid => Math.Max(0, Received - AmountDue);
}

public sealed record GroomingHotelOption(Guid AddonId, string Pet, string Service, decimal Price);
