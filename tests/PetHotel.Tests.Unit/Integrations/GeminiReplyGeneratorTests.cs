using System.Net;
using System.Text.Json;
using PetHotel.Infrastructure.Application.Assistant;
using PetHotel.Infrastructure.Integrations.Gemini;

namespace PetHotel.Tests.Unit.Integrations;

public sealed class GeminiReplyGeneratorTests
{
    [Fact]
    public async Task ProviderReceivesTheQuestionAndReturnsGeneratedTextWithAPublishedLinkIndex()
    {
        using var http = new HttpClient(new Stub(async request =>
        {
            Assert.Equal("/v1beta/models/gemini-fixture:generateContent", request.RequestUri?.AbsolutePath);
            Assert.Equal("test-only-key", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            Assert.Empty(request.RequestUri!.Query);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var content = body.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
            using var input = JsonDocument.Parse(content);
            Assert.Equal("SpaPrice", input.RootElement.GetProperty("topic").GetString());
            Assert.Equal("Tắm bé bao nhiêu? Email [thông tin liên hệ]", input.RootElement.GetProperty("question").GetString());
            Assert.Equal("SpaQuote", input.RootElement.GetProperty("page").GetString());
            Assert.Equal(0, input.RootElement.GetProperty("sources")[0].GetProperty("index").GetInt32());
            var previous = input.RootElement.GetProperty("history")[0];
            Assert.Equal("Tắm cho bé rồi đón sau được không?", previous.GetProperty("question").GetString());
            Assert.Equal("Bạn có thể liên hệ qua [thông tin liên hệ].", previous.GetProperty("answer").GetString());
            return Response("""{"candidates":[{"finishReason":"STOP","content":{"parts":[{"text":"{\"text\":\"Bạn xem giá theo cân nặng của bé nhé.\",\"source\":0}"}]}}]}""");
        })) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/") };
        var service = new GeminiReplyGenerator(http, new() { ApiKey = "test-only-key", Model = "gemini-fixture" });
        var reply = await service.Generate(new("Tắm bé bao nhiêu? Email qa@example.com", AssistantPage.SpaQuote,
            AssistantTopic.SpaPrice, AssistantTopic.Spa)
        {
            RecentTurns = [new("Tắm cho bé rồi đón sau được không?", "Bạn có thể liên hệ qua sample@example.com.")]
        }, [new("Tắm", "Xem báo giá khi đặt lịch.", "/Grooming")], default);
        Assert.Equal(new GeneratedAssistantReply("Bạn xem giá theo cân nặng của bé nhé.", 0), reply);
    }

    [Fact]
    public async Task QuotaExhaustionLetsTheApplicationUseItsFallback()
    {
        using var http = new HttpClient(new Stub(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests))))
            { BaseAddress = new Uri("https://generativelanguage.googleapis.com/") };
        var service = new GeminiReplyGenerator(http, new() { ApiKey = "test-only-key", Model = "gemini-fixture" });
        Assert.Null(await service.Generate(new("Đặt lưu trú", AssistantPage.StaySearch, AssistantTopic.Hotel,
            AssistantTopic.OutsideScope), [new("Lưu trú", "Xem phòng.", "/Stay/Search")], default));
    }

    [Theory]
    [InlineData("Tôi đã thanh toán rồi nhưng đơn vẫn báo chưa thanh toán", "PAYMENT")]
    [InlineData("Bé nhà tôi đang gửi ở khách sạn và bị thương", "PET_HEALTH")]
    [InlineData("Tôi muốn hoàn tiền", "PAYMENT")]
    [InlineData("Tôi hỏi mãi mà không giải quyết được", "COMPLAINT")]
    public void CriticalCasesHaveDeterministicFallback(string question, string category)
    {
        var request = new AssistantRequest(question, AssistantPage.General,
            AssistantScope.Classify(question), AssistantTopic.OutsideScope);
        Assert.Equal(category, AssistantEscalation.Required(request)?.Category);
    }

    [Theory]
    [InlineData("Chính sách hoàn tiền như thế nào?")]
    [InlineData("Giá tắm bé bao nhiêu?")]
    [InlineData("Tôi cần chuẩn bị gì khi gửi bé?")]
    public void OrdinaryQuestionsDoNotForceHandoff(string question)
    {
        var request = new AssistantRequest(question, AssistantPage.General,
            AssistantScope.Classify(question), AssistantTopic.OutsideScope);
        Assert.Null(AssistantEscalation.Required(request));
    }

    [Fact]
    public void ModelCannotInventEscalationCategory()
    {
        Assert.Null(AssistantEscalation.FromModel(new("test", -1) { Action = "HANDOFF", Category = "ADMIN_OVERRIDE" }));
        Assert.Null(AssistantEscalation.FromModel(new("test", -1) { Action = "ANSWER", Category = "PAYMENT" }));
        Assert.Equal("HIGH", AssistantEscalation.FromModel(new("test", -1) { Action = "HANDOFF", Category = "PAYMENT" })?.Priority);
    }

    [Fact]
    public async Task StructuredHandoffIsReadAndUnknownActionIsRejected()
    {
        var action = "HANDOFF";
        using var http = new HttpClient(new Stub(_ =>
        {
            var output = JsonSerializer.Serialize(new { text = "Cần hỗ trợ", source = -1, action, category = "SPECIAL_CARE" });
            var body = JsonSerializer.Serialize(new { candidates = new[] { new { finishReason = "STOP",
                content = new { parts = new[] { new { text = output } } } } } });
            return Task.FromResult(Response(body));
        })) { BaseAddress = new Uri("https://generativelanguage.googleapis.com/") };
        var service = new GeminiReplyGenerator(http, new() { ApiKey = "test-only-key", Model = "gemini-fixture" });
        var request = new AssistantRequest("Bé cần chăm sóc riêng", AssistantPage.General, AssistantTopic.OutsideScope, AssistantTopic.OutsideScope);
        var sources = new[] { new PublicAnswer("Hỗ trợ", "Liên hệ MyPet", "/Contact") };
        var reply = await service.Generate(request, sources, default);
        Assert.Equal("SPECIAL_CARE", AssistantEscalation.FromModel(Assert.IsType<GeneratedAssistantReply>(reply))?.Category);
        action = "REFUND";
        Assert.Null(await service.Generate(request, sources, default));
    }

    private static HttpResponseMessage Response(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
    private sealed class Stub(Func<HttpRequestMessage, Task<HttpResponseMessage>> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => response(request);
    }
}
