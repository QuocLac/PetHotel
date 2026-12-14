using PetHotel.Infrastructure.Domain;
using PetHotel.Web.Models.Grooming;

namespace PetHotel.Tests.Integration.Grooming;

public sealed class GroomingServiceCardTests
{
    [Fact]
    public void CardUsesActivePricesAndSafeCoverFallback()
    {
        var service = new GroomingService
        {
            Id = Guid.NewGuid(), Name = "Chăm sóc mèo", CoverPath = "https://example.invalid/image.jpg",
            Rates =
            [
                new() { Species = "CAT", Price = 150_000, Minutes = 45 },
                new() { Species = "CAT", Price = 200_000, Minutes = 60 },
                new() { Species = "DOG", Price = 10_000, Minutes = 5, IsActive = false }
            ]
        };
        var card = new GroomingServiceCard(service, Selected: true);
        Assert.True(card.BookingMode);
        Assert.True(card.Selected);
        Assert.Equal("Mèo", card.Species);
        Assert.Equal("45–60 phút", card.Duration);
        Assert.Equal("Từ " + GroomingDisplay.Money(150_000), card.Price);
        Assert.Equal(GroomingDisplay.Money(150_000) + " – " + GroomingDisplay.Money(200_000), card.PriceRange);
        Assert.Equal("/images/mypet/spa/cat-care.jpg", card.Cover);
        Assert.StartsWith("groom-service-", card.DialogId);
    }

    [Fact]
    public void CatalogUsesConfiguredCoverAndBookingLink()
    {
        var service = new GroomingService { CoverPath = "/images/mypet/mypet-spa-01-hydro-wellness.jpg" };
        var card = new GroomingServiceCard(service, "/Customer/Grooming/New");
        Assert.False(card.BookingMode);
        Assert.Equal(service.CoverPath, card.Cover);
        Assert.Equal("Liên hệ", card.Price);
    }
}
