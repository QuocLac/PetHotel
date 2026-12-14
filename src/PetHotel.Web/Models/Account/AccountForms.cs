using System.ComponentModel.DataAnnotations;
using PetHotel.Infrastructure.Application.Auth;
namespace PetHotel.Web.Models.Account;

public class EmailForm : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập email."), Display(Name = "Email")] public string Email { get; set; } = "";
    public virtual IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Credentials.Email(Email) is null) yield return new("Địa chỉ email không hợp lệ.", [nameof(Email)]);
    }
}
public class LoginForm : EmailForm
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu."), MaxLength(128, ErrorMessage = "Mật khẩu không được vượt quá 128 ký tự."), DataType(DataType.Password), Display(Name = "Mật khẩu")] public string Password { get; set; } = "";
    [Display(Name = "Duy trì đăng nhập trên thiết bị này")] public bool RememberSession { get; set; }
    public string? ReturnUrl { get; set; }
}
public class PasswordForm : EmailForm
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu."), DataType(DataType.Password), Display(Name = "Mật khẩu mới")] public string Password { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu."), Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp."), DataType(DataType.Password), Display(Name = "Nhập lại mật khẩu")] public string ConfirmPassword { get; set; } = "";
    public override IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var error in base.Validate(context)) yield return error;
        if (!Credentials.Strong(Password)) yield return new("Mật khẩu dài 8–128 ký tự, gồm chữ hoa, chữ thường và số.", [nameof(Password)]);
    }
}
public sealed class RegisterForm : PasswordForm
{
    [Required(ErrorMessage = "Vui lòng nhập họ và tên."), MaxLength(150, ErrorMessage = "Họ và tên không được vượt quá 150 ký tự."), Display(Name = "Họ và tên")] public string FullName { get; set; } = "";
    [MaxLength(20, ErrorMessage = "Số điện thoại không được vượt quá 20 ký tự."), Display(Name = "Số điện thoại")] public string? PhoneNumber { get; set; }
    public bool AcceptPrivacyPolicy { get; set; }
    public bool AcceptMarketing { get; set; }
    [Required(ErrorMessage = "Vui lòng tải lại trang để xác nhận chính sách bảo mật."), MaxLength(32, ErrorMessage = "Phiên bản chính sách bảo mật không hợp lệ. Vui lòng tải lại trang.")] public string PrivacyPolicyVersion { get; set; } = "";
    [MaxLength(32, ErrorMessage = "Phiên bản điều khoản tiếp thị không hợp lệ. Vui lòng tải lại trang.")] public string? MarketingPolicyVersion { get; set; }
    public override IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var error in base.Validate(context)) yield return error;
        if (!AcceptPrivacyPolicy) yield return new("Bạn cần xác nhận chính sách bảo mật.", [nameof(AcceptPrivacyPolicy)]);
    }
}
public sealed class ResetForm : PasswordForm
{
    [Required(ErrorMessage = "Vui lòng nhập mã đặt lại mật khẩu."), MaxLength(4096, ErrorMessage = "Mã đặt lại mật khẩu không hợp lệ."), Display(Name = "Mã đặt lại mật khẩu")] public string Token { get; set; } = "";
}
