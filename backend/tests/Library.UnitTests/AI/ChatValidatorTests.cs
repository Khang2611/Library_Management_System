using FluentAssertions;
using Library.Modules.AI.Features.Chat;

namespace Library.UnitTests.AI;

public class ChatValidatorTests
{
    private readonly ChatValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Validate_Should_Fail_When_Message_Is_Empty(string message)
    {
        var cmd = new ChatCommand(message, null, AccountId: 1);

        var result = await _validator.ValidateAsync(cmd);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("không được để trống"));
    }

    [Fact]
    public async Task Validate_Should_Fail_When_Message_Exceeds_1000_Characters()
    {
        var cmd = new ChatCommand(new string('a', 1001), null, AccountId: 1);

        var result = await _validator.ValidateAsync(cmd);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("tối đa 1000 ký tự"));
    }

    [Fact]
    public async Task Validate_Should_Fail_When_History_Exceeds_12_Messages()
    {
        var history = Enumerable.Range(1, 13)
            .Select(i => new ChatMessageDto("user", $"Tin nhắn {i}"))
            .ToList();

        var cmd = new ChatCommand("Hỏi về sách", history, AccountId: 1);

        var result = await _validator.ValidateAsync(cmd);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("tối đa 12 tin nhắn"));
    }

    [Fact]
    public async Task Validate_Should_Fail_When_History_Item_Exceeds_2000_Characters()
    {
        var history = new List<ChatMessageDto>
        {
            new("user", new string('x', 2001))
        };

        var cmd = new ChatCommand("Hỏi tiếp", history, AccountId: null);

        var result = await _validator.ValidateAsync(cmd);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("tối đa 2000 ký tự"));
    }

    [Fact]
    public async Task Validate_Should_Pass_When_Command_Is_Valid()
    {
        var history = Enumerable.Range(1, 12)
            .Select(i => new ChatMessageDto(i % 2 == 0 ? "model" : "user", $"Nội dung {i}"))
            .ToList();

        var cmd = new ChatCommand("Quy định mượn tối đa bao nhiêu cuốn sách?", history, AccountId: 5);

        var result = await _validator.ValidateAsync(cmd);

        result.IsValid.Should().BeTrue();
    }
}

