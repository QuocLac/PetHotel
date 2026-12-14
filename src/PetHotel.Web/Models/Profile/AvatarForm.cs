using System.ComponentModel.DataAnnotations;
namespace PetHotel.Web.Models.Profile;

public sealed class AvatarForm
{
    [Required, StringLength(64, MinimumLength = 64)] public string Version { get; set; } = "";
    [Display(Name = "Chọn ảnh đại diện")] public IFormFile? Image { get; set; }
    public string FullName { get; set; } = "";
    public bool HasAvatar { get; set; }
}
