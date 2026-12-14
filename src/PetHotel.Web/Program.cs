using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using PetHotel.Infrastructure;
using PetHotel.Web.Security.Hosting;

// Used by Docker HEALTHCHECK without adding curl or another executable/project.
if (args is ["--healthcheck"])
{
    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    try
    {
        using var response = await client.GetAsync("http://127.0.0.1:8080/health/ready");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch { return 1; }
}

// Human-only offline provisioning command; never exposes a listener or reuses the runtime login.
if (args is ["--provision-staging-admin"])
    return await StagingAdminProvisioner.Run();
if (args is ["--seed-staging-spa"])
    return await StagingSpaSeeder.Run();
if (args is ["--seed-staging-spa", "--reset-test-passwords"])
    return await StagingSpaSeeder.Run(resetTestPasswords: true);

var builder = WebApplication.CreateBuilder(args);
PublicStaging.Configure(builder);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddHostedService<PetHotel.Web.Services.Reviews.ReviewInvitationWorker>();
builder.Services.AddSingleton(builder.Configuration.GetSection("AI:Gemini").Get<PetHotel.Infrastructure.Integrations.Gemini.GeminiOptions>() ?? new());
builder.Services.AddHttpClient<PetHotel.Infrastructure.Integrations.Gemini.GeminiReplyGenerator>(client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
    client.Timeout = TimeSpan.FromSeconds(6);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<PetHotel.Infrastructure.Application.Assistant.IAssistantReplyGenerator>(sp =>
    sp.GetRequiredService<PetHotel.Infrastructure.Integrations.Gemini.GeminiReplyGenerator>());
builder.Services.AddScoped<PetHotel.Infrastructure.Persistence.Assistant.MyPetAssistant>();
var vnPay = builder.Environment.IsProduction()
    ? new PetHotel.Infrastructure.Integrations.VnPay.VnPayOptions()
    : builder.Configuration.GetSection("Payments:VnPay")
        .Get<PetHotel.Infrastructure.Integrations.VnPay.VnPayOptions>() ?? new();
builder.Services.AddSingleton(vnPay);
var allowVnPayCheckout = !builder.Environment.IsProduction() &&
    (builder.Configuration.GetValue<bool?>("Payments:VnPay:EnableCustomerSandboxCheckout") ??
     builder.Environment.IsDevelopment());
builder.Services.AddSingleton(new PetHotel.Infrastructure.Application.Payments.SandboxPaymentPolicy(
    builder.Environment.IsDevelopment() && vnPay.HasLocalReturnUrl, vnPay.HasLocalReturnUrl,
    AllowCustomerCheckout: allowVnPayCheckout,
    AllowLocalProviderQuery: allowVnPayCheckout && builder.Environment.IsDevelopment(),
    ProtectStagingBookingPayments: builder.Environment.IsStaging() || builder.Environment.IsDevelopment(),
    ApplyBookingOnlineReceipts: builder.Environment.IsDevelopment() || builder.Environment.IsStaging(),
    ApplyGroomingOnlineReceipts: builder.Environment.IsDevelopment() || builder.Environment.IsStaging()));
builder.Services.AddHttpClient<PetHotel.Infrastructure.Application.Payments.ISandboxGateway,
    PetHotel.Infrastructure.Integrations.VnPay.VnPaySandboxGateway>(client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<PetHotel.Infrastructure.Persistence.Payments.SqlVnPaySandboxPayments>();
builder.Services.AddScoped<PetHotel.Infrastructure.Application.Payments.IAdminFinanceReader, PetHotel.Infrastructure.Persistence.Payments.SqlAdminFinanceReader>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("SupportChatWrite", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new()
        { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("MyPetAssistant", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new()
        { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsStaging());
builder.Services.AddSingleton<PetHotel.Web.Security.Support.SupportAdmission>();
builder.Services.AddScoped<PetHotel.Web.Security.Support.SupportFormProtection>();
builder.Services.AddScoped<PetHotel.Web.Security.Support.AssistantHandoff>();
builder.Services.AddSingleton(_ =>
{
    var configured = builder.Configuration["Uploads:AvatarRoot"];
    var root = string.IsNullOrWhiteSpace(configured) && builder.Environment.IsDevelopment()
        ? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "uploads", "avatars") : configured;
    if (!string.IsNullOrWhiteSpace(root))
    {
        root = Path.GetFullPath(root);
        var publicRoot = Path.GetFullPath(builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"));
        var relative = Path.GetRelativePath(publicRoot, root);
        if (relative == "." || relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathFullyQualified(relative))
            throw new InvalidOperationException("Avatar storage must be outside wwwroot.");
        var applicationRelative = Path.GetRelativePath(builder.Environment.ContentRootPath, root);
        if (!builder.Environment.IsDevelopment() && (applicationRelative == "." || applicationRelative != ".." && !applicationRelative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathFullyQualified(applicationRelative)))
            throw new InvalidOperationException("Deployment avatar storage must be outside the application tree.");
    }
    return new PetHotel.Infrastructure.Integrations.Media.AvatarStorageOptions(root, builder.Environment.IsDevelopment());
});

PetHotel.Web.Security.Auth.SessionSecurity.Configure(builder);
var app = builder.Build();
if (app.Environment.IsStaging())
{
    await PublicStaging.VerifyDatabase(app);
    PublicStaging.LogRelease(app);
    PublicStaging.Use(app);
}
_ = app.Services.GetRequiredService<PetHotel.Infrastructure.Application.Auth.AuthFingerprint>();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

if (!app.Environment.IsStaging() && builder.Configuration.GetValue("Http:RedirectToHttps", true))
    app.UseHttpsRedirection();
app.UseRouting();

app.Use(async (context, next) =>
{
    if (string.Equals(context.Request.Path.Value, "/Account/Logout", StringComparison.OrdinalIgnoreCase) &&
        !HttpMethods.IsPost(context.Request.Method))
    {
        context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        context.Response.Headers.Allow = "POST";
        return;
    }
    var action = PetHotel.Web.Security.Auth.Admission.Action(context);
    if (HttpMethods.IsPost(context.Request.Method) && action is "Login" or "Register" or "ForgotPassword" or "ResetPassword" or "VerifyEmail" or "Logout")
    {
        if (context.Request.ContentLength > 16384) { context.Response.StatusCode = 413; return; }
        if (context.Request.ContentLength is null)
        {
            context.Request.EnableBuffering();
            var buffer = new byte[16385];
            if (await context.Request.Body.ReadAtLeastAsync(buffer, buffer.Length, false, context.RequestAborted) > 16384)
            { context.Response.StatusCode = 413; return; }
            context.Request.Body.Position = 0;
        }
        var admission = context.RequestServices.GetRequiredService<PetHotel.Web.Security.Auth.Admission>();
        int retry = admission.Admit("IP", PetHotel.Web.Security.Auth.Admission.Address(context));
        if (retry > 0)
        {
            context.Response.StatusCode = 429;
            context.Response.ContentType = "text/plain; charset=utf-8";
            context.Response.Headers.RetryAfter = retry.ToString(System.Globalization.CultureInfo.InvariantCulture);
            await context.Response.WriteAsync(PetHotel.Web.Security.Auth.Admission.Busy);
            return;
        }
    }
    try { await next(context); }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
    {
        if (!context.Response.HasStarted)
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
    }
    catch (Exception ex) when (!context.Response.HasStarted && PetHotel.Web.Security.Auth.SessionSecurity.Unavailable(ex))
    { context.Response.Clear(); context.Response.StatusCode = 503; }
});
app.UseAuthentication();
app.Use(PetHotel.Web.Security.Auth.SessionSecurity.OutageBoundary);
app.Use(PetHotel.Web.Security.Admin.AdminAccessBoundary.Invoke);
app.UseAuthorization();
app.UseRateLimiter();

app.MapStaticAssets();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


await app.RunAsync();
return 0;

public partial class Program { }
