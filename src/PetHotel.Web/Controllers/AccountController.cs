using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Web.Models.Account;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Controllers;

[AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestFormLimits(ValueCountLimit = 20, KeyLengthLimit = 128, ValueLengthLimit = 4096)]
[RequestSizeLimit(16384)]
public sealed class AccountController(IAccountAccess accounts, Admission admission, TimeProvider clock, ILogger<AccountController> logger, PetHotel.Infrastructure.Persistence.Auth.SqlAccountAccess sqlAccounts) : Controller
{
    private string Ip => Admission.Address(HttpContext);
    private CancellationToken Ct => HttpContext.RequestAborted;
    private async Task<IActionResult> Process(string op, EmailForm form, Func<Task<IActionResult>> work)
    {
        if (!ModelState.IsValid) return View(form);
        var email = Credentials.Email(form.Email)!;
        var retry = admission.Admit(op, email);
        if (retry != 0) return Limited(retry);
        using var lease = admission.Cpu();
        if (!lease.IsAcquired) return Limited(1);
        try { return await work(); }
        catch (Exception ex) when (SessionSecurity.Unavailable(ex)) { return StatusCode(503); }
    }
    private IActionResult Limited(int retry)
    {
        Response.Headers.RetryAfter = retry.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new ContentResult { StatusCode = 429, ContentType = "text/plain; charset=utf-8", Content = Admission.Busy };
    }
    [HttpGet] public IActionResult Login(string? returnUrl) => User.Identity?.IsAuthenticated == true
        ? LocalRedirect(RoleLanding.For(User)) : View(new LoginForm { ReturnUrl = returnUrl });
    [HttpPost]
    public Task<IActionResult> Login(LoginForm form) => Process("Login", form, async () =>
    {
        var result = await accounts.LoginWithStatus(form.Email, form.Password, Ip, Ct);
        if (result.EmailVerificationRequired)
        {
            TempData["VerificationEmail"] = form.Email.Trim();
            TempData["VerificationNotice"] = "Xác thực email để tiếp tục đăng nhập.";
            return RedirectToAction(nameof(VerifyEmail));
        }
        var user = result.User;
        if (user is null) { ModelState.AddModelError("", "Email hoặc mật khẩu không chính xác."); return View(form); }
        await SessionSecurity.Issue(HttpContext, user, form.RememberSession, clock.GetUtcNow());
        return LocalRedirect(form.ReturnUrl?.StartsWith('/') == true && Url.IsLocalUrl(form.ReturnUrl) ? form.ReturnUrl! : RoleLanding.For(user.Role));
    });
    private async Task<RegisterForm> DisplayPolicies(RegisterForm form)
    {
        var policies = await accounts.Policies(Ct);
        var privacy = policies.SingleOrDefault(p => p.Code == "PRIVACY_POLICY") ?? throw new PetHotel.Infrastructure.Persistence.Auth.AuthUnavailableException();
        var marketing = policies.SingleOrDefault(p => p.Code == "MARKETING_CONSENT_TERMS") ?? throw new PetHotel.Infrastructure.Persistence.Auth.AuthUnavailableException();
        ViewData["Privacy"] = privacy.Body; ViewData["Marketing"] = marketing.Body;
        form.PrivacyPolicyVersion = privacy.Version; form.MarketingPolicyVersion = marketing.Version;
        // Render the current versions while retaining errors from an invalid submission.
        ModelState.SetModelValue(nameof(form.PrivacyPolicyVersion), privacy.Version, privacy.Version);
        ModelState.SetModelValue(nameof(form.MarketingPolicyVersion), marketing.Version, marketing.Version);
        return form;
    }
    [HttpGet] public async Task<IActionResult> Register() => User.Identity?.IsAuthenticated == true
        ? LocalRedirect(RoleLanding.For(User)) : View(await DisplayPolicies(new()));
    [HttpPost]
    public async Task<IActionResult> Register(RegisterForm form)
    {
        var result = await Process("Register", form, async () =>
        {
            var error = await accounts.Register(new(form.Email, form.FullName, form.PhoneNumber, form.Password, form.AcceptPrivacyPolicy,
                form.PrivacyPolicyVersion, form.AcceptMarketing, form.MarketingPolicyVersion), Ip, Ct);
            if (error is null)
            {
                var verification = HttpContext.RequestServices.GetRequiredService<EmailVerificationPolicy>();
                var queue = HttpContext.RequestServices.GetService<IAuthEmailQueue>();
                if (!verification.Required && queue?.Enabled != true) return RedirectToAction(nameof(Login));
                TempData["VerificationEmail"] = form.Email.Trim();
                TempData["VerificationNotice"] = "Tài khoản của bạn đã được tạo. Hãy mở email MyPet để xác thực trước khi đăng nhập.";
                return RedirectToAction(nameof(VerifyEmail));
            }
            ModelState.AddModelError("", error); return View(form);
        });
        if (result is ViewResult)
        {
            form.AcceptPrivacyPolicy = false; form.AcceptMarketing = false;
            ModelState.SetModelValue(nameof(form.AcceptPrivacyPolicy), false, "false");
            ModelState.SetModelValue(nameof(form.AcceptMarketing), false, "false");
            await DisplayPolicies(form);
        }
        return result;
    }
    [HttpGet] public IActionResult VerifyEmail()
        => View(new EmailForm { Email = TempData["VerificationEmail"] as string ?? "" });

