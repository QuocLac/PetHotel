using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using PetHotel.Infrastructure.Application.Bookings;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Persistence.Bookings;
using PetHotel.Web.Models.Bookings;

namespace PetHotel.Web.Controllers;

[AllowAnonymous, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StayController(SqlStayAvailabilityService availability, IPublicRoomCatalogReader catalog,
    ILogger<StayController> logger) : Controller
{
    [HttpGet("/Stay/Search")]
    public async Task<IActionResult> Search(DateOnly? from, DateOnly? to, string? species,
        decimal? weightKg, int petCount = 1, Guid? roomTypeId = null, string? mode = null,
        TimeOnly? dropOff = null, TimeOnly? pickUp = null, CancellationToken ct = default)
    {
        if (Request.Query.Any(x => x.Value.Count != 1 ||
            x.Key is not ("from" or "to" or "species" or "weightKg" or "petCount" or "roomTypeId" or "mode" or "dropOff" or "pickUp")) ||
            mode is not (null or "hourly"))
            return BadRequest();

        var submitted = Request.Query.ContainsKey("from") || Request.Query.ContainsKey("to") ||
            Request.Query.ContainsKey("weightKg") || Request.Query.ContainsKey("petCount");
        var page = new StaySearchPage
        {
            From = from, To = to, Species = species, WeightKg = weightKg, PetCount = petCount,
            DropOff = dropOff, PickUp = pickUp ?? dropOff
        };
        try
        {
            if (roomTypeId is { } id)
            {
                page.SelectedRoom = await catalog.FindType(id, ct);
                page.Species ??= page.SelectedRoom?.Constraints.Species;
            }

            var timing = from is { } arrival && to is { } departure
                ? TimedStay.Parse(arrival, departure, page.DropOff, page.PickUp) : null;
            if (submitted && ModelState.IsValid && timing is not null &&
                availability.ValidPeriod(timing.ArrivalDate, timing.InventoryEnd, timing) && page.Species is "DOG" or "CAT" &&
                weightKg is > 0 and <= 200 && petCount is >= 1 and <= 10)
            {
                var query = new StayQuery(timing.ArrivalDate, timing.InventoryEnd, page.Species, weightKg.Value, petCount)
                    { Timing = timing };
                var offers = await availability.Search(query, ct);
                var results = new List<StaySearchResult>();
                foreach (var offer in offers)
                {
                    if (page.SelectedRoom is not null && offer.RoomTypeId != page.SelectedRoom.Id) continue;
                    var room = page.SelectedRoom ?? await catalog.FindType(offer.RoomTypeId, ct);
                    if (room is not null) results.Add(new StaySearchResult(offer, room));
                }
                page.Query = query;
                page.Results = results;
            }
            else
            {
                if (submitted)
                    page.Error = "Chọn ngày giờ đón sau ngày giờ gửi, rồi nhập loài, cân nặng và số bé để tìm phòng.";
                if (page.SelectedRoom is { } selected)
                    page.Catalog = [selected];
                else
                {
                    var rooms = await catalog.List(size: 12, ct: ct);
                    page.Catalog = rooms.Items;
                    page.HasMoreRooms = rooms.Total > rooms.Items.Count;
                }
            }
        }
        catch (Exception error) when (error is SqlException or IOException or TimeoutException)
        {
            logger.LogWarning("Stay search failed. Error type: {ErrorType}, SQL number: {SqlNumber}.",
                error.GetType().Name, (error as SqlException)?.Number);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            page.Error = "MyPet chưa tải được phòng. Vui lòng thử lại sau ít phút.";
        }
        return View("~/Views/Stay/Search.cshtml", page);
    }
}
