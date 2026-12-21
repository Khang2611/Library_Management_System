using FluentAssertions;
using Library.Modules.AI.Features.Chat;
using Library.Modules.AI.Services;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Library.UnitTests.AI;

public class ChatHandlerTests
{
    private readonly IGeminiChatService _gemini = Substitute.For<IGeminiChatService>();
    private readonly ChatValidator _validator = new();

    [Fact]
    public async Task Handle_Should_Fail_Validation_And_Not_Call_Gemini()
    {
        var handler = new ChatHandler(_gemini, _validator);
        var cmd = new ChatCommand("   ", null, AccountId: 1);

        var res = await handler.Handle(cmd, CancellationToken.None);

        res.Success.Should().BeFalse();
        res.Error.Should().Contain("không được để trống");
        await _gemini.DidNotReceiveWithAnyArgs()
            .GenerateReplyAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_Should_Trim_Message_Filter_Empty_History_And_Keep_Last_8()
    {
        var history = Enumerable.Range(1, 10)
            .Select(i => new ChatMessageDto("user", $"Msg {i}"))
            .ToList();
        history.Insert(0, new ChatMessageDto("user", "   ")); // empty message should be filtered out

        IReadOnlyList<ChatMessageDto>? capturedHistory = null;
        string? capturedPrompt = null;

        _gemini.GenerateReplyAsync(
                Arg.Any<string>(),
                "Tìm sách Clean Code",
                Arg.Do<IReadOnlyList<ChatMessageDto>>(h => capturedHistory = h),
                42,
                Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                capturedPrompt = ci.ArgAt<string>(0);
                return new ChatResponse("Thư viện có 2 bản Clean Code.", ["search_books"]);
            });

        var handler = new ChatHandler(_gemini, _validator);
        var res = await handler.Handle(new ChatCommand("  Tìm sách Clean Code  ", history, AccountId: 42), CancellationToken.None);

        res.Success.Should().BeTrue();
        res.Data!.Reply.Should().Contain("Clean Code");
        res.Data.ToolsUsed.Should().ContainSingle("search_books");

        capturedHistory.Should().NotBeNull();
        capturedHistory!.Should().HaveCount(8);
        capturedHistory[0].Text.Should().Be("Msg 3");
        capturedHistory[^1].Text.Should().Be("Msg 10");

        capturedPrompt.Should().Contain("ĐÃ ĐĂNG NHẬP");
        capturedPrompt.Should().Contain("get_my_loans");
    }

    [Fact]
    public async Task Handle_Should_Use_Guest_Prompt_When_AccountId_Is_Null()
    {
        string? capturedPrompt = null;
        _gemini.GenerateReplyAsync(
                Arg.Do<string>(p => capturedPrompt = p),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<ChatMessageDto>>(),
                null,
                Arg.Any<CancellationToken>())
            .Returns(new ChatResponse("Bạn cần đăng nhập để xem phiếu mượn.", []));

        var handler = new ChatHandler(_gemini, _validator);
        var res = await handler.Handle(new ChatCommand("Tôi đang mượn sách gì?", null, AccountId: null), CancellationToken.None);

        res.Success.Should().BeTrue();
        capturedPrompt.Should().Contain("CHƯA ĐĂNG NHẬP");
    }

    [Fact]
    public async Task Handle_Should_Return_Fail_When_Gemini_Throws_InvalidOperationException()
    {
        _gemini.GenerateReplyAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<ChatMessageDto>>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Chưa cấu hình GEMINI_API_KEY trên máy chủ."));

        var handler = new ChatHandler(_gemini, _validator);
        var res = await handler.Handle(new ChatCommand("Xin chào", null, AccountId: 1), CancellationToken.None);

        res.Success.Should().BeFalse();
        res.Error.Should().Contain("GEMINI_API_KEY");
    }

    [Fact]
    public async Task Handle_Should_Return_Timeout_Message_When_TaskCanceledException_Occurs()
    {
        _gemini.GenerateReplyAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<ChatMessageDto>>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new TaskCanceledException());

        var handler = new ChatHandler(_gemini, _validator);
        var res = await handler.Handle(new ChatCommand("Xin chào", null, AccountId: 1), CancellationToken.None);

        res.Success.Should().BeFalse();
        res.Error.Should().Contain("phản hồi quá chậm");
    }
}

