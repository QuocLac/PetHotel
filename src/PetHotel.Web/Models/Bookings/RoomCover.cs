using PetHotel.Infrastructure.Application.Catalog;

namespace PetHotel.Web.Models.Bookings;

public sealed record RoomCover(CatalogPhoto? Photo, string RoomName, string Species, int Capacity)
{
    public string? PhotoUrl { get; init; }
    public bool Eager { get; init; }
    public bool Preview { get; init; }

    private string? KnownType => RoomName switch
    {
        "Mầm Non" => "d01", "Hiên Nắng" => "d02", "Vòm Lá" => "d03",
        "Nhà Chung Nhỏ" => "d05", "Suite Gia Đình" => "d06",
        "Ổ Nắng" => "c01", "Bệ Cửa Sổ" => "c02", "Tổ An Yên" => "c03", "Suite Leo Trèo" => "c04",
        _ when RoomName.StartsWith("Không gian Sân Mây", StringComparison.Ordinal) || RoomName == "Sân Mây" => "d04",
        _ => null
    };
    public string? LocalCover => KnownType is { } key ? $"/images/mypet/rooms/{key}.jpg" : null;
    public string Illustration => KnownType switch
    {
        "d01" => "/images/mypet/mypet-photo-dog-companion.jpg",
        "d02" => "/images/design-demo/pet-lounge.jpg",
        "d03" => "/images/mypet/mypet-photo-dog-play.jpg",
        "d04" => "/images/design-demo/dog-suite.jpg",
        "d05" => "/images/design-demo/garden-play.jpg",
        "d06" => "/images/mypet/mypet-photo-pet-friendship.jpg",
        "c01" => "/images/design-demo/cat-rest.jpg",
        "c02" => "/images/design-demo/cat-window.jpg",
        "c03" => "/images/mypet/mypet-photo-cat-rest.jpg",
        "c04" => "/images/mypet/mypet-photo-pet-friendship.jpg",
        _ when Species == "CAT" => "/images/design-demo/cat-rest.jpg",
        _ when Capacity > 1 => "/images/mypet/mypet-photo-dog-companion.jpg",
        _ => "/images/design-demo/pet-lounge.jpg"
    };
    public static string DisplayName(string name) => name.StartsWith("Không gian Sân Mây", StringComparison.Ordinal) ? "Sân Mây" : name;
    public static string Summary(string? summary, string species)
        => string.IsNullOrWhiteSpace(summary) || summary.StartsWith("Không gian lưu trú tham khảo", StringComparison.OrdinalIgnoreCase)
            ? (species == "CAT" ? "Không gian nghỉ ngơi dành cho mèo." : "Không gian nghỉ ngơi dành cho chó.")
            : summary;
    public bool ShowSourceNote { get; init; }
    public string IllustrationAlt => Species == "CAT" ? "Mèo trong không gian nghỉ ngơi" : "Chó trong không gian nghỉ ngơi và vui chơi";

    public static string? ReferenceLabel(CatalogPhoto photo) =>
        photo.Source == CatalogSource.KindLabel("ILLUSTRATION") ? "Ảnh tham khảo" : null;

    public static string Description(CatalogPhoto photo, string roomName) =>
        ReferenceLabel(photo) is not null ? $"Ảnh tham khảo loại phòng {roomName}" :
        string.IsNullOrWhiteSpace(photo.Caption) ? $"Ảnh loại phòng {roomName}" : photo.Caption;
}
