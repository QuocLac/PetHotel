using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.OAuth;

namespace PetHotel.Web.Security.Auth;

public static class GoogleAuthentication
{
    public const string Scheme = "Google";
    public const string ExternalSession = "PetHotel.Google.External";
    public const string VerifiedEmail = "google_verified_email";
    internal const string DiagnosticCategory = "MyPet.GoogleAuth";

    // Log fixed reason codes only. OAuth failures can contain authorization codes,
    // provider responses or personal data; never write their raw messages or URLs.
    internal static string FailureReason(Exception? failure)
    {
        for (var current = failure; current is not null; current = current.InnerException)
        {
            var message = current.Message;
            if (message.Contains("redirect_uri_mismatch", StringComparison.OrdinalIgnoreCase)) return "redirect_uri_mismatch";
            if (message.Contains("invalid_client", StringComparison.OrdinalIgnoreCase)) return "invalid_client";
            if (message.Contains("invalid_grant", StringComparison.OrdinalIgnoreCase)) return "invalid_grant";
            if (message.Contains("access_denied", StringComparison.OrdinalIgnoreCase)) return "access_denied";
            if (message.Contains("correlation", StringComparison.OrdinalIgnoreCase)) return "correlation_failed";
            if (message.Contains("state", StringComparison.OrdinalIgnoreCase)) return "state_invalid";
            if (message.Contains("Google email is not verified", StringComparison.Ordinal)) return "identity_claims_invalid";
            if (message.Contains("Unable to verify Google identity", StringComparison.Ordinal)) return "userinfo_failed";
            if (current is HttpRequestException) return "provider_http_failure";
            if (current is OperationCanceledException) return "provider_timeout_or_cancelled";
        }
        return "callback_failed";
    }

    public static void Configure(WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection("Authentication:Google");
        if (string.IsNullOrWhiteSpace(section["ClientId"]) || string.IsNullOrWhiteSpace(section["ClientSecret"])) return;

        builder.Services.AddAuthentication()
            .AddCookie(ExternalSession, cookie =>
            {
                cookie.Cookie.Name = ".PetHotel.Google.External";
                cookie.Cookie.Path = "/Account/Google";
                cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                cookie.Cookie.HttpOnly = true;
                cookie.ExpireTimeSpan = TimeSpan.FromMinutes(10);
                cookie.SlidingExpiration = false;
            })
            .AddOAuth(Scheme, options =>
            {
                options.SignInScheme = ExternalSession;
                options.ClientId = section["ClientId"]!;
                options.ClientSecret = section["ClientSecret"]!;
                options.CallbackPath = section["CallbackPath"] ?? "/signin-google";
                options.AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
                options.TokenEndpoint = "https://oauth2.googleapis.com/token";
                options.UserInformationEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";
                options.Scope.Add("openid");
                options.Scope.Add("email");
                options.Scope.Add("profile");
                options.UsePkce = true;
                options.SaveTokens = false;
                options.Events.OnCreatingTicket = CreateVerifiedTicket;
                options.Events.OnRemoteFailure = context =>
                {
                    var reason = FailureReason(context.Failure);
                    context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger(DiagnosticCategory).LogWarning("Google OAuth failed: {Reason}", reason);
                    context.HandleResponse();
                    context.Response.Redirect("/Account/Google/Unavailable");
                    return Task.CompletedTask;
                };
            });
    }

    private static async Task CreateVerifiedTicket(OAuthCreatingTicketContext context)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, context.Options.UserInformationEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        using var response = await context.Backchannel.SendAsync(request, context.HttpContext.RequestAborted);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("Unable to verify Google identity.");

        await using var stream = await response.Content.ReadAsStreamAsync(context.HttpContext.RequestAborted);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: context.HttpContext.RequestAborted);
        var user = document.RootElement;
        if (!user.TryGetProperty("sub", out var subject) || subject.GetString() is not { Length: > 0 and <= 255 } id ||
            !user.TryGetProperty("email_verified", out var verified) || verified.ValueKind != JsonValueKind.True ||
            !user.TryGetProperty("email", out var email) || email.GetString() is not { Length: > 0 and <= 254 } address)
            throw new InvalidOperationException("Google email is not verified.");

        context.Identity!.AddClaim(new(ClaimTypes.NameIdentifier, id));
        context.Identity.AddClaim(new(VerifiedEmail, address));
        if (user.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 and <= 150 } fullName)
            context.Identity.AddClaim(new(ClaimTypes.Name, fullName));
        context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger(DiagnosticCategory).LogInformation("Google OAuth: verified_identity");
    }
}
