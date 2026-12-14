using System.ComponentModel.DataAnnotations;

namespace PetHotel.Web.Models.Profile;

public sealed class PersonalProfileForm
{
    [Display(Name = "Họ và tên")] public string? FullName { get; set; }
    [Display(Name = "Số điện thoại liên hệ")] public string? PhoneNumber { get; set; }
    [Required(ErrorMessage = "Biểu mẫu không còn hợp lệ. Vui lòng tải lại hồ sơ."),
     StringLength(4096, ErrorMessage = "Biểu mẫu không còn hợp lệ. Vui lòng tải lại hồ sơ.")]
    public string Version { get; set; } = "";
}
