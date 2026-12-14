using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Web.Areas.Admin.Models;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Area("Admin")]

[Authorize(Roles = "ADMIN")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestFormLimits(ValueCountLimit = 20, KeyLengthLimit = 128, ValueLengthLimit = 4096)]
[RequestSizeLimit(16384)]
[Route("Admin/Users/{id:guid}/CorrectStaffCode")]
public sealed class StaffCodeCorrectionController(IStaffCodeCorrectionService correction) : Controller
{
    private Guid ActorUserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? id : Guid.Empty;
    private string CookieStamp => User.FindFirstValue(SessionSecurity.Stamp) ?? "";
    private const string ViewPath = "~/Areas/Admin/Views/Users/CorrectStaffCode.cshtml";

    [HttpGet("")]
    public async Task<IActionResult> Edit(Guid id)
    {
        try { return await Render(id, new()); }
        catch (Exception ex) when (SessionSecurity.Unavailable(ex)) { return StatusCode(503); }
    }

    [HttpPost("")]
    public async Task<IActionResult> Edit(Guid id, StaffCodeCorrectionForm form)
    {
        try
        {
            var result = await correction.CorrectAsync(
                new StaffCodeCorrectionRequest(
                    ActorUserId, CookieStamp, id, form.ExpectedStaffCode,
                    form.NewStaffCode, form.Reason,
                    Admission.Address(HttpContext), HttpContext.TraceIdentifier),
                HttpContext.RequestAborted);

            switch (result)
            {
                case StaffCodeCorrectionOutcome.Updated:
                    TempData["AdminCodeCorrectionSuccess"] = "Đã hiệu chỉnh mã nhân viên và ghi nhật ký kiểm toán. Phiên đăng nhập cũ của tài khoản được cập nhật không còn hiệu lực.";
                    return RedirectToAction(nameof(Edit), new { id });
                case StaffCodeCorrectionOutcome.Forbidden:
                    return StatusCode(403);
                case StaffCodeCorrectionOutcome.NotFound:
                    return NotFound();
                case StaffCodeCorrectionOutcome.Unavailable:
                    Response.Headers.RetryAfter = "5";
                    return StatusCode(503);
                case StaffCodeCorrectionOutcome.Cancelled:
                    return StatusCode(499);
                case StaffCodeCorrectionOutcome.ContractFailure:
                    return StatusCode(500);
                case StaffCodeCorrectionOutcome.InvalidCode:
                    ModelState.AddModelError(nameof(form.NewStaffCode), "Mã nhân viên phải có từ 1 đến 32 ký tự sau khi loại bỏ khoảng trắng đầu/cuối.");
                    Response.StatusCode = 422;
                    break;
                case StaffCodeCorrectionOutcome.InvalidReason:
                    ModelState.AddModelError(nameof(form.Reason), "Vui lòng nhập lý do từ 10 đến 500 ký tự.");
                    Response.StatusCode = 422;
                    break;
                case StaffCodeCorrectionOutcome.Duplicate:
                    ModelState.AddModelError(nameof(form.NewStaffCode), "Mã nhân viên này đã được sử dụng.");
                    Response.StatusCode = 409;
                    break;
                case StaffCodeCorrectionOutcome.Stale:
                    ModelState.AddModelError("", "Mã nhân viên đã thay đổi. Vui lòng kiểm tra mã hiện tại trước khi gửi lại.");
                    Response.StatusCode = 409;
                    break;
                case StaffCodeCorrectionOutcome.NoChange:
                    ModelState.AddModelError(nameof(form.NewStaffCode), "Mã mới phải khác mã hiện tại.");
                    Response.StatusCode = 409;
                    break;
                case StaffCodeCorrectionOutcome.Terminal:
                    ModelState.AddModelError("", "Tài khoản đã vô hiệu hóa và chỉ được xem, không thể hiệu chỉnh.");
                    Response.StatusCode = 409;
                    break;
            }
            return await Render(id, form);
        }
        catch (Exception ex) when (SessionSecurity.Unavailable(ex))
        {
            return StatusCode(503);
        }
    }

    private async Task<IActionResult> Render(Guid id, StaffCodeCorrectionForm form)
    {
        var preview = await correction.PreviewAsync(
            ActorUserId, CookieStamp, id, HttpContext.RequestAborted);
        if (preview.Outcome == StaffCodeCorrectionOutcome.Forbidden) return StatusCode(403);
        if (preview.Outcome == StaffCodeCorrectionOutcome.NotFound) return NotFound();

        // Concurrency field refreshed after a conflict; it is a stale check,
        // not a source of permission or identity.
        form.ExpectedStaffCode = preview.CurrentCode;
        var page = new StaffCodeCorrectionPage
        {
            TargetUserId = id,
            FullName = preview.FullName ?? "",
            CurrentStaffCode = preview.CurrentCode ?? "",
            AccountStatus = preview.AccountStatus ?? "",
            IsReadOnly = preview.Outcome == StaffCodeCorrectionOutcome.Terminal,
            Form = form
        };
        return View(ViewPath, page);
    }
}
