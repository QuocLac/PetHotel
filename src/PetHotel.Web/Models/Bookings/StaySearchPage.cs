using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Catalog;

namespace PetHotel.Web.Models.Bookings;

public sealed record StaySearchResult(StayOffer Offer, PublicRoomType? Room);

public sealed class StaySearchPage
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public TimeOnly? DropOff { get; init; }
    public TimeOnly? PickUp { get; init; }
    public string? Species { get; set; }
    public decimal? WeightKg { get; init; }
    public int PetCount { get; init; } = 1;
    public StayQuery? Query { get; set; }
    public PublicRoomType? SelectedRoom { get; set; }
    public IReadOnlyList<PublicRoomType> Catalog { get; set; } = [];
    public IReadOnlyList<StaySearchResult> Results { get; set; } = [];
    public bool HasMoreRooms { get; set; }
    public string? Error { get; set; }
}
