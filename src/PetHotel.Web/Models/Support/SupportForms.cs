using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PetHotel.Infrastructure.Application.Support;

namespace PetHotel.Web.Models.Support;

[AttributeUsage(AttributeTargets.Class)]
public sealed class SupportBodyLimitAttribute : Attribute, IAsyncAuthorizationFilter, IOrderedFilter
{
    public int Order => -2000;
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var request = context.HttpContext.Request;
        if (!HttpMethods.IsPost(request.Method)) return;
        if (request.ContentLength > 16384) { context.Result = new StatusCodeResult(413); return; }
        if (request.ContentLength is not null) return;
        request.EnableBuffering(16384, 16385); var buffer = new byte[4096]; long length = 0;
        try
        {
            int read;
            while ((read = await request.Body.ReadAsync(buffer, context.HttpContext.RequestAborted)) > 0)
                if ((length += read) > 16384) { context.Result = new StatusCodeResult(413); return; }
        }
        catch (BadHttpRequestException e) { context.Result = new StatusCodeResult(e.StatusCode); }
        catch (IOException) { context.Result = new StatusCodeResult(413); }
        catch (OperationCanceledException) { context.Result = new StatusCodeResult(499); }
        finally { request.Body.Position = 0; }
    }
}
public sealed class SupportFields
{
    public string Intent { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    public string PreferredChannel { get; set; } = "PHONE_CALL";
    public string TopicSummary { get; set; } = "";
    public bool PurposeAcknowledged { get; set; }
    public string StaffUserId { get; set; } = "";
    public string ReasonCode { get; set; } = "";
    public string StaffResolutionNote { get; set; } = "";
    public string? Error { get; set; }
    public bool CommitUnknown { get; set; }
    public SupportSubmission Submission() => new(ContactName, ContactPhone, ContactEmail, PreferredChannel, TopicSummary, PurposeAcknowledged);
    public static async Task<SupportFields?> Read(HttpRequest request, params string[] allowed)
    {
        if (!request.HasFormContentType || request.ContentType?.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) != true) return null;
        var form = await request.ReadFormAsync(request.HttpContext.RequestAborted);
        var names = allowed.Concat(["Intent", "__RequestVerificationToken"]).ToHashSet(StringComparer.Ordinal);
        if (form.Files.Count != 0 || form.Any(x => !names.Contains(x.Key) || x.Value.Count != 1)) return null;
        if (!form.TryGetValue("Intent", out var intent) || string.IsNullOrEmpty(intent)) return null;
        string Value(string name) => form[name].ToString();
        if (form.ContainsKey("PurposeAcknowledged") && Value("PurposeAcknowledged") != "true") return null;
        return new() { Intent = intent.ToString(), ContactName = Value("ContactName"), ContactPhone = Value("ContactPhone"),
            ContactEmail = Value("ContactEmail"), PreferredChannel = Value("PreferredChannel"), TopicSummary = Value("TopicSummary"),
            PurposeAcknowledged = Value("PurposeAcknowledged") == "true", StaffUserId = Value("StaffUserId"), ReasonCode = Value("ReasonCode"), StaffResolutionNote = Value("StaffResolutionNote") };
    }
}
