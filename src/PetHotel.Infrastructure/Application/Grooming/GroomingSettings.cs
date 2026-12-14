using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Grooming;

public sealed record GroomingSettings(
    IReadOnlyList<GroomingCategory> Categories,
    IReadOnlyList<GroomingService> Services,
    IReadOnlyList<GroomingStaff> Staff,
    IReadOnlyList<GroomingCapability> Capabilities,
    IReadOnlyList<GroomingShift> Shifts,
    IReadOnlyList<AddonService> HotelAddons,
    DateOnly Date);
