using PetHotel.Infrastructure.Persistence.Reviews;

namespace PetHotel.Web.Models.Reviews;

public sealed record ReviewIndexPage(string Role, ReviewQueue Queue, string? Kind, string? Filter = null);
public sealed record ReviewDetailPage(string Role, ReviewWorkspaceDetail Detail, ReviewInput? Draft = null, string? Error = null);
public sealed record PublicReviewScreen(PublicReviewPage Page, string? Kind, int? Stars, Guid? RoomTypeId = null, bool Compact = false);
public sealed class ReviewInput
{
    public int Rating { get; set; }
    public string? Title { get; set; }
    public string? Comment { get; set; }
    public string? Version { get; set; }
    public int Revision { get; set; }
    public List<IFormFile> Photos { get; set; } = [];
    public bool ReplacePhotos { get; set; }
}

public static class ReviewDisplay
{
    public static ReviewSource? Parse(string? kind) => kind switch { "stay" => ReviewSource.Stay, "spa" => ReviewSource.Spa, _ => null };
    public static string Kind(ReviewSource source) => source == ReviewSource.Spa ? "spa" : "stay";
    public static string Label(ReviewSource source) => source == ReviewSource.Spa ? "Spa & Grooming" : "Lưu trú";
    public static string Status(string? status, bool withdrawn) => withdrawn ? "Đã thu hồi" : status switch
    {
        "APPROVED_PUBLIC" => "Công khai", "REJECTED_HIDDEN" => "Đã ẩn vì vi phạm",
        "PENDING" => "Đánh giá lịch sử chưa công khai", _ => "Chưa đánh giá"
    };
    public static string Time(DateTime value) => PetHotel.Web.Models.Support.SupportScreen.Time(value);
    public static string Stars(int n) => new string('★', Math.Clamp(n, 0, 5)) + new string('☆', 5 - Math.Clamp(n, 0, 5));
    public static string Violation(ReviewViolation v) => v switch
    {
        ReviewViolation.Privacy => "Thông tin riêng tư",
        ReviewViolation.HarassmentOrAbuse => "Quấy rối hoặc xúc phạm",
        ReviewViolation.SpamOrFraud => "Spam hoặc gian lận",
        ReviewViolation.IllegalOrUnsafeContent => "Nội dung bất hợp pháp hoặc không an toàn",
        ReviewViolation.UnrelatedContent => "Không liên quan đến dịch vụ",
        _ => "Nội dung vi phạm"
    };
}
