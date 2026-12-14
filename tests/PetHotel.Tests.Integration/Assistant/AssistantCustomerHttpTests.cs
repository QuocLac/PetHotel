using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Assistant;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Assistant;

public sealed class AssistantCustomerHttpTests
{
    [Fact]
    public async Task MascotIsAvailableFromLoginAndAnswersUsingOnlyTheNamedStep()
    {
        await using var host = Host(new Generator(null));
        using var browser = host.Browser();
        using var login = await browser.Send(HttpMethod.Get, "/Account/Login");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var html = WebUtility.HtmlDecode(await login.Content.ReadAsStringAsync());
        Assert.Contains("aria-controls=\"mypet-assistant\"", html);
        Assert.Contains("popover=\"manual\"", html);
        Assert.Contains("data-assistant-context=\"account\"", html);
        Assert.Contains("Hỏi Mây", html);
        Assert.Contains("role=\"log\"", html);
        Assert.Contains("aria-label=\"Gửi tin nhắn\"", html);

        using var reply = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = "Tôi cần làm gì tiếp theo?",
            ["context"] = "payment-pending"
        });
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        using var document = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        Assert.Equal("Đang chờ xác nhận", document.RootElement[0].GetProperty("title").GetString());
    }

    [Fact]
    public async Task GreetingGetsAChatReplyWithoutCallingCatalogOrGemini()
    {
        var provider = new Generator(null);
        await using var host = Host(provider);
        using var browser = host.Browser();
        using var reply = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = "hello Mây",
            ["context"] = "general"
        });
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        using var document = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        Assert.StartsWith("Chào bạn! Mây đây.", document.RootElement[0].GetProperty("text").GetString());
        Assert.Null(provider.Request);
    }

    [Fact]
    public async Task FollowUpSendsRecentTurnsAndAnUnrecognizedTopicStillReachesGemini()
    {
        var provider = new Generator(new("Mình hiểu, bạn cho mình biết giờ muốn đưa bé đến nhé.", -1));
        await using var host = Host(provider);
        using var browser = host.Browser();
        using var reply = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = "Vậy khung buổi trưa thì sao?",
            ["history"] = """
                [{"question":"Lượt cũ","answer":"Đã trả lời"},
                 {"question":"Mây ơi","answer":"Mây đây"},
                 {"question":"Mình có một bé mèo","answer":"Bạn muốn gửi bé mấy giờ?"},
                 {"question":"Mình cần gửi bé nửa ngày","answer":"Bạn có thể chọn lưu trú."}]
                """
        });
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        var call = Assert.IsType<AssistantRequest>(provider.Request);
        Assert.Equal(AssistantTopic.OutsideScope, call.Topic);
        Assert.Equal(3, call.RecentTurns.Count);
        Assert.Equal("Mây ơi", call.RecentTurns[0].Question);
        Assert.Equal("Mình cần gửi bé nửa ngày", call.RecentTurns[^1].Question);
        using var document = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        Assert.Contains("giờ muốn đưa bé đến", document.RootElement[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task GeneratedAnswerUsesTheCustomersQuestionAndKeepsLinksOnMyPet()
    {
        const string question = "Tạo tài khoản á";
        const string generated = "Bạn mở mục Đăng ký rồi làm theo hướng dẫn trong email nhé.";
        var provider = new Generator(new(generated, 0));
        await using var host = Host(provider);
        using var browser = host.Browser();
        using var reply = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = question, ["context"] = "general"
        });
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal(question, provider.Request?.Question);
        Assert.Equal(AssistantTopic.Register, provider.Request?.Topic);
        using var document = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        Assert.Equal(generated, document.RootElement[0].GetProperty("text").GetString());
        Assert.Equal("/Account/Register", document.RootElement[0].GetProperty("link").GetString());
    }

    [Fact]
    public async Task PetProfileQuestionGetsUsefulGuidanceWhileGeminiIsUnavailable()
    {
        await using var host = Host(new Generator(null));
        using var browser = host.Browser();
        using var reply = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = "Thêm thú cưng như thế nào", ["context"] = "general"
        });
        using var document = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        Assert.Equal("/Customer/Pets/New", document.RootElement[0].GetProperty("link").GetString());
    }

    [Theory]
    [InlineData("Muốn nói chuyện với nhân viên")]
    [InlineData("Cho tôi gặp nhân viên")]
    public async Task HumanHandoffDoesNotCallGenerativeProvider(string question)
    {
        var provider = new Generator(null);
        await using var host = Host(provider);
        using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = question,
            ["context"] = "general"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("1", Assert.Single(response.Headers.GetValues("X-MyPet-Human-Support")));
        Assert.Null(provider.Request);
    }

    [Fact]
    public async Task SemanticHandoffOpensSupportWithoutAnExplicitHumanKeyword()
    {
        var provider = new Generator(new("Cần người xác nhận", -1) { Action = "HANDOFF", Category = "SPECIAL_CARE" });
        await using var host = Host(provider);
        using var browser = host.Browser();
        using var reply = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = "Bé cần uống thuốc lúc 8 giờ tối, bên mình nhận được không?",
            ["context"] = "general"
        });
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal("1", Assert.Single(reply.Headers.GetValues("X-MyPet-Human-Support")));
        Assert.Equal("SPECIAL_CARE", Assert.Single(reply.Headers.GetValues("X-MyPet-Support-Category")));
        Assert.NotNull(provider.Request);
    }

    [Fact]
    public async Task PaymentMismatchHandsOffEvenWhenGeminiIsUnavailable()
    {
        var provider = new Generator(null);
        await using var host = Host(provider);
        using var browser = host.Browser();
        using var reply = await browser.Send(HttpMethod.Post, "/Assistant/Ask", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Account/Login"),
            ["question"] = "Tôi đã thanh toán rồi nhưng đơn vẫn báo chưa thanh toán",
            ["context"] = "general"
        });
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal("1", Assert.Single(reply.Headers.GetValues("X-MyPet-Human-Support")));
        Assert.Equal("HIGH", Assert.Single(reply.Headers.GetValues("X-MyPet-Support-Priority")));
        Assert.Null(provider.Request);
    }

    private static AuthHost Host(Generator provider) => new(services =>
        services.Replace(ServiceDescriptor.Singleton<IAssistantReplyGenerator>(provider)));

    private sealed class Generator(GeneratedAssistantReply? reply) : IAssistantReplyGenerator
    {
        public AssistantRequest? Request { get; private set; }

        public Task<GeneratedAssistantReply?> Generate(AssistantRequest request, IReadOnlyList<PublicAnswer> sources,
            CancellationToken ct)
        {
            Request = request;
            return Task.FromResult(reply);
        }
    }
}
