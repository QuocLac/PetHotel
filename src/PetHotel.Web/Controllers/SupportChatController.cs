using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Persistence.Support;
using PetHotel.Web.Models.Support;
using PetHotel.Web.Security.Support;

namespace PetHotel.Web.Controllers;

[Authorize(Roles = "CUSTOMER,STAFF,ADMIN"), Route("SupportChat"), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None), RequestSizeLimit(2359296)]
[RequestFormLimits(ValueCountLimit = 6, ValueLengthLimit = 8192, MultipartBodyLengthLimit = 2359296)]
public sealed class SupportChatController(ISupportService support, SupportFormProtection protection, AuthFingerprint fingerprint,
    SqlSupportChat chat, AssistantHandoff handoff, IServiceScopeFactory scopes) : SupportMvcController(support, protection, fingerprint)
{
    private static readonly SemaphoreSlim Streams = new(32, 32);
    private static readonly object PresenceGate = new();
    private static readonly Dictionary<(Guid Ticket,Guid User),(DateTimeOffset Seen,DateTimeOffset Typing)> Presence = new();
    private static SupportChatPage Observe(SupportActor actor,Guid ticket,SupportChatPage page,bool? typing=null)
    {
        if(actor.UserId is not Guid user || actor.Role is not ("CUSTOMER" or "STAFF")) return page;
        lock(PresenceGate)
        {
            var now=DateTimeOffset.UtcNow;
            foreach(var key in Presence.Where(x=>now-x.Value.Seen>TimeSpan.FromSeconds(30)).Select(x=>x.Key).ToArray())Presence.Remove(key);
            if(Presence.Count>=2048 && !Presence.ContainsKey((ticket,user))) return page;
            var previous=Presence.GetValueOrDefault((ticket,user));
            if(!page.CanSend){Presence.Remove((ticket,user));return page;}
            Presence[(ticket,user)]=(now,typing==true?now.AddSeconds(6):typing==false?DateTimeOffset.MinValue:previous.Typing);
            if(page.PeerUserId is Guid peer && Presence.TryGetValue((ticket,peer),out var state))
                return page with {PeerActive=now-state.Seen<=TimeSpan.FromSeconds(12),PeerTyping=state.Typing>now};
            return page;
        }
    }

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Read(Guid id, long? after, long? before) => Safe(async () =>
    {
        if (!ModelState.IsValid || !Query("after", "before")) return BadRequest();
        var actor=Actor();
        var result = await chat.Read(actor, id, after, before, Ct);
        return result.Success && result.Value is not null ? Json(Observe(actor,id,result.Value)) : StatusCode(result.Status);
    });

    [HttpPost("{id:guid}/Send"), EnableRateLimiting("SupportChatWrite")]
    public Task<IActionResult> Send(Guid id, Guid clientId, string? body, IFormFile? photo) => Safe(async () =>
    {
        if (!ModelState.IsValid || !Query()) return BadRequest();
        if (photo is not null && (photo.Length is <= 0 or > 2 * 1024 * 1024)) return StatusCode(422);
        await using var stream = photo?.OpenReadStream();
        var result = await chat.Send(Actor(), id, clientId, body, false, Ct, photo is null ? null : new PetPhotoUpload(stream!, photo.FileName, photo.ContentType));
        return result.Success ? StatusCode(result.Status, new { id = result.Value }) : StatusCode(result.Status);
    });

    [HttpPost("{id:guid}/Typing"), EnableRateLimiting("SupportChatWrite")]
    public Task<IActionResult> Typing(Guid id,bool typing) => Safe(async () =>
    {
        if(!ModelState.IsValid || !Query()) return BadRequest();
        var actor=Actor();
        var result=await chat.Read(actor,id,long.MaxValue,null,Ct);
        if(!result.Success || result.Value is null) return StatusCode(result.Status);
        if(!result.Value.CanSend) return StatusCode(409);
        Observe(actor,id,result.Value,typing);return NoContent();
    });

    [HttpPost("{id:guid}/Read"), EnableRateLimiting("SupportChatWrite")]
    public Task<IActionResult> MarkRead(Guid id, long messageId) => Safe(async () =>
    {
        if (!ModelState.IsValid || !Query()) return BadRequest();
        var result = await chat.MarkRead(Actor(), id, messageId, Ct);
        return result.Success ? Json(new { id = result.Value }) : StatusCode(result.Status);
    });

    [HttpPost("{id:guid}/ShareAssistant"), EnableRateLimiting("SupportChatWrite")]
    public Task<IActionResult> ShareAssistant(Guid id, string? token, bool consent) => Safe(async () =>
    {
        if (!ModelState.IsValid || !Query() || !consent) return BadRequest();
        var actor = Actor();
        var turn = handoff.Read(actor, token);
        if (turn is null) return StatusCode(409);
        var result = await chat.Send(actor, id, turn.Id, turn.Body, true, Ct);
        return result.Success ? StatusCode(result.Status, new { id = result.Value }) : StatusCode(result.Status);
    });

    [HttpGet("{id:guid}/Photo/{messageId:long}")]
    public Task<IActionResult> Photo(Guid id, long messageId, bool thumb = true) => Safe(async () =>
    {
        if (!ModelState.IsValid || !Query("thumb")) return BadRequest();
        var bytes = await chat.Photo(Actor(), id, messageId, thumb, Ct);
        if (bytes is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(bytes, "image/jpeg");
    });

    [HttpGet("{id:guid}/Events")]
    public async Task Events(Guid id, long after = 0)
    {
        if (!ModelState.IsValid || !Query("after") || after < 0) { Response.StatusCode = 400; return; }
        if (!await Streams.WaitAsync(0, Ct)) { Response.StatusCode = 429; return; }
        try
        {
            var actor = Actor();
            // Short connections re-enter authentication; every frame rechecks current DB access.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(45));
            var token = deadline.Token;
            var first = true;
            while (!token.IsCancellationRequested)
            {
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<SqlSupportChat>();
                var result = await service.Read(actor, id, after, null, token);
                if (!result.Success || result.Value is null)
                {
                    if (first) { Response.StatusCode = result.Status; return; }
                    await Response.WriteAsync("event: revoked\ndata: {}\n\n", token);
                    await Response.Body.FlushAsync(token);
                    return;
                }
                if (first)
                {
                    Response.ContentType = "text/event-stream";
                    Response.Headers.CacheControl = "no-store";
                    Response.Headers["X-Accel-Buffering"] = "no";
                    HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
                    first = false;
                }
                var data = JsonSerializer.Serialize(Observe(actor,id,result.Value), JsonSerializerOptions.Web);
                await Response.WriteAsync("event: snapshot\ndata: " + data + "\n\n", token);
                await Response.Body.FlushAsync(token);
                if (result.Value.Messages.Count > 0) after = result.Value.Messages[^1].Id;
                await Task.Delay(TimeSpan.FromSeconds(3), token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (PetHotel.Web.Security.Auth.SessionSecurity.Unavailable(e) || e is IOException or TimeoutException)
        { if (!Response.HasStarted) Response.StatusCode = 503; }
        finally { Streams.Release(); }
    }
}
