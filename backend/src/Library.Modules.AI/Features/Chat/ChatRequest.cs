using Library.Modules.Core.Shared;
using MediatR;

namespace Library.Modules.AI.Features.Chat;

public sealed record ChatMessageDto(string Role, string Text);

public sealed record ChatBody(string Message, List<ChatMessageDto>? History = null);

public sealed record ChatCommand(
    string Message,
    List<ChatMessageDto>? History,
    int? AccountId
) : IRequest<ApiResponse<ChatResponse>>;

public sealed record ChatResponse(string Reply, List<string> ToolsUsed);

