namespace PetHotel.Infrastructure.Domain;

public sealed class HotelProfileSetting
{
    public int Id { get; set; } = 1;
    public string HotelName { get; set; } = string.Empty;
    public string AddressText { get; set; } = string.Empty;
    public string OpeningHoursText { get; set; } = string.Empty;
    public TimeOnly StandardCheckInTime { get; set; }
    public TimeOnly StandardCheckOutTime { get; set; }
    public string HotlinePhone { get; set; } = string.Empty;
    public string SupportEmail { get; set; } = string.Empty;
    public string? ZaloContactUrl { get; set; }
    public string? GoogleMapsDirectionsUrl { get; set; }
    public string? GoogleMapsEmbedUrl { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
