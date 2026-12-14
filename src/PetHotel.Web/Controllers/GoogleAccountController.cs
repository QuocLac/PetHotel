using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Persistence.Auth;
using PetHotel.Web.Models.Account;
using PetHotel.Web.Security.Auth;

namespace PetHotel.Web.Controllers;

[AutoValidateAntiforgeryToken, Route("Account/Google"), RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class GoogleAccountController(SqlAccountAccess accounts, IAuthenticationSchemeProvider schemes,
    Admission admission, TimeProvider clock) : Controller
{
    private const string Denied = "Chưa thể đăng nhập với Google. Bạn có thể thử lại hoặc đăng nhập bằng email và mật khẩu.";
    private ILogger Diagnostics => HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
        .CreateLogger(GoogleAuthentication.DiagnosticCategory);
    private string Ip => Admission.Address(HttpContext);
    private Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    [HttpPost("Start")]
    public async Task<IActionResult> Start(string? returnUrl, bool link)
    {
        if (!Request.IsHttps || await schemes.GetSchemeAsync(GoogleAuthentication.Scheme) is null)
        {
            Diagnostics.LogWarning("Google OAuth failed: {Reason}", !Request.IsHttps ? "https_required" : "scheme_unconfigured");
            return RedirectToAction(nameof(Unavailable), new { returnUrl = Local(returnUrl) });
        }
        if (Limited()) return StatusCode(429);
        if (link && (!User.IsInRole("CUSTOMER") || UserId == Guid.Empty)) return Forbid();
        if (!link && User.Identity?.IsAuthenticated == true) return LocalRedirect(RoleLanding.For(User));
        await HttpContext.SignOutAsync(GoogleAuthentication.ExternalSession);
        var properties = new AuthenticationProperties { RedirectUri = "/Account/Google/Finish" };
        // AuthenticationProperties serialization turns null values into empty strings.
        // An ordinary sign-in must not contain a link-account marker.
        if (link) properties.Items["link"] = UserId.ToString("D");
        if (Local(returnUrl) is { } next) properties.Items["next"] = next;
        Diagnostics.LogInformation("Google OAuth: challenge_started");
        return Challenge(properties, GoogleAuthentication.Scheme);
    }

    [HttpGet("Finish")]
    public async Task<IActionResult> Finish(CancellationToken ct)
    {
        var proof = await ReadProof();
        if (proof is null)
        {
            Diagnostics.LogWarning("Google OAuth failed: external_session_missing_or_invalid");
            return RedirectToAction(nameof(Unavailable));
        }
        if (proof.LinkUser is Guid id)
        {
            if (!User.IsInRole("CUSTOMER") || id != UserId) return Forbid();
            return View("Link", new GoogleLinkPage(proof.Email));
        }
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect(RoleLanding.For(User));
        var session = await accounts.LoginGoogle(proof.Subject, Ip, ct, proof.Email);
        if (session is not null) return await SignIn(session, proof.Next);
        if (await accounts.GoogleSubjectExists(proof.Subject, proof.Email, ct))
        {
            Diagnostics.LogWarning("Google OAuth failed: account_exists_or_link_unavailable");
            await HttpContext.SignOutAsync(GoogleAuthentication.ExternalSession);
            TempData["GoogleSignInNotice"] = "Chưa thể đăng nhập với Google. Nếu đã có tài khoản MyPet, hãy đăng nhập bằng email và mật khẩu rồi liên kết Google trong hồ sơ.";
            return RedirectToAction("Login", "Account", new { returnUrl = proof.Next });
        }
        Diagnostics.LogInformation("Google OAuth: enrollment_required");
        return View("Enroll", await EnrollPage(proof, proof.Name, ct));
    }

    [HttpPost("Enroll")]
    public async Task<IActionResult> Enroll(string? fullName, bool privacy, string? privacyVersion, CancellationToken ct)
    {
        if (Limited()) return StatusCode(429);
        var proof = await ReadProof();
        if (proof is null || proof.LinkUser is not null || User.Identity?.IsAuthenticated == true)
            return RedirectToAction(nameof(Unavailable));
        var error = await accounts.RegisterGoogle(new(proof.Email, fullName ?? "", null, "", privacy,
            privacyVersion ?? "", false, null), proof.Subject, Ip, ct);
        var session = error is null ? await accounts.LoginGoogle(proof.Subject, Ip, ct, proof.Email) : null;
        if (session is not null) return await SignIn(session, proof.Next);
        ModelState.AddModelError("", error ?? Denied);
        Response.StatusCode = 422;
        return View("Enroll", await EnrollPage(proof, fullName ?? "", ct));
    }

    [Authorize(Roles = "CUSTOMER"), HttpGet("Connections")]
    public async Task<IActionResult> Connections(CancellationToken ct)
    {
        if (await schemes.GetSchemeAsync(GoogleAuthentication.Scheme) is null) return NotFound();
        var (linked, hasPassword) = await accounts.GoogleConnection(UserId, ct);
        return View(new GoogleConnectionPage(linked, hasPassword));
    }

    [Authorize(Roles = "CUSTOMER"), HttpPost("Link")]
    public async Task<IActionResult> Link(string? password, CancellationToken ct)
    {
        if (Limited()) return StatusCode(429);
        var proof = await ReadProof();
        if (proof?.LinkUser != UserId || UserId == Guid.Empty) return Forbid();
        using var capacity = admission.Cpu();
        if (!capacity.IsAcquired) return StatusCode(429);
        if (!await accounts.ChangeGoogleConnection(UserId, password ?? "", proof.Subject, proof.Email, Ip, ct))
        {
            Response.StatusCode = 422;
            ModelState.AddModelError("", "Kiểm tra lại mật khẩu và email của tài khoản MyPet.");
            return View("Link", new GoogleLinkPage(proof.Email));
        }
        await HttpContext.SignOutAsync(GoogleAuthentication.ExternalSession);
        return RedirectToAction(nameof(Connections));
    }

    [Authorize(Roles = "CUSTOMER"), HttpPost("Unlink")]
    public async Task<IActionResult> Unlink(string? password, CancellationToken ct)
    {
        if (Limited()) return StatusCode(429);
        using var capacity = admission.Cpu();
        if (!capacity.IsAcquired) return StatusCode(429);
        if (await accounts.ChangeGoogleConnection(UserId, password ?? "", null, null, Ip, ct))
        {
            await HttpContext.SignOutAsync(SessionSecurity.Scheme);
            return Redirect("/Account/Login");
        }
        Response.StatusCode = 422;
        ModelState.AddModelError("", "Nhập đúng mật khẩu MyPet để hủy liên kết.");
        return await Connections(ct);
    }

    [HttpGet("Unavailable")]
    public IActionResult Unavailable(string? returnUrl)
    {
        if (User.IsInRole("CUSTOMER"))
        {
            TempData["GoogleConnectionNotice"] = "Chưa thể liên kết Google. Bạn có thể thử lại trong cài đặt tài khoản.";
            return RedirectToAction(nameof(Connections));
        }
        TempData["GoogleSignInNotice"] = Denied;
        return RedirectToAction("Login", "Account", new { returnUrl = Local(returnUrl) });
    }

    private bool Limited() => admission.Admit("IP", Ip) > 0 ||
        (UserId != Guid.Empty && admission.Admit("Login", UserId.ToString("N")) > 0);
    private string? Local(string? url) => url?.StartsWith('/') == true && Url.IsLocalUrl(url) ? url : null;

    private async Task<ExternalProof?> ReadProof()
    {
        if (await schemes.GetSchemeAsync(GoogleAuthentication.ExternalSession) is null) return null;
        var ticket = await HttpContext.AuthenticateAsync(GoogleAuthentication.ExternalSession);
        var subject = ticket.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = ticket.Principal?.FindFirstValue(GoogleAuthentication.VerifiedEmail);
        if (!ticket.Succeeded)
        {
            Diagnostics.LogWarning("Google OAuth proof: {Reason}", ticket.None ? "external_cookie_missing" : "external_ticket_invalid");
            return null;
        }
        if (subject is null || email is null || Credentials.Email(email) is null)
        {
            Diagnostics.LogWarning("Google OAuth proof: identity_claims_invalid");
            return null;
        }
        var link = ticket.Properties?.Items.TryGetValue("link", out var owner) == true ? owner : null;
        Guid? linkUser = null;
        // Accept the empty marker issued by older ordinary sign-in challenges.
        // Any nonempty link marker must still identify a real user, and Finish/Link
        // enforce that it matches the currently authenticated customer.
        if (!string.IsNullOrEmpty(link))
        {
            if (!Guid.TryParse(link, out var id) || id == Guid.Empty)
            {
                Diagnostics.LogWarning("Google OAuth proof: link_marker_invalid");
                return null;
            }
            linkUser = id;
        }
        Diagnostics.LogInformation("Google OAuth: external_proof_valid");
        return new(subject, email, ticket.Principal?.FindFirstValue(ClaimTypes.Name) ?? "",
            Local(ticket.Properties?.Items.TryGetValue("next", out var next) == true ? next : null), linkUser);
    }

    private async Task<IActionResult> SignIn(SessionUser session, string? next)
    {
        await HttpContext.SignOutAsync(GoogleAuthentication.ExternalSession);
        await SessionSecurity.Issue(HttpContext, session, false, clock.GetUtcNow());
        Diagnostics.LogInformation("Google OAuth: signed_in");
        return LocalRedirect(Local(next) ?? RoleLanding.For("CUSTOMER"));
    }

    private async Task<GoogleEnrollPage> EnrollPage(ExternalProof proof, string name, CancellationToken ct)
    {
        var privacy = (await accounts.Policies(ct)).SingleOrDefault(x => x.Code == "PRIVACY_POLICY")
            ?? throw new AuthUnavailableException();
        return new(proof.Email, name, privacy.Version, privacy.Body);
    }

    private sealed record ExternalProof(string Subject, string Email, string Name, string? Next, Guid? LinkUser);
}
