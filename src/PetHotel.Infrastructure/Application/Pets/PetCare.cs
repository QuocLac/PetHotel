using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Application.Pets;

public sealed class PetCarePolicy
{
    public Dictionary<string, string[]> RequiredVaccines { get; set; } = new(StringComparer.Ordinal);

    public IReadOnlyList<string> ForSpecies(string species)
    {
        if (!RequiredVaccines.TryGetValue(species, out var codes) || codes.Length == 0) return [];
        var normalized = codes.Select(VaccineCode).ToArray();
        return normalized.Any(code => code is null) ? [] : normalized.OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
    }

    public static string VaccineLabel(string? code) => code switch
    {
        "RABIES" => "Dại",
        "DHPP" => "DHPP / DAPP",
        "BORDETELLA" => "Bordetella",
        "FVRCP" => "FVRCP",
        _ => code ?? ""
    };

    public static string? VaccineCode(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        "DAPP" => "DHPP",
        { Length: > 0 and <= 50 } value when value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') => value,
        _ => null
    };

    public static string? Note(string? input, int max, bool required = false)
    {
        if (input?.Length > max || input?.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) == true)
            return null;

        return string.IsNullOrWhiteSpace(input) ? (required ? null : "") : input.Trim();
    }

    public static bool ActiveDuring(PetMedicationInstruction medication, DateOnly from, DateOnly to) =>
        medication.IsActive && (!medication.StartDate.HasValue || medication.StartDate <= to) &&
        (!medication.EndDate.HasValue || medication.EndDate >= from);

    public static VaccineCheck Check(string code, IEnumerable<PetVaccination> vaccinations,
        IReadOnlySet<Guid> certificates, DateOnly today, DateOnly checkout)
    {
        var matching = vaccinations.Where(v => VaccineCode(v.VaccineTypeCode) == code && v.AdministeredDate <= today).ToArray();
        var verified = matching.Where(v => v.VerificationStatus == "VERIFIED" && v.VerifiedAtUtc.HasValue &&
            v.VerifiedByStaffUserId.HasValue && (v.VerificationSource == "PAPER" ||
                v.VerificationSource == "CERTIFICATE" && v.CertificateMediaAssetId is Guid id && certificates.Contains(id)))
            .OrderByDescending(v => v.ExpiresOnDate).ThenByDescending(v => v.AdministeredDate).ThenBy(v => v.Id).FirstOrDefault();

        if (verified?.ExpiresOnDate >= checkout) return new(code, "READY", verified);
        if (verified?.ExpiresOnDate is not null) return new(code, "EXPIRES_BEFORE_CHECKOUT");
        if (matching.Length == 0) return new(code, "MISSING");
        if (matching.All(v => !v.ExpiresOnDate.HasValue)) return new(code, "NO_EXPIRY");
        return new(code, "UNVERIFIED");
    }
}

public sealed record VaccineCheck(string Code, string Status, PetVaccination? Accepted = null);

public sealed record CareProfileInput(string? FeedingScheduleNote, string? Allergies, string? MedicalConditions,
    string? BehavioralNotes, string? SpecialCareInstructions, string? VetClinicName, string? VetPhone, long Version);

public sealed record MedicationInput(string? MedicationName, string? Dosage, string? FrequencyAndTiming,
    string? AdministrationRoute, DateOnly? StartDate, DateOnly? EndDate, string? Notes, long Version);

public sealed record VaccineInput(string? VaccineTypeCode, string? VaccineName, DateOnly? AdministeredDate,
    DateOnly? ExpiresOnDate, string? ClinicOrVetName, string? BatchOrLotNumber, long Version);

public sealed record VaccineReviewInput(string? Source, bool Approved, DateOnly? AdministeredDate,
    DateOnly? ExpiresOnDate, string? Note, long Version);

public sealed record PetCareView(Pet Pet, PetHealthProfile? Profile, IReadOnlyList<PetMedicationInstruction> Medications,
    IReadOnlyList<PetVaccination> Vaccinations, IReadOnlySet<Guid> Certificates, IReadOnlyList<string> RequiredVaccines);

public sealed record IntakeBelonging(string? Name, int? Quantity, string? Condition);
public sealed record IntakeInput(bool IdentityConfirmed, decimal? WeightKg, string? HealthDecision,
    string? ConditionNote, string? HandoffName, string? HandoffPhone, bool MedicationConfirmed, string? MedicationNote,
    IReadOnlyList<IntakeBelonging> Belongings, string? Version);

public sealed record AdmissionView(Guid ItemId, Booking Booking, PetCareView Care, string? RoomCode,
    IReadOnlyList<VaccineCheck> Vaccines, StayRecord? Stay, IReadOnlyList<StayBelongingItem> Belongings,
    AdmissionSnapshot? Snapshot, string Version, string? LastBlock, string? HoldObservation);

public sealed record AdmissionSnapshot(int Schema, string PetCode, string PetName, string Species,
    string? MicrochipNumber, string RoomCode, DateOnly PlannedCheckIn, DateOnly PlannedCheckout,
    PetHealthProfile? OwnerCare, IReadOnlyList<PetMedicationInstruction> MedicationInstructions,
    string? MedicationHandover, IReadOnlyList<PetVaccination> VerifiedVaccines);

public static class AdmissionRules
{
    public static bool WeightValid(decimal? weight) =>
        weight is > 0 and <= 150 && decimal.Round(weight.Value, 2) == weight.Value;

    public static bool CapacityFits(Room room, RoomType type, string species, decimal actualWeight,
        IReadOnlyCollection<decimal> otherWeights) =>
        species == type.TargetSpecies && actualWeight >= type.MinWeightKg && actualWeight <= type.MaxWeightKg &&
        otherWeights.Count < Math.Min(room.SlotCapacity, type.MaxSlotsPerRoom) &&
        (type.MaxCombinedWeightKg is not { } max || (actualWeight + otherWeights.Sum()) <= max);

    public static string? Block(DateOnly today, DateOnly planned, string? decision, bool validAllocation,
        bool knownPolicy, bool hasRequiredVaccines, bool compatibleWeight)
    {
        if (decision == "REVIEW") return "Có dấu hiệu cần xem xét. Tạm dừng và báo Admin.";
        if (today != planned) return "Ngày đến khác lịch đã xác nhận. Chuyển Admin điều phối.";
        if (!validAllocation) return "Phòng đã phân hiện không phù hợp hoặc lịch phòng đã thay đổi. Chuyển Admin điều phối.";
        if (!knownPolicy) return "Thiếu cấu hình vaccine cho loài này. Chuyển Admin kiểm tra.";
        if (!hasRequiredVaccines) return "Hồ sơ vaccine chưa đủ điều kiện đến ngày trả bé. Bổ sung và xác minh trước khi nhận.";
        if (!compatibleWeight) return "Cân nặng vượt sức chứa hoặc đổi bậc giá. Chuyển Admin điều phối.";
        return null;
    }
}
