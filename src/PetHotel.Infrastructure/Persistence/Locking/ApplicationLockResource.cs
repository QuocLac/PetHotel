namespace PetHotel.Infrastructure.Persistence.Locking;

public enum ApplicationLockFamily
{
    Inventory = 10,
    AdminInvariant = 20,
    Promotion = 30,
    UserConsent = 40,
    Review = 50
}

public sealed record ApplicationLockResource : IComparable<ApplicationLockResource>
{
    public const string InventoryResourceName = "pethotel:inventory";
    public const string AdminInvariantResourceName = "pethotel:admin-invariant";
    public const string PromotionPrefix = "pethotel:promo:";
    public const string UserConsentPrefix = "pethotel:consent:";

    public string Name { get; }
    public ApplicationLockFamily Family { get; }

    private ApplicationLockResource(string name, ApplicationLockFamily family)
    {
        Name = name;
        Family = family;
    }

    public static ApplicationLockResource Inventory { get; } =
        new(InventoryResourceName, ApplicationLockFamily.Inventory);

    public static ApplicationLockResource AdminInvariant { get; } =
        new(AdminInvariantResourceName, ApplicationLockFamily.AdminInvariant);

    public static ApplicationLockResource ForPromotion(Guid promotionCodeId)
    {
        if (promotionCodeId == Guid.Empty)
            throw new ArgumentException("PromotionCodeId must not be empty.", nameof(promotionCodeId));

        return new(
            string.Concat(PromotionPrefix, promotionCodeId.ToString("D").ToUpperInvariant()),
            ApplicationLockFamily.Promotion);
    }

    public static ApplicationLockResource ForUserConsent(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId must not be empty.", nameof(userId));

        return new(
            string.Concat(UserConsentPrefix, userId.ToString("D").ToUpperInvariant()),
            ApplicationLockFamily.UserConsent);
    }

    public static ApplicationLockResource ForReview(Guid sourceId, bool grooming)
    {
        if (sourceId == Guid.Empty) throw new ArgumentException("Review source is required.", nameof(sourceId));
        return new($"pethotel:review:{(grooming ? "spa" : "stay")}:{sourceId.ToString("D").ToUpperInvariant()}",
            ApplicationLockFamily.Review);
    }

    public static IReadOnlyList<ApplicationLockResource> OrderCanonically(IEnumerable<ApplicationLockResource> resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        return resources
            .Distinct()
            .OrderBy(r => r)
            .ToArray();
    }

    public int CompareTo(ApplicationLockResource? other)
    {
        if (other is null) return 1;
        var familyComparison = ((int)Family).CompareTo((int)other.Family);
        return familyComparison != 0
            ? familyComparison
            : StringComparer.Ordinal.Compare(Name, other.Name);
    }

    public override string ToString() => Name;
}
