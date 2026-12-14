using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PetHotel.Infrastructure.Application.Assistant;
using PetHotel.Infrastructure.Persistence.Assistant;
using PetHotel.Web.Navigation;
using PetHotel.Web.Security.Support;

namespace PetHotel.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssistantController(MyPetAssistant assistant, AssistantHandoff handoff) : Controller
{
    [HttpGet("/Assistant")]
    public IActionResult Index() => Allowed ? View() : Forbid();

    [HttpPost("/Assistant/Ask"), ValidateAntiForgeryToken, EnableRateLimiting("MyPetAssistant"), RequestSizeLimit(49152)]
    public async Task<IActionResult> Ask(string? question, string? context, string? conversation, string? history, CancellationToken ct)
    {
        if (!Allowed) return Forbid();
        if (string.IsNullOrWhiteSpace(question) || question.Length > 500 || !ModelState.IsValid) return BadRequest();
        var page = AssistantScope.Page(context);
        var previous = AssistantScope.ConversationTopic(conversation);
        var topic = AssistantScope.Classify(question, page, previous);
        var decision = await assistant.AskDecision(new(question, page, topic, previous) { RecentTurns = ReadHistory(history) }, ct);
        var answers = decision.Answers;
        if (AssistantScope.ServiceFor(topic) is { } service) Response.Headers["X-MyPet-Chat-Service"] = service;
        if (decision.Escalation is { } escalation)
        {
            Response.Headers["X-MyPet-Human-Support"] = "1";
            Response.Headers["X-MyPet-Support-Category"] = escalation.Category;
            Response.Headers["X-MyPet-Support-Priority"] = escalation.Priority;
        }
        var transfer = handoff.Issue(User, question, string.Join("\n", answers.Select(x => x.Text)));
        if (transfer is not null) Response.Headers["X-MyPet-Assistant-Handoff"] = transfer;
        return Json(answers);
    }

    private bool Allowed => User.Identity?.IsAuthenticated != true || WorkspaceNavigation.Role(User) == "CUSTOMER";

    private static AssistantTurn[] ReadHistory(string? history)
    {
        if (history is not { Length: > 0 and <= 8192 }) return [];
        try
        {
            var turns = JsonSerializer.Deserialize<AssistantTurn?[]>(history, JsonSerializerOptions.Web) ?? [];
            return turns.OfType<AssistantTurn>().Where(turn =>
                    turn.Question is { Length: > 0 and <= AssistantRequest.TurnTextLimit } &&
                    turn.Answer is { Length: > 0 and <= AssistantRequest.TurnTextLimit })
                .TakeLast(AssistantRequest.HistoryLimit).ToArray();
        }
        catch (JsonException) { return []; }
    }
}
