using FluentValidation;

namespace Library.Modules.AI.Features.Chat;

public sealed class ChatValidator : AbstractValidator<ChatCommand>
{
    public ChatValidator()
    {
        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("Nội dung câu hỏi không được để trống.")
            .MaximumLength(1000).WithMessage("Nội dung câu hỏi tối đa 1000 ký tự.");

        RuleFor(x => x.History)
            .Must(h => h is null || h.Count <= 12)
            .WithMessage("Lịch sử hội thoại tối đa 12 tin nhắn gần nhất.");

        RuleForEach(x => x.History).ChildRules(msg =>
        {
            msg.RuleFor(m => m.Text)
                .MaximumLength(2000).WithMessage("Mỗi tin nhắn lịch sử tối đa 2000 ký tự.");
        });
    }
}

