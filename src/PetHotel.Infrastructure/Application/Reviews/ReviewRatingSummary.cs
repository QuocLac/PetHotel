namespace PetHotel.Infrastructure.Application.Reviews;

/// <summary>Counts must come from approved, currently visible review revisions only.</summary>
public sealed record ReviewRatingSummary(long One, long Two, long Three, long Four, long Five)
{
    public long Count => checked(One + Two + Three + Four + Five);

    public decimal? Average => Count == 0 ? null :
        decimal.Round((One + 2m * Two + 3m * Three + 4m * Four + 5m * Five) / Count, 1,
            MidpointRounding.AwayFromZero);

    public long CountFor(int rating) => rating switch
    {
        1 => One, 2 => Two, 3 => Three, 4 => Four, 5 => Five,
        _ => throw new ArgumentOutOfRangeException(nameof(rating))
    };

    public decimal? Percentage(int rating)
    {
        var count = CountFor(rating);
        return Count == 0 ? null : decimal.Round(100m * count / Count, 1, MidpointRounding.AwayFromZero);
    }

    public static ReviewRatingSummary FromRatings(IEnumerable<int> ratings)
    {
        var counts = new long[5];
        foreach (var rating in ratings)
        {
            if (!ReviewRules.ValidRating(rating)) throw new ArgumentOutOfRangeException(nameof(ratings));
            counts[rating - 1]++;
        }
        return new(counts[0], counts[1], counts[2], counts[3], counts[4]);
    }
}