    [HttpPost]
    public Task<IActionResult> VerifyEmail(EmailForm form) => Process("VerifyEmail", form, async () =>
    {
        await accounts.RequestEmailConfirmation(form.Email, Ct);
        // Identical response for unknown, confirmed, inactive, and recently requested addresses.
        TempData["VerificationNotice"] = "Nếu email này cần xác thực, MyPet sẽ gửi liên kết mới. Hãy kiểm tra hộp thư và mục thư rác.";
        TempData["VerificationEmail"] = form.Email.Trim();
        return RedirectToAction(nameof(VerifyEmail));
    });

    [HttpGet] public IActionResult ForgotPassword() => View(new EmailForm());
    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        ViewData["CorrelationId"] = HttpContext.TraceIdentifier;
        return View();
    }
    [HttpPost]
    public Task<IActionResult> ForgotPassword(EmailForm form) => Process("ForgotPassword", form, async () =>
    {
        await accounts.Forgot(form.Email, Ip, Ct); return View("ForgotReceived");
    });
    [HttpGet] public IActionResult ResetPassword()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return View(new ResetForm());
    }

    [HttpGet("/Account/ConfirmEmail")]
    public IActionResult ConfirmEmail(Guid id)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return View(new EmailConfirmationPage(id, null));
    }

    [HttpPost("/Account/ConfirmEmail")]
    public async Task<IActionResult> ConfirmAddress(Guid id, string? token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (admission.Admit("IP", Ip) > 0) return Limited(60);
        var verified = ModelState.IsValid && token is not null && await sqlAccounts.ConfirmEmail(id, token, Ip, Ct);
        return View("ConfirmEmail", new EmailConfirmationPage(id, verified
            ? "Email đã được xác thực. Bạn có thể đăng nhập MyPet ngay."
            : "Liên kết đã hết hạn hoặc không còn hiệu lực.", verified));
    }

    [Authorize(Roles = "CUSTOMER"), HttpPost("/Account/ResendConfirmation")]
    public async Task<IActionResult> ResendConfirmation()
    {
        if (admission.Admit("IP", Ip) > 0) return Limited(60);
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            await sqlAccounts.RequestEmailConfirmation(id, Ct);
        return View("ConfirmEmail", new EmailConfirmationPage(Guid.Empty,
            "MyPet đã tiếp nhận yêu cầu. Hãy kiểm tra hộp thư và mục thư rác để tìm liên kết xác thực."));
    }
    [HttpPost]
    public Task<IActionResult> ResetPassword(ResetForm form)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return Process("ResetPassword", form, async () =>
        {
            if (await accounts.Reset(form.Email, form.Token, form.Password, Ip, Ct)) return RedirectToAction(nameof(Login));
            ModelState.AddModelError("", "Yêu cầu đặt lại mật khẩu không hợp lệ hoặc đã hết hạn."); return View(form);
        });
    }
    [Authorize, HttpPost("/Account/Logout")]
    public async Task<IActionResult> Logout()
    {
        try { await accounts.Logout(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), Ip, Ct); }
        catch (Exception e) when (SessionSecurity.Unavailable(e)) { logger.LogWarning("AUTH_LOGOUT_AUDIT_SKIPPED_DB_OUTAGE"); }
        await HttpContext.SignOutAsync(SessionSecurity.Scheme); return RedirectToAction(nameof(Login));
    }
}
