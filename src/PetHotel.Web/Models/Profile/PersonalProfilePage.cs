using PetHotel.Infrastructure.Application.Profiles;

namespace PetHotel.Web.Models.Profile;

public sealed record ProfileHeaderView(string FullName, string Role, string Status, string ImageUrl, string? ActionHref = null, string? ActionLabel = null);
public sealed record ProfileInformationItem(string Label, string? Value);
public sealed record PersonalProfilePage(OwnProfile Profile, PersonalProfileForm Personal, AvatarForm Avatar,
    bool PersonalReloadRequired = false, bool AvatarReloadRequired = false)
{
    public bool CanEdit => PersonalProfileRules.Internal(Profile.Role);
    public ProfileHeaderView Header => new(Profile.FullName, Profile.Role, Profile.Status, "/Account/Avatar",
        CanEdit ? "#personal-info" : "#avatar-title", CanEdit ? "Cập nhật thông tin" : "Đổi ảnh đại diện");
}
