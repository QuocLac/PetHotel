using PetHotel.Web.Models.Bookings;

namespace PetHotel.Tests.Integration.Bookings;

public sealed class RoomCoverFallbackTests
{
    [Fact]
    public void KnownRoomTypesResolveToTenDistinctLocalCoverPaths()
    {
        var names = new[] { "Mầm Non", "Hiên Nắng", "Vòm Lá", "Không gian Sân Mây dành cho những người bạn lớn", "Nhà Chung Nhỏ", "Suite Gia Đình", "Ổ Nắng", "Bệ Cửa Sổ", "Tổ An Yên", "Suite Leo Trèo" };
        var covers = names.Select((name, i) => new RoomCover(null, name, i < 6 ? "DOG" : "CAT", 1)).ToArray();
        Assert.All(covers, c => Assert.NotNull(c.LocalCover));
        Assert.Equal(10, covers.Select(c => c.LocalCover).Distinct().Count());
        Assert.Equal(4, covers.Take(4).Select(c => c.Illustration).Distinct().Count());
        Assert.Equal("Sân Mây", RoomCover.DisplayName(names[3]));
    }
}
