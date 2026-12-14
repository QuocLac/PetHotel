namespace PetHotel.Infrastructure.Application.Analytics;

public sealed record BusinessVariance(decimal Volume, decimal AverageValue)
{
    public static BusinessVariance? Between(OperatingTotals previous, OperatingTotals current)
    {
        if (previous.Services <= 0 || current.Services <= 0) return null;
        var difference = current.Revenue - previous.Revenue;
        var volume = decimal.Round(previous.Revenue / previous.Services * (current.Services - previous.Services),
            0, MidpointRounding.AwayFromZero);
        return new(volume, difference - volume);
    }
}
