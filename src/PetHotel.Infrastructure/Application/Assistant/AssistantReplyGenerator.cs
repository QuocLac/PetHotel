namespace PetHotel.Infrastructure.Application.Assistant;

public interface IAssistantReplyGenerator
{
    Task<GeneratedAssistantReply?> Generate(AssistantRequest request, IReadOnlyList<PublicAnswer> sources,
        CancellationToken ct);
}

public sealed record AssistantTurn(string Question, string Answer);
public sealed record AssistantRequest(string Question, AssistantPage Page, AssistantTopic Topic, AssistantTopic Previous)
{
    public IReadOnlyList<AssistantTurn> RecentTurns { get; init; } = [];
    public const int HistoryLimit = 3;
    public const int TurnTextLimit = 500;
}
public sealed record GeneratedAssistantReply(string Text, int Source)
{
    public string Action { get; init; } = "ANSWER";
    public string Category { get; init; } = "GENERAL";
}
public sealed record AssistantDecision(PublicAnswer[] Answers, AssistantEscalation? Escalation = null);
public sealed record PublicAnswer(string Title, string Text, string Link);
