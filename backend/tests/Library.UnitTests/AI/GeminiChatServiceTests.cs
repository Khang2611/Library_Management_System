using System.Net;
using System.Text;
using FluentAssertions;
using Library.Modules.AI.Features.Chat;
using Library.Modules.AI.Services;
using Library.Modules.Core.Policy.Contracts;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Library.UnitTests.AI;

public class GeminiChatServiceTests
{
    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _responses;

        public List<string> CapturedBodies { get; } = [];
        public List<HttpRequestMessage> CapturedRequests { get; } = [];

        public StubHttpMessageHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses)
        {
            _responses = new Queue<Func<HttpRequestMessage, HttpResponseMessage>>(responses);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CapturedRequests.Add(request);
            if (request.Content != null)
            {
                CapturedBodies.Add(await request.Content.ReadAsStringAsync(cancellationToken));
            }
            var factory = _responses.Dequeue();
            return factory(request);
        }
    }

    private static IConfiguration BuildConfig(string? apiKey = "test-gemini-key", string? model = "gemini-2.5-flash") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Gemini:ApiKey"] = apiKey,
            ["Gemini:Model"] = model
        }).Build();

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task GenerateReply_Should_Throw_When_ApiKey_Is_Missing()
    {
        var prevEnv = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        try
        {
            Environment.SetEnvironmentVariable("GEMINI_API_KEY", null);
            var http = new HttpClient(new StubHttpMessageHandler());
            var tools = new LibraryAssistantTools(Substitute.For<ISender>());
            var svc = new GeminiChatService(http, BuildConfig(apiKey: ""), tools, NullLogger<GeminiChatService>.Instance);

            var act = () => svc.GenerateReplyAsync("sys", "hi", [], null, CancellationToken.None);

            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*GEMINI_API_KEY*");
        }
        finally
        {
            Environment.SetEnvironmentVariable("GEMINI_API_KEY", prevEnv);
        }
    }

    [Fact]
    public async Task GenerateReply_Should_Return_Direct_Text_And_Map_Assistant_Role()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse("""
        {
          "candidates": [{
            "content": {
              "parts": [{ "text": "Chào bạn, mình có thể giúp gì?" }]
            }
          }]
        }
        """));

        var http = new HttpClient(stub);
        var tools = new LibraryAssistantTools(Substitute.For<ISender>());
        var svc = new GeminiChatService(http, BuildConfig(), tools, NullLogger<GeminiChatService>.Instance);

        var history = new List<ChatMessageDto>
        {
            new("user", "Xin chào"),
            new("assistant", "Chào bạn!")
        };

        var res = await svc.GenerateReplyAsync("system prompt", "Tôi muốn tìm sách", history, accountId: null, CancellationToken.None);

        res.Reply.Should().Be("Chào bạn, mình có thể giúp gì?");
        res.ToolsUsed.Should().BeEmpty();
        stub.CapturedRequests.Should().ContainSingle();
        stub.CapturedRequests[0].Headers.GetValues("x-goog-api-key").Should().Contain("test-gemini-key");
        stub.CapturedBodies[0].Should().Contain("\"role\":\"model\"");
    }

    [Fact]
    public async Task GenerateReply_Should_Execute_FunctionCall_And_Send_FunctionResponse_In_Second_Round()
    {
        var sender = Substitute.For<ISender>();
        sender.Send(Arg.Any<GetLibraryPolicyQuery>(), Arg.Any<CancellationToken>())
            .Returns(new LibraryPolicyDto(
                1, 1, new DateOnly(2026, 1, 1),
                MaxActiveLoans: 5, MaxRenewals: 3, RenewalExtensionDays: 7,
                StandardLoanDays: 14, MaxActiveReservations: 3,
                ReservationHoldHours: 48, ReservationHandoverHoldHours: 48,
                FineDailyRate: 5000m, FineCapMultiplier: 1.5m,
                FinePaymentDueDays: 7, FineGraceDays: 2, DueSoonRemindDays: 3));

        var stub = new StubHttpMessageHandler(
            // Round 1: Gemini requests functionCall get_library_policy
            _ => JsonResponse("""
            {
              "candidates": [{
                "content": {
                  "parts": [{
                    "functionCall": { "name": "get_library_policy", "args": {} }
                  }]
                }
              }]
            }
            """),
            // Round 2: Gemini responds with final text
            _ => JsonResponse("""
            {
              "candidates": [{
                "content": {
                  "parts": [{ "text": "Bạn được mượn tối đa 5 cuốn trong 14 ngày." }]
                }
              }]
            }
            """)
        );

        var http = new HttpClient(stub);
        var tools = new LibraryAssistantTools(sender);
        var svc = new GeminiChatService(http, BuildConfig(), tools, NullLogger<GeminiChatService>.Instance);

        var res = await svc.GenerateReplyAsync("sys", "Được mượn tối đa mấy cuốn?", [], accountId: 10, CancellationToken.None);

        res.Reply.Should().Be("Bạn được mượn tối đa 5 cuốn trong 14 ngày.");
        res.ToolsUsed.Should().ContainSingle("get_library_policy");
        stub.CapturedBodies.Should().HaveCount(2);
        stub.CapturedBodies[1].Should().Contain("functionResponse");
        stub.CapturedBodies[1].Should().Contain("get_library_policy");
    }

    [Fact]
    public async Task GenerateReply_Should_Throw_When_Gemini_Returns_Error_Status()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse("""{"error":"quota"}""", HttpStatusCode.TooManyRequests));
        var http = new HttpClient(stub);
        var tools = new LibraryAssistantTools(Substitute.For<ISender>());
        var svc = new GeminiChatService(http, BuildConfig(), tools, NullLogger<GeminiChatService>.Instance);

        var act = () => svc.GenerateReplyAsync("sys", "hi", [], null, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Dịch vụ AI tạm thời không phản hồi*");
    }

    [Fact]
    public async Task GenerateReply_Should_Return_Fallback_When_Candidates_Are_Empty()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse("""{"candidates":[]}"""));
        var http = new HttpClient(stub);
        var tools = new LibraryAssistantTools(Substitute.For<ISender>());
        var svc = new GeminiChatService(http, BuildConfig(), tools, NullLogger<GeminiChatService>.Instance);

        var res = await svc.GenerateReplyAsync("sys", "hi", [], null, CancellationToken.None);

        res.Reply.Should().Contain("chưa thể tạo câu trả lời");
    }
}

